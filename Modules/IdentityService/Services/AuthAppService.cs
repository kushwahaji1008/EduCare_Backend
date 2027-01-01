using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Abstractions.Ports;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Messaging;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Application.Security;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Domain.Exceptions;
using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Identity.Domain;
using EduCare.Modules.Identity.Models;
using EduCare.Modules.Identity.Persistence;
using EduCare.Modules.Identity.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Identity.Services;

public sealed record AuthClientContext(
    string CorrelationId,
    string? UserAgent,
    string? RemoteIp,
    string? MfaChallengeCookie,
    string? RefreshCookie);

public sealed class AuthCookieMutations
{
    public (string RawSid, string RawRt)? SessionToIssue { get; private set; }
    public string? MfaChallengeToIssue { get; private set; }
    public bool ShouldEnsureCsrf { get; private set; }
    public bool ShouldClearAuth { get; private set; }
    public bool ShouldClearMfaChallenge { get; private set; }

    public void IssueSession(string rawSid, string rawRt) => SessionToIssue = (rawSid, rawRt);
    public void IssueMfaChallenge(string protectedChallenge) => MfaChallengeToIssue = protectedChallenge;
    public string EnsureCsrf() { ShouldEnsureCsrf = true; return "pending"; }
    public void ClearAuth() => ShouldClearAuth = true;
    public void ClearMfaChallenge() => ShouldClearMfaChallenge = true;
}

public sealed partial class AuthAppService(ITokenGenerator tokenGenerator, IdentityDbContext identityDb, IPlatformTenantPort platformService, SessionAuthService sessionService, ScopedTenantContext tenantContext, IPasswordHasher passwordHasher, IEmailSender emailSender, SmtpOptions smtpOptions, IAuditEventRecorder audit, IClock clock, ScopedCurrentActor currentActor, ISecretProtector secretProtector, ITotpService totpService, IAuthorizationPolicyContext authz, MfaFeatureOptions mfaOptions, IServiceProvider serviceProvider)

{

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckAuthenticated(IAuthorizationPolicyContext ctx, bool allowDuringMfaSetup = false)
    {
        var session = ctx.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired && !allowDuringMfaSetup) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA enrollment required", "Your role requires MFA enrollment before accessing this resource.")); }
        return (session, null);
    }


    [GeneratedRegex("^[a-z0-9][a-z0-9-]{2,60}[a-z0-9]$", RegexOptions.Compiled)]
    private static partial Regex SlugRegex();

    [GeneratedRegex("^[0-9]{6}$", RegexOptions.Compiled)]
    private static partial Regex SixDigitOtpRegex();

    private static string ComputeSaltedOtpHash(string saltHex, string normalizedEmail, string otp)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{saltHex}:{normalizedEmail}:{otp}"));
        return Convert.ToHexStringLower(hash);
    }

    private static bool ConstantTimeHexEquals(string expectedHex, string actualHex)
    {
        byte[] expectedBytes = Encoding.ASCII.GetBytes(expectedHex);
        byte[] actualBytes = Encoding.ASCII.GetBytes(actualHex);
        return expectedBytes.Length == actualBytes.Length
            && CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes);
    }



    private static async Task<bool> VerifyTotpOrRecoveryCodeAsync(
        IdentityDbContext identityDb,
        Guid userId,
        string providedCode,
        ITotpService totpService,
        ISecretProtector secretProtector,
        ITokenGenerator tokenGenerator,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var method = await identityDb.UserMfaMethods
            .FirstOrDefaultAsync(m => m.UserId == userId && m.MethodType == "Totp" && m.IsEnabled, cancellationToken);
        if (method is not null)
        {
            string secret = secretProtector.Unprotect(method.EncryptedSecret);
            if (totpService.VerifyCode(secret, providedCode, now, method.LastUsedTimeStep, out long step))
            {
                method.LastUsedTimeStep = step;
                await identityDb.SaveChangesAsync(cancellationToken);
                return true;
            }
        }

        string hash = tokenGenerator.HashTokenSha256((providedCode ?? string.Empty).Trim().ToUpperInvariant());
        var recovery = await identityDb.UserMfaRecoveryCodes
            .FirstOrDefaultAsync(c => c.UserId == userId && c.CodeHash == hash && c.UsedAtUtc == null, cancellationToken);
        if (recovery is not null)
        {
            recovery.UsedAtUtc = now;
            await identityDb.SaveChangesAsync(cancellationToken);
            return true;
        }

        return false;
    }

    private static async Task<(Guid? TenantId, Guid? BranchId, bool IsPlatformMode, bool MfaSetupRequired)>
        ResolveDefaultContextAsync(
            IdentityDbContext identityDb,
            ScopedTenantContext tenantContext,
            ScopedCurrentActor currentActor,
            User user,
            bool hasMfaEnabled,
            bool mfaFeatureEnabled,
            CancellationToken cancellationToken)
    {
        if (SessionAuthService.IsPlatformAccount(user))
        {
            string? pRole = SessionAuthService.ResolvePlatformRoleCode(user);
            return (null, null, true, mfaFeatureEnabled && !hasMfaEnabled && RoleCodes.RequiresMfaForPlatformRole(pRole));
        }

        currentActor.SetActor(user.Id, "user", true);
        tenantContext.Clear();

        List<UserTenantMembership> memberships;
        await using (var tx = await identityDb.Database.BeginTransactionAsync(cancellationToken))
        {
            memberships = await identityDb.UserTenantMemberships
                .AsNoTracking()
                .Where(m => m.UserId == user.Id && m.IsActive)
                .OrderByDescending(m => m.IsDefault)
                .ThenBy(m => m.JoinedAtUtc)
                .ToListAsync(cancellationToken);
        }

        var selected = memberships.FirstOrDefault();
        if (selected is null)
        {
            return (null, null, false, false);
        }

        tenantContext.SetVerifiedTenant(selected.TenantId);
        await using (var tx = await identityDb.Database.BeginTransactionAsync(cancellationToken))
        {
            var policy = await identityDb.SecurityPolicies.AsNoTracking()
                .FirstOrDefaultAsync(p => p.TenantId == selected.TenantId, cancellationToken);

            var hasPrivileged = await identityDb.UserRoles
                .AsNoTracking()
                .AnyAsync(ur => ur.TenantId == selected.TenantId && ur.MembershipId == selected.Id && ur.Role!.IsPrivileged, cancellationToken);

            var firstBranch = await identityDb.UserBranchAccesses
                .AsNoTracking()
                .Where(ba => ba.TenantId == selected.TenantId && ba.MembershipId == selected.Id && !ba.IsAllBranches)
                .Select(ba => ba.BranchId)
                .FirstOrDefaultAsync(cancellationToken);

            bool mfaRequired = mfaFeatureEnabled
                && !hasMfaEnabled
                && (hasPrivileged || (policy is not null && policy.RequireMfaForAllUsers));

            return (selected.TenantId, firstBranch, false, mfaRequired);
        }
    }



    public ServiceOutcome GetCsrfToken(AuthClientContext client, AuthCookieMutations cookies)

    {
        string token = cookies.EnsureCsrf();
        return ServiceOutcome.Ok(new { csrfHeader = EduCare.BuildingBlocks.Security.AuthCookieNames.CsrfHeader, issued = !string.IsNullOrEmpty(token) });
    }



    public async Task<ServiceOutcome> RequestRegistrationOtpAsync(
        RequestRegistrationOtpRequest request,
        AuthClientContext client,
        CancellationToken cancellationToken)
    {
        string email = (request.OwnerEmail ?? string.Empty).Trim();
        string normalizedEmail = email.ToUpperInvariant();
        if (!email.Contains('@', StringComparison.Ordinal) || email.Length < 5)
        {
            return ServiceOutcome.Fail(400, "INVALID_EMAIL", "Invalid email", "A valid owner email address is required.");
        }

        if (!string.IsNullOrWhiteSpace(request.Slug))
        {
            string normalizedSlug = request.Slug.Trim().ToLowerInvariant();
            if (!SlugRegex().IsMatch(normalizedSlug))
            {
                return ServiceOutcome.Fail(400, "INVALID_SLUG", "Invalid slug",
                    "Institution slug must be 4-62 lowercase alphanumeric characters or hyphens.");
            }
        }

        if (!smtpOptions.IsConfigured)
        {
            return ServiceOutcome.Fail(
                503,
                "CONFIGURATION_MISSING",
                "Email verification service not configured",
                $"Registration requires email OTP verification, but SMTP is not configured. Missing required environment variables: {string.Join(", ", smtpOptions.GetMissingKeys())}.");
        }

        DateTimeOffset now = clock.UtcNow;
        DateTimeOffset windowStart = now.AddMinutes(-15);
        DateTimeOffset cooldownCutoff = now.AddSeconds(-60);

        var recentSends = await identityDb.RegistrationEmailOtps
            .AsNoTracking()
            .Where(o => o.NormalizedEmail == normalizedEmail && o.CreatedAtUtc >= windowStart)
            .OrderByDescending(o => o.CreatedAtUtc)
            .Select(o => o.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        if (recentSends.Count > 0 && recentSends[0] > cooldownCutoff)
        {
            return ServiceOutcome.Fail(429, "OTP_COOLDOWN", "Please wait before resending",
                "A verification code was recently sent to this email. Please wait 60 seconds before requesting another.");
        }

        if (recentSends.Count >= 5)
        {
            return ServiceOutcome.Fail(429, "OTP_RATE_LIMITED", "Too many OTP requests",
                "Maximum verification code requests reached for this email. Please try again after 15 minutes.");
        }

        // Supersede any previously active unconsumed OTPs for this email
        await identityDb.RegistrationEmailOtps
            .Where(o => o.NormalizedEmail == normalizedEmail && o.ConsumedAtUtc == null && o.RevokedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.RevokedAtUtc, now), cancellationToken);

        string otp = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        string saltHex = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        string otpHash = ComputeSaltedOtpHash(saltHex, normalizedEmail, otp);

        var record = new RegistrationEmailOtp
        {
            NormalizedEmail = normalizedEmail,
            OtpSalt = saltHex,
            OtpHash = otpHash,
            AttemptCount = 0,
            MaxAttempts = 5,
            ExpiresAtUtc = now.AddMinutes(10),
            IpAddressHash = tokenGenerator.HashValueSha256(client.RemoteIp ?? string.Empty),
            CreatedAtUtc = now
        };
        identityDb.RegistrationEmailOtps.Add(record);
        await identityDb.SaveChangesAsync(cancellationToken);

        try
        {
            await emailSender.SendAsync(new EmailMessage(
                email.ToLowerInvariant(),
                "Your EduCare registration verification code",
                $"<p>Use this 6-digit verification code to complete your EduCare institution registration:</p><p style=\"font-size:24px;font-weight:700;letter-spacing:4px;\">{WebUtility.HtmlEncode(otp)}</p><p>This code expires in 10 minutes and can be used once. If you did not request this, ignore this email.</p>",
                $"Your EduCare registration verification code is: {otp}\nThis code expires in 10 minutes and can be used once.",
                null,
                client.CorrelationId), cancellationToken);
        }
        catch (ConfigurationMissingException ex)
        {
            identityDb.RegistrationEmailOtps.Remove(record);
            await identityDb.SaveChangesAsync(cancellationToken);
            return ServiceOutcome.Fail(503, "CONFIGURATION_MISSING", "Email verification service not configured", ex.Message);
        }
        catch
        {
            identityDb.RegistrationEmailOtps.Remove(record);
            await identityDb.SaveChangesAsync(cancellationToken);
            throw;
        }

        return new ServiceOutcome(202, Body: new
        {
            otpSent = true,
            expiresInSeconds = 600,
            cooldownSeconds = 60
        });
    }

    public async Task<ServiceOutcome> RegisterTenantAsync(RegisterTenantRequest request, AuthClientContext client, AuthCookieMutations cookies, CancellationToken cancellationToken)

    {
        string normalizedSlug = (request.Slug ?? string.Empty).Trim().ToLowerInvariant();
        if (!SlugRegex().IsMatch(normalizedSlug))
        {
            return ServiceOutcome.Fail( 400, "INVALID_SLUG", "Invalid slug",
                "Institution slug must be 4-62 lowercase alphanumeric characters or hyphens.");
        }

        if (string.IsNullOrWhiteSpace(request.InstitutionName) || request.InstitutionName.Trim().Length < 3)
        {
            return ServiceOutcome.Fail( 400, "INVALID_NAME", "Invalid institution name",
                "Institution name must be at least 3 characters.");
        }

        string email = (request.OwnerEmail ?? string.Empty).Trim();
        string normalizedEmail = email.ToUpperInvariant();
        if (!email.Contains('@', StringComparison.Ordinal) || email.Length < 5)
        {
            return ServiceOutcome.Fail( 400, "INVALID_EMAIL", "Invalid email", "A valid owner email address is required.");
        }

        var (ownerPwValid, ownerPwErr) = PasswordPolicy.Validate(request.OwnerPassword);
        if (!ownerPwValid)
        {
            return ServiceOutcome.Fail(400, "WEAK_PASSWORD", "Weak password", ownerPwErr);
        }

        string normalizedOtp = (request.EmailOtp ?? string.Empty).Trim();
        if (!SixDigitOtpRegex().IsMatch(normalizedOtp))
        {
            return ServiceOutcome.Fail(400, "EMAIL_OTP_REQUIRED", "Email verification required",
                "Request and enter the 6-digit email OTP verification code before registering.");
        }

        DateTimeOffset now = clock.UtcNow;
        var otpRecord = await identityDb.RegistrationEmailOtps
            .Where(o => o.NormalizedEmail == normalizedEmail
                && o.ConsumedAtUtc == null
                && o.RevokedAtUtc == null
                && o.ExpiresAtUtc > now)
            .OrderByDescending(o => o.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (otpRecord is null)
        {
            return ServiceOutcome.Fail(400, "EMAIL_OTP_INVALID_OR_EXPIRED", "Verification code invalid or expired",
                "Request a new 6-digit email verification code and try again.");
        }

        if (otpRecord.AttemptCount >= otpRecord.MaxAttempts)
        {
            otpRecord.RevokedAtUtc = now;
            await identityDb.SaveChangesAsync(cancellationToken);
            return ServiceOutcome.Fail(429, "OTP_MAX_ATTEMPTS", "Too many invalid attempts",
                "Maximum OTP verification attempts exceeded. Request a new code.");
        }

        string expectedHash = ComputeSaltedOtpHash(otpRecord.OtpSalt, normalizedEmail, normalizedOtp);
        if (!ConstantTimeHexEquals(otpRecord.OtpHash, expectedHash))
        {
            otpRecord.AttemptCount++;
            if (otpRecord.AttemptCount >= otpRecord.MaxAttempts)
            {
                otpRecord.RevokedAtUtc = now;
                await identityDb.SaveChangesAsync(cancellationToken);
                return ServiceOutcome.Fail(429, "OTP_MAX_ATTEMPTS", "Too many invalid attempts",
                    "Maximum OTP verification attempts exceeded. Request a new code.");
            }

            await identityDb.SaveChangesAsync(cancellationToken);
            return ServiceOutcome.Fail(400, "EMAIL_OTP_INVALID", "Invalid verification code",
                "The 6-digit email verification code is incorrect.");
        }

        // Check existing user credentials BEFORE consuming the OTP or creating a tenant
        var user = await identityDb.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);
        bool isNewUser = user is null;

        if (user is not null && !passwordHasher.VerifyPassword(request.OwnerPassword, user.PasswordHash))
        {
            return ServiceOutcome.Fail( 409, "ACCOUNT_EXISTS_AUTH_FAILED", "Account exists",
                "An account with that email already exists. Provide its current password or sign in first.");
        }

        // Atomically consume OTP (single-use race protection)
        int consumed = await identityDb.RegistrationEmailOtps
            .Where(o => o.Id == otpRecord.Id && o.ConsumedAtUtc == null && o.RevokedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.ConsumedAtUtc, now), cancellationToken);
        if (consumed != 1)
        {
            return ServiceOutcome.Fail(400, "EMAIL_OTP_INVALID_OR_EXPIRED", "Verification code already used",
                "Request a new 6-digit email verification code and try again.");
        }

        if (user is null)
        {
            user = new User
            {
                Email = email.ToLowerInvariant(),
                NormalizedEmail = normalizedEmail,
                FullName = request.OwnerFullName.Trim(),
                Phone = string.IsNullOrWhiteSpace(request.OwnerPhone) ? null : request.OwnerPhone.Trim(),
                PasswordHash = passwordHasher.HashPassword(request.OwnerPassword),
                IsEmailVerified = true,
                EmailVerifiedAtUtc = now,
                IsActive = true,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            identityDb.Users.Add(user);
            await identityDb.SaveChangesAsync(cancellationToken);
        }
        else if (!user.IsEmailVerified)
        {
            user.IsEmailVerified = true;
            user.EmailVerifiedAtUtc = now;
            user.UpdatedAtUtc = now;
            await identityDb.SaveChangesAsync(cancellationToken);
        }

        string trialPlanCode = string.IsNullOrWhiteSpace(request.PlanCode) ? "SCHOOL" : request.PlanCode;
        RegisteredTenantPortResult provisioned;
        try
        {
            provisioned = await platformService.ProvisionTenantAsync(
                request.InstitutionName,
                normalizedSlug,
                (int)request.InstitutionType,
                email,
                request.PrimaryBranchName,
                request.TimezoneId,
                request.Currency,
                trialPlanCode,
                user.Id,
                trialDaysOverride: 7,
                ct: cancellationToken);
        }
        catch (DomainException ex)
        {
            return ServiceOutcome.Fail( 409, ex.ErrorCode, "Tenant provisioning failed", ex.Message);
        }

        await platformService.MarkTenantEmailVerifiedAsync(provisioned.TenantId, cancellationToken);

        // Create membership, TenantOwner role assignment, all-branch access, and default SecurityPolicy under RLS
        tenantContext.SetVerifiedTenant(provisioned.TenantId, provisioned.PrimaryBranchId);
        await using (var tx = await identityDb.Database.BeginTransactionAsync(cancellationToken))
        {
            var ownerRole = await identityDb.Roles
                .FirstOrDefaultAsync(r => r.TenantId == null && r.Code == RoleCodes.TenantOwner, cancellationToken)
                ?? throw new InvalidOperationException("Seeded TenantOwner role not found. Run migrations with catalog seeding.");

            var membership = new UserTenantMembership
            {
                UserId = user.Id,
                TenantId = provisioned.TenantId,
                IsActive = true,
                IsDefault = isNewUser,
                JoinedAtUtc = now,
                UpdatedAtUtc = now
            };
            identityDb.UserTenantMemberships.Add(membership);
            await identityDb.SaveChangesAsync(cancellationToken);

            identityDb.UserRoles.Add(new UserRole
            {
                TenantId = provisioned.TenantId,
                MembershipId = membership.Id,
                RoleId = ownerRole.Id,
                AssignedAtUtc = now,
                AssignedByUserId = user.Id
            });

            identityDb.UserBranchAccesses.Add(new UserBranchAccess
            {
                TenantId = provisioned.TenantId,
                MembershipId = membership.Id,
                BranchId = null,
                IsAllBranches = true,
                GrantedAtUtc = now
            });

            identityDb.SecurityPolicies.Add(new SecurityPolicy
            {
                TenantId = provisioned.TenantId,
                RequireMfaForPrivilegedRoles = true,
                RequireMfaForAllUsers = false,
                SessionIdleTimeoutMinutes = 30,
                SessionMaxLifetimeHours = 24,
                MaxFailedLoginAttempts = 5,
                LockoutDurationMinutes = 15,
                StepUpWindowMinutes = 10,
                UpdatedAtUtc = now
            });

            await identityDb.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }

        const string deliveryStatus = "email_otp_verified";
        IReadOnlyList<string> missingSmtpKeys = [];

        bool hasMfa = await identityDb.UserMfaMethods.AnyAsync(m => m.UserId == user.Id && m.IsEnabled, cancellationToken);
        bool mfaSetupRequired = mfaOptions.Enabled && !hasMfa; // TenantOwner is a privileged role requiring MFA when enabled (SEC-IAM-001)

        var (rawSid, rawRt, session) = await sessionService.IssueSessionAsync(
            user,
            provisioned.TenantId,
            provisioned.PrimaryBranchId,
            isPlatformMode: false,
            mfaVerified: false,
            mfaSetupRequired: mfaSetupRequired,
            deviceLabel: "Registration browser",
            userAgent: client.UserAgent,
            remoteIp: client.RemoteIp,
            lifetime: TimeSpan.FromHours(24),
            cancellationToken: cancellationToken);

        cookies.IssueSession(rawSid, rawRt);

        await audit.RecordAsync(
            provisioned.TenantId,
            provisioned.PrimaryBranchId,
            user.Id,
            "user",
            "tenant.registered",
            "tenant",
            provisioned.TenantId.ToString("D"),
            "succeeded",
            null,
            client.CorrelationId,
            tokenGenerator.HashValueSha256(client.RemoteIp ?? string.Empty),
            JsonSerializer.Serialize(new { provisioned.Slug, provisioned.PlanCode, deliveryStatus }),
            "platform.tenant.registered",
            JsonSerializer.Serialize(new { provisioned.TenantId, provisioned.Slug, provisioned.PlanCode }),
            cancellationToken);

        return ServiceOutcome.Created($"/api/v1/tenant/settings", new
        {
            tenantId = provisioned.TenantId,
            ownerUserId = user.Id,
            slug = provisioned.Slug,
            name = provisioned.Name,
            primaryBranchId = provisioned.PrimaryBranchId,
            planCode = provisioned.PlanCode,
            sessionId = session.Id,
            emailVerified = true,
            mfaSetupRequired,
            verificationDeliveryStatus = deliveryStatus,
            missingSmtpKeys
        });
    }



    public async Task<ServiceOutcome> VerifyEmailAsync(VerifyEmailRequest request, AuthClientContext client, AuthCookieMutations cookies, CancellationToken cancellationToken)

    {
        if (string.IsNullOrWhiteSpace(request.Token))
        {
            return ServiceOutcome.Fail( 400, "INVALID_TOKEN", "Invalid token", "Verification token is required.");
        }

        string hash = tokenGenerator.HashTokenSha256(request.Token.Trim());
        DateTimeOffset now = clock.UtcNow;

        tenantContext.SetPlatformScope();
        EmailVerificationToken? record;
        User? user;
        await using (var tx = await identityDb.Database.BeginTransactionAsync(cancellationToken))
        {
            record = await identityDb.EmailVerificationTokens
                .FirstOrDefaultAsync(t => t.TokenHash == hash && t.UsedAtUtc == null && t.ExpiresAtUtc > now, cancellationToken);

            if (record is null)
            {
                return ServiceOutcome.Fail( 400, "TOKEN_INVALID_OR_EXPIRED", "Verification failed",
                    "The verification token is invalid or expired.");
            }

            user = await identityDb.Users.FirstAsync(u => u.Id == record.UserId, cancellationToken);
            user.IsEmailVerified = true;
            user.EmailVerifiedAtUtc = now;
            user.UpdatedAtUtc = now;
            record.UsedAtUtc = now;
            await identityDb.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }

        if (record.TenantId.HasValue)
        {
            await platformService.MarkTenantEmailVerifiedAsync(record.TenantId.Value, cancellationToken);
        }

        await audit.RecordAsync(
            record.TenantId, null, user.Id, "user", "identity.email_verified", "user",
            user.Id.ToString("D"), "succeeded", null, client.CorrelationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new { verified = true });
    }



    public async Task<ServiceOutcome> LoginAsync(LoginRequest request, AuthClientContext client, AuthCookieMutations cookies, CancellationToken cancellationToken)

    {
        string normalizedEmail = (request.Email ?? string.Empty).Trim().ToUpperInvariant();
        string ipHash = tokenGenerator.HashValueSha256(client.RemoteIp ?? string.Empty);
        DateTimeOffset now = clock.UtcNow;

        var user = await identityDb.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);
        if (user is null || !user.IsActive || SessionAuthService.IsPlatformAccount(user))
        {
            await audit.RecordAsync(null, null, null, "anonymous", "auth.login", "user",
                "unknown", "denied", "invalid_credentials", client.CorrelationId, ipHash, cancellationToken: cancellationToken);
            return ServiceOutcome.Fail( 401, "INVALID_CREDENTIALS", "Sign in failed",
                "Invalid email or password.");
        }

        if (user.LockoutEndsAtUtc.HasValue && user.LockoutEndsAtUtc > now)
        {
            await audit.RecordAsync(null, null, user.Id, "user", "auth.login", "user",
                user.Id.ToString("D"), "denied", "account_locked", client.CorrelationId, ipHash, cancellationToken: cancellationToken);
            return ServiceOutcome.Fail( 429, "ACCOUNT_LOCKED", "Account temporarily locked",
                "Too many failed sign-in attempts. Please wait and try again later.");
        }

        if (!passwordHasher.VerifyPassword(request.Password ?? string.Empty, user.PasswordHash))
        {
            int maxAttempts = 5;
            int lockoutMinutes = 15;
            if (!SessionAuthService.IsPlatformAccount(user))
            {
                var defaultMem = await identityDb.UserTenantMemberships.AsNoTracking()
                    .Where(m => m.UserId == user.Id && m.IsActive)
                    .OrderByDescending(m => m.IsDefault)
                    .FirstOrDefaultAsync(cancellationToken);
                if (defaultMem is not null)
                {
                    tenantContext.SetVerifiedTenant(defaultMem.TenantId);
                    await using var polTx = await identityDb.Database.BeginTransactionAsync(cancellationToken);
                    var pol = await identityDb.SecurityPolicies.AsNoTracking()
                        .FirstOrDefaultAsync(p => p.TenantId == defaultMem.TenantId, cancellationToken);
                    if (pol is not null)
                    {
                        maxAttempts = Math.Clamp(pol.MaxFailedLoginAttempts, 3, 15);
                        lockoutMinutes = Math.Clamp(pol.LockoutDurationMinutes, 5, 120);
                    }
                    tenantContext.Clear();
                }
            }

            user.FailedLoginCount++;
            if (user.FailedLoginCount >= maxAttempts)
            {
                user.LockoutEndsAtUtc = now.AddMinutes(lockoutMinutes);
            }

            user.UpdatedAtUtc = now;
            await identityDb.SaveChangesAsync(cancellationToken);

            await audit.RecordAsync(null, null, user.Id, "user", "auth.login", "user",
                user.Id.ToString("D"), "denied", "invalid_credentials", client.CorrelationId, ipHash, cancellationToken: cancellationToken);
            return ServiceOutcome.Fail( 401, "INVALID_CREDENTIALS", "Sign in failed",
                "Invalid email or password.");
        }

        user.FailedLoginCount = 0;
        user.LockoutEndsAtUtc = null;
        user.LastLoginAtUtc = now;
        user.UpdatedAtUtc = now;
        await identityDb.SaveChangesAsync(cancellationToken);

        bool mfaEnabled = mfaOptions.Enabled && await identityDb.UserMfaMethods
            .AnyAsync(m => m.UserId == user.Id && m.MethodType == "Totp" && m.IsEnabled, cancellationToken);

        if (mfaEnabled)
        {
            string challengePayload = JsonSerializer.Serialize(new
            {
                userId = user.Id,
                exp = now.AddMinutes(5).ToUnixTimeSeconds()
            });
            cookies.IssueMfaChallenge(secretProtector.Protect(challengePayload));
            return ServiceOutcome.Ok(new { status = "mfa_required", mfaRequired = true });
        }

        var (activeTenantId, activeBranchId, isPlatformMode, mfaSetupRequired) =
            await ResolveDefaultContextAsync(identityDb, tenantContext, currentActor, user, hasMfaEnabled: false, mfaOptions.Enabled, cancellationToken);

        if (activeTenantId.HasValue)
        {
            tenantContext.SetVerifiedTenant(activeTenantId.Value);
            await using var ipTx = await identityDb.Database.BeginTransactionAsync(cancellationToken);
            var ipPolicy = await identityDb.SecurityPolicies.AsNoTracking()
                .FirstOrDefaultAsync(p => p.TenantId == activeTenantId.Value, cancellationToken);
            if (ipPolicy is not null && !IdentityDomainRules.IsIpAllowed(client.RemoteIp, ipPolicy.IpAllowlistCidrs))
            {
                await audit.RecordAsync(activeTenantId, activeBranchId, user.Id, "user", "auth.login", "user",
                    user.Id.ToString("D"), "denied", "ip_not_allowlisted", client.CorrelationId, ipHash, cancellationToken: cancellationToken);
                return ServiceOutcome.Fail(403, "IP_NOT_ALLOWED", "Network access denied",
                    "Sign-in from your current IP address is blocked by your institution's security policy.");
            }
        }

        var (rawSid, rawRt, session) = await sessionService.IssueSessionAsync(
            user, activeTenantId, activeBranchId, isPlatformMode,
            mfaVerified: false, mfaSetupRequired: mfaSetupRequired,
            deviceLabel: request.DeviceLabel ?? "Web browser",
            userAgent: client.UserAgent,
            remoteIp: client.RemoteIp,
            lifetime: TimeSpan.FromHours(24),
            cancellationToken: cancellationToken);

        cookies.IssueSession(rawSid, rawRt);

        await audit.RecordAsync(activeTenantId, activeBranchId, user.Id, "user", "auth.login", "session",
            session.Id.ToString("D"), "succeeded", null, client.CorrelationId, ipHash, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new
        {
            status = user.MustChangePassword
                ? "password_change_required"
                : (mfaSetupRequired ? "mfa_setup_required" : "authenticated"),
            mfaRequired = false,
            mfaSetupRequired,
            mustChangePassword = user.MustChangePassword,
            activeTenantId,
            activeBranchId,
            isPlatformMode
        });
    }

    /// <summary>
    /// Dedicated sign-in endpoint for SaaS Platform administrators used by the separate ASP.NET Core Platform Admin portal.
    /// Rejects non-platform tenant users with a generic 401 response.
    /// </summary>
    public async Task<ServiceOutcome> PlatformLoginAsync(LoginRequest request, AuthClientContext client, AuthCookieMutations cookies, CancellationToken cancellationToken)
    {
        string normalizedEmail = (request.Email ?? string.Empty).Trim().ToUpperInvariant();
        string ipHash = tokenGenerator.HashValueSha256(client.RemoteIp ?? "unknown");
        DateTimeOffset now = clock.UtcNow;

        var user = await identityDb.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);
        if (user is null || !user.IsActive || !SessionAuthService.IsPlatformAccount(user))
        {
            await audit.RecordAsync(null, null, null, "anonymous", "platform.auth.login", "user",
                "unknown", "denied", "invalid_credentials", client.CorrelationId, ipHash, cancellationToken: cancellationToken);
            return ServiceOutcome.Fail(401, "INVALID_CREDENTIALS", "Sign in failed", "Invalid email or password.");
        }

        if (user.LockoutEndsAtUtc.HasValue && user.LockoutEndsAtUtc > now)
        {
            return ServiceOutcome.Fail(429, "ACCOUNT_LOCKED", "Account temporarily locked",
                "Too many failed sign-in attempts. Please wait and try again later.");
        }

        if (!passwordHasher.VerifyPassword(request.Password ?? string.Empty, user.PasswordHash))
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= 5)
            {
                user.LockoutEndsAtUtc = now.AddMinutes(15);
            }

            user.UpdatedAtUtc = now;
            await identityDb.SaveChangesAsync(cancellationToken);
            await audit.RecordAsync(null, null, user.Id, "platform-admin", "platform.auth.login", "user",
                user.Id.ToString("D"), "denied", "invalid_credentials", client.CorrelationId, ipHash, cancellationToken: cancellationToken);
            return ServiceOutcome.Fail(401, "INVALID_CREDENTIALS", "Sign in failed", "Invalid email or password.");
        }

        user.FailedLoginCount = 0;
        user.LockoutEndsAtUtc = null;
        user.LastLoginAtUtc = now;
        user.UpdatedAtUtc = now;
        await identityDb.SaveChangesAsync(cancellationToken);

        bool mfaEnabled = mfaOptions.Enabled && await identityDb.UserMfaMethods
            .AnyAsync(m => m.UserId == user.Id && m.MethodType == "Totp" && m.IsEnabled, cancellationToken);

        if (mfaEnabled)
        {
            string challengePayload = JsonSerializer.Serialize(new
            {
                userId = user.Id,
                exp = now.AddMinutes(5).ToUnixTimeSeconds()
            });
            cookies.IssueMfaChallenge(secretProtector.Protect(challengePayload));
            return ServiceOutcome.Ok(new { status = "mfa_required", mfaRequired = true });
        }

        string? platformRoleCode = SessionAuthService.ResolvePlatformRoleCode(user);
        bool mfaSetupRequired = mfaOptions.Enabled && RoleCodes.RequiresMfaForPlatformRole(platformRoleCode);

        var (rawSid, rawRt, session) = await sessionService.IssueSessionAsync(
            user, activeTenantId: null, activeBranchId: null, isPlatformMode: true,
            mfaVerified: false, mfaSetupRequired: mfaSetupRequired,
            deviceLabel: request.DeviceLabel ?? "Platform Admin Portal",
            userAgent: client.UserAgent,
            remoteIp: client.RemoteIp,
            lifetime: TimeSpan.FromHours(12),
            cancellationToken: cancellationToken);

        cookies.IssueSession(rawSid, rawRt);
        await audit.RecordAsync(null, null, user.Id, "platform-admin", "platform.auth.login", "session",
            session.Id.ToString("D"), "succeeded", null, client.CorrelationId, ipHash, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new
        {
            status = user.MustChangePassword ? "password_change_required" : (mfaSetupRequired ? "mfa_setup_required" : "authenticated"),
            mfaRequired = false,
            mfaSetupRequired,
            mustChangePassword = user.MustChangePassword,
            isPlatformMode = true
        });
    }



    public async Task<ServiceOutcome> VerifyMfaLoginAsync(MfaVerifyLoginRequest request, AuthClientContext client, AuthCookieMutations cookies, CancellationToken cancellationToken)

    {
        if (!mfaOptions.Enabled)
        {
            cookies.ClearMfaChallenge();
            return ServiceOutcome.Fail(403, "MFA_PAUSED", "MFA temporarily paused",
                "Two-factor authentication is temporarily paused. Sign in with your email and password.");
        }

        string? protectedChallenge;


        if (!((protectedChallenge = client.MfaChallengeCookie) is not null)
            || string.IsNullOrWhiteSpace(protectedChallenge))
        {
            return ServiceOutcome.Fail( 401, "MFA_CHALLENGE_MISSING", "MFA session expired",
                "Please sign in again to start MFA verification.");
        }

        Guid userId;
        long exp;
        try
        {
            string rawJson = secretProtector.Unprotect(protectedChallenge);
            using var doc = JsonDocument.Parse(rawJson);
            userId = doc.RootElement.GetProperty("userId").GetGuid();
            exp = doc.RootElement.GetProperty("exp").GetInt64();
        }
        catch
        {
            return ServiceOutcome.Fail( 401, "MFA_CHALLENGE_INVALID", "Invalid MFA challenge",
                "Please sign in again.");
        }

        DateTimeOffset now = clock.UtcNow;
        if (exp < now.ToUnixTimeSeconds())
        {
            return ServiceOutcome.Fail( 401, "MFA_CHALLENGE_EXPIRED", "MFA challenge expired",
                "Please sign in again.");
        }

        var user = await identityDb.Users.FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, cancellationToken);
        if (user is null)
        {
            return ServiceOutcome.Fail( 401, "MFA_INVALID", "MFA verification failed", "Invalid verification code.");
        }

        bool verified = await VerifyTotpOrRecoveryCodeAsync(identityDb, user.Id, request.Code, totpService, secretProtector, tokenGenerator, now, cancellationToken);
        if (!verified)
        {
            await audit.RecordAsync(null, null, user.Id, "user", "auth.mfa_verify", "user",
                user.Id.ToString("D"), "denied", "invalid_code", client.CorrelationId, null, cancellationToken: cancellationToken);
            return ServiceOutcome.Fail( 401, "MFA_INVALID", "MFA verification failed", "Invalid verification code.");
        }

        var (activeTenantId, activeBranchId, isPlatformMode, _) =
            await ResolveDefaultContextAsync(identityDb, tenantContext, currentActor, user, hasMfaEnabled: true, mfaOptions.Enabled, cancellationToken);

        var (rawSid, rawRt, session) = await sessionService.IssueSessionAsync(
            user, activeTenantId, activeBranchId, isPlatformMode,
            mfaVerified: true, mfaSetupRequired: false,
            deviceLabel: request.DeviceLabel ?? "Web browser",
            userAgent: client.UserAgent,
            remoteIp: client.RemoteIp,
            lifetime: TimeSpan.FromHours(24),
            cancellationToken: cancellationToken);

        cookies.ClearMfaChallenge();
        cookies.IssueSession(rawSid, rawRt);

        await audit.RecordAsync(activeTenantId, activeBranchId, user.Id, "user", "auth.mfa_verify", "session",
            session.Id.ToString("D"), "succeeded", null, client.CorrelationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new
        {
            status = "authenticated",
            activeTenantId,
            activeBranchId,
            isPlatformMode
        });
    }



    public async Task<ServiceOutcome> RefreshAsync(AuthClientContext client, AuthCookieMutations cookies, CancellationToken cancellationToken)

    {        string? rawRefresh;


        if (!((rawRefresh = client.RefreshCookie) is not null)
            || string.IsNullOrWhiteSpace(rawRefresh))
        {
            return ServiceOutcome.Fail( 401, "REFRESH_MISSING", "Session expired", "Please sign in again.");
        }

        var (ok, reuseDetected, newSid, newRt, userId, tenantId) =
            await sessionService.RotateRefreshTokenAsync(rawRefresh, cancellationToken);

        if (reuseDetected)
        {
            cookies.ClearAuth();
            await audit.RecordAsync(tenantId, null, userId, "security", "auth.refresh_token_reuse", "refresh_token",
                "family", "denied", "token_reuse_revoked_family", client.CorrelationId, null, cancellationToken: cancellationToken);
            return ServiceOutcome.Fail( 401, "TOKEN_REUSE_DETECTED", "Session revoked",
                "A revoked credential was reused; all tokens in this session family have been revoked.");
        }

        if (!ok || newSid is null || newRt is null)
        {
            cookies.ClearAuth();
            return ServiceOutcome.Fail( 401, "REFRESH_INVALID", "Session expired", "Please sign in again.");
        }

        cookies.IssueSession(newSid, newRt);
        return ServiceOutcome.Ok(new { refreshed = true });
    }



    public async Task<ServiceOutcome> LogoutAsync(AuthClientContext client, AuthCookieMutations cookies, CancellationToken cancellationToken)

    {
        var session = authz.CurrentSession;
        if (session is not null)
        {
            await sessionService.RevokeSessionAsync(session.SessionId, "user_logout", cancellationToken);
            await audit.RecordAsync(session.ActiveTenantId, session.ActiveBranchId, session.UserId, "user",
                "auth.logout", "session", session.SessionId.ToString("D"), "succeeded", null, client.CorrelationId, null, cancellationToken: cancellationToken);
        }

        cookies.ClearAuth();
        return ServiceOutcome.Ok(new { signedOut = true });
    }



    public async Task<ServiceOutcome> LogoutAllAsync(AuthClientContext client, AuthCookieMutations cookies, CancellationToken cancellationToken)

    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: true);

        if (authErr is not null || session is null) { return authErr!; }

        await sessionService.RevokeAllUserSessionsAsync(session.UserId, "global_sign_out", cancellationToken);
        cookies.ClearAuth();

        await audit.RecordAsync(session.ActiveTenantId, session.ActiveBranchId, session.UserId, "user",
            "auth.logout_all", "user", session.UserId.ToString("D"), "succeeded", null, client.CorrelationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new { signedOutAll = true });
    }



    public async Task<ServiceOutcome> SwitchContextAsync(SwitchContextRequest request, AuthClientContext client, AuthCookieMutations cookies, CancellationToken cancellationToken)

    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: true);

        if (authErr is not null || session is null) { return authErr!; }

        var dbSession = await identityDb.UserSessions.FirstAsync(s => s.Id == session.SessionId, cancellationToken);

        if (request.PlatformMode)
        {
            return ServiceOutcome.Fail(403, "PLATFORM_PORTAL_REQUIRED", "Platform portal required",
                "Platform control plane accounts must sign in through the separate Platform Admin Portal.");
        }

        if (!request.TenantId.HasValue || request.TenantId.Value == Guid.Empty)
        {
            return ServiceOutcome.Fail( 400, "TENANT_REQUIRED", "Tenant required", "Specify a tenantId to switch context.");
        }

        Guid targetTenantId = request.TenantId.Value;
        tenantContext.SetVerifiedTenant(targetTenantId);
        currentActor.SetActor(session.UserId, "user", true);

        await using var tx = await identityDb.Database.BeginTransactionAsync(cancellationToken);
        var membership = await identityDb.UserTenantMemberships
            .AsNoTracking()
            .Include(m => m.Roles).ThenInclude(r => r.Role)
            .Include(m => m.BranchAccesses)
            .FirstOrDefaultAsync(m => m.UserId == session.UserId && m.TenantId == targetTenantId && m.IsActive, cancellationToken);

        if (membership is null)
        {
            await audit.RecordAsync(null, null, session.UserId, "user", "auth.switch_context", "tenant",
                targetTenantId.ToString("D"), "denied", "not_a_member", client.CorrelationId, null, cancellationToken: cancellationToken);
            return ServiceOutcome.Fail( 403, "TENANT_ACCESS_DENIED", "Access denied",
                "You do not hold an active membership in the requested institution.");
        }

        Guid? selectedBranchId = request.BranchId;
        bool allBranches = membership.BranchAccesses.Any(b => b.IsAllBranches);
        if (selectedBranchId.HasValue)
        {
            bool branchAllowed = allBranches || membership.BranchAccesses.Any(b => b.BranchId == selectedBranchId.Value);
            bool branchExists = await platformService.BranchBelongsToTenantAsync(targetTenantId, selectedBranchId.Value, cancellationToken);
            if (!branchAllowed || !branchExists)
            {
                return ServiceOutcome.Fail( 403, "BRANCH_ACCESS_DENIED", "Access denied",
                    "You do not have access to the requested branch.");
            }
        }

        var policy = await identityDb.SecurityPolicies.AsNoTracking()
            .FirstOrDefaultAsync(p => p.TenantId == targetTenantId, cancellationToken);
        if (policy is not null && !IdentityDomainRules.IsIpAllowed(client.RemoteIp, policy.IpAllowlistCidrs))
        {
            return ServiceOutcome.Fail(403, "IP_NOT_ALLOWED", "Network access denied",
                "Switching to this institution from your current IP address is blocked by its security policy.");
        }

        bool hasPrivileged = membership.Roles.Any(r => r.Role?.IsPrivileged == true);
        bool hasMfa = await identityDb.UserMfaMethods.AnyAsync(m => m.UserId == session.UserId && m.IsEnabled, cancellationToken);
        bool mfaSetupRequired = mfaOptions.Enabled
            && !hasMfa
            && (hasPrivileged || (policy is not null && policy.RequireMfaForAllUsers));

        Guid? previousTenantId = dbSession.ActiveTenantId;
        dbSession.IsPlatformMode = false;
        dbSession.ActiveTenantId = targetTenantId;
        dbSession.ActiveBranchId = selectedBranchId;
        dbSession.MfaSetupRequired = mfaSetupRequired;
        await identityDb.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        if (previousTenantId.HasValue)
        {
            await sessionService.InvalidateUserPermissionsAsync(session.UserId, previousTenantId.Value, cancellationToken);
        }
        await sessionService.InvalidateUserPermissionsAsync(session.UserId, targetTenantId, cancellationToken);

        await audit.RecordAsync(targetTenantId, selectedBranchId, session.UserId, "user", "auth.switch_context", "session",
            session.SessionId.ToString("D"), "succeeded", null, client.CorrelationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new
        {
            isPlatformMode = false,
            activeTenantId = targetTenantId,
            activeBranchId = selectedBranchId,
            mfaSetupRequired
        });
    }



    public async Task<ServiceOutcome> StepUpAsync(StepUpRequest request, AuthClientContext client, AuthCookieMutations cookies, CancellationToken cancellationToken)

    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: true);

        if (authErr is not null || session is null) { return authErr!; }

        var user = await identityDb.Users.FirstAsync(u => u.Id == session.UserId, cancellationToken);
        if (!passwordHasher.VerifyPassword(request.Password ?? string.Empty, user.PasswordHash))
        {
            return ServiceOutcome.Fail( 401, "STEP_UP_FAILED", "Verification failed", "Invalid password.");
        }

        bool hasMfa = mfaOptions.Enabled && await identityDb.UserMfaMethods.AnyAsync(m => m.UserId == user.Id && m.IsEnabled, cancellationToken);
        if (hasMfa)
        {
            bool ok = await VerifyTotpOrRecoveryCodeAsync(identityDb, user.Id, request.TotpCode ?? string.Empty,
                totpService, secretProtector, tokenGenerator, clock.UtcNow, cancellationToken);
            if (!ok)
            {
                return ServiceOutcome.Fail( 401, "STEP_UP_MFA_FAILED", "Verification failed", "Valid MFA code required.");
            }
        }

        var dbSession = await identityDb.UserSessions.FirstAsync(s => s.Id == session.SessionId, cancellationToken);
        dbSession.LastStepUpAtUtc = clock.UtcNow;
        await identityDb.SaveChangesAsync(cancellationToken);

        await audit.RecordAsync(session.ActiveTenantId, session.ActiveBranchId, user.Id, "user", "auth.step_up",
            "session", session.SessionId.ToString("D"), "succeeded", null, client.CorrelationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new { stepUpVerifiedAtUtc = dbSession.LastStepUpAtUtc });
    }



    public async Task<ServiceOutcome> ForgotPasswordAsync(ForgotPasswordRequest request, AuthClientContext client, AuthCookieMutations cookies, CancellationToken cancellationToken)

    {
        // Always return identical enumeration-resistant response (FR-IAM-002 / SEC-IAM-006)
        string normalizedEmail = (request.Email ?? string.Empty).Trim().ToUpperInvariant();
        var user = await identityDb.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail && u.IsActive, cancellationToken);

        if (user is not null)
        {
            string rawToken = tokenGenerator.GenerateOpaqueToken(32);
            identityDb.PasswordResetTokens.Add(new PasswordResetToken
            {
                UserId = user.Id,
                TokenHash = tokenGenerator.HashTokenSha256(rawToken),
                ExpiresAtUtc = clock.UtcNow.AddMinutes(30),
                CreatedAtUtc = clock.UtcNow
            });
            await identityDb.SaveChangesAsync(cancellationToken);

            if (smtpOptions.IsConfigured)
            {
                await emailSender.SendAsync(new EmailMessage(
                    user.Email,
                    "EduCare password reset request",
                    $"<p>Use this single-use token within 30 minutes to reset your password:</p><p><code>{rawToken}</code></p>",
                    $"Reset token (valid 30 min): {rawToken}",
                    null,
                    client.CorrelationId), cancellationToken);
            }
        }

        return new ServiceOutcome(202, Body: new
        {
            message = "If an account matches that email address, password recovery instructions have been queued."
        });
    }



    public async Task<ServiceOutcome> ResetPasswordAsync(ResetPasswordRequest request, AuthClientContext client, AuthCookieMutations cookies, CancellationToken cancellationToken)

    {
        var (resetPwValid, resetPwErr) = PasswordPolicy.Validate(request.NewPassword);
        if (!resetPwValid)
        {
            return ServiceOutcome.Fail(400, "WEAK_PASSWORD", "Weak password", resetPwErr);
        }

        string hash = tokenGenerator.HashTokenSha256(request.Token ?? string.Empty);
        DateTimeOffset now = clock.UtcNow;

        var record = await identityDb.PasswordResetTokens
            .FirstOrDefaultAsync(t => t.TokenHash == hash && t.UsedAtUtc == null && t.ExpiresAtUtc > now, cancellationToken);

        if (record is null)
        {
            return ServiceOutcome.Fail( 400, "RESET_TOKEN_INVALID", "Reset failed",
                "The password reset token is invalid or expired.");
        }

        var user = await identityDb.Users.FirstAsync(u => u.Id == record.UserId, cancellationToken);
        user.PasswordHash = passwordHasher.HashPassword(request.NewPassword!);
        user.MustChangePassword = false;
        user.FailedLoginCount = 0;
        user.LockoutEndsAtUtc = null;
        user.UpdatedAtUtc = now;
        record.UsedAtUtc = now;
        await identityDb.SaveChangesAsync(cancellationToken);

        // Revoke all active sessions after password reset (SEC-IAM-005)
        await sessionService.RevokeAllUserSessionsAsync(user.Id, "password_reset", cancellationToken);

        await audit.RecordAsync(null, null, user.Id, "user", "identity.password_reset", "user",
            user.Id.ToString("D"), "succeeded", null, client.CorrelationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new { passwordReset = true });
    }



    public async Task<ServiceOutcome> ChangePasswordAsync(ChangePasswordRequest request, AuthClientContext client, AuthCookieMutations cookies, CancellationToken cancellationToken)

    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: true);
        if (authErr is not null || session is null) { return authErr!; }

        var (changePwValid, changePwErr) = PasswordPolicy.Validate(request.NewPassword);
        if (!changePwValid)
        {
            return ServiceOutcome.Fail(400, "WEAK_PASSWORD", "Weak password", changePwErr);
        }

        if (session.ActiveTenantId.HasValue)
        {
            tenantContext.SetVerifiedTenant(session.ActiveTenantId.Value);
            await using var polTx = await identityDb.Database.BeginTransactionAsync(cancellationToken);
            var pol = await identityDb.SecurityPolicies.AsNoTracking()
                .FirstOrDefaultAsync(p => p.TenantId == session.ActiveTenantId.Value, cancellationToken);
            if (pol is not null && (request.NewPassword ?? string.Empty).Length < Math.Clamp(pol.MinPasswordLength, 8, 64))
            {
                return ServiceOutcome.Fail(400, "WEAK_PASSWORD", "Password too short",
                    $"Your institution requires passwords to be at least {pol.MinPasswordLength} characters long.");
            }
        }

        var user = await identityDb.Users.FirstAsync(u => u.Id == session.UserId, cancellationToken);
        if (!passwordHasher.VerifyPassword(request.CurrentPassword ?? string.Empty, user.PasswordHash))
        {
            return ServiceOutcome.Fail(401, "INVALID_CURRENT_PASSWORD", "Verification failed",
                "Current password is incorrect.");
        }

        if (passwordHasher.VerifyPassword(request.NewPassword ?? string.Empty, user.PasswordHash))
        {
            return ServiceOutcome.Fail(400, "PASSWORD_UNCHANGED", "Invalid password",
                "New password must differ from your current password.");
        }

        DateTimeOffset now = clock.UtcNow;
        user.PasswordHash = passwordHasher.HashPassword(request.NewPassword!);
        user.MustChangePassword = false;
        user.FailedLoginCount = 0;
        user.LockoutEndsAtUtc = null;
        user.UpdatedAtUtc = now;

        // Revoke all other active sessions so compromised sessions are kicked immediately (SEC-IAM-005)
        var otherSessions = await identityDb.UserSessions
            .Where(s => s.UserId == user.Id && s.Id != session.SessionId && s.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);
        foreach (var s in otherSessions)
        {
            s.RevokedAtUtc = now;
            s.RevokedReason = "password_changed";
        }

        var otherTokens = await identityDb.RefreshTokens
            .Where(rt => rt.UserId == user.Id && rt.SessionId != session.SessionId && rt.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);
        foreach (var rt in otherTokens)
        {
            rt.RevokedAtUtc = now;
            rt.RevokedReason = "password_changed";
        }

        await identityDb.SaveChangesAsync(cancellationToken);

        await audit.RecordAsync(session.ActiveTenantId, session.ActiveBranchId, user.Id, "user", "identity.password_changed", "user",
            user.Id.ToString("D"), "succeeded", $"revoked_other_sessions={otherSessions.Count}", client.CorrelationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new
        {
            changed = true,
            mustChangePassword = false,
            mfaSetupRequired = session.MfaSetupRequired,
            revokedOtherSessions = otherSessions.Count
        });
    }



    public async Task<ServiceOutcome> GetMeAsync(AuthClientContext client, AuthCookieMutations cookies, CancellationToken cancellationToken)

    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: true);

        if (authErr is not null || session is null) { return authErr!; }

        var user = await identityDb.Users.AsNoTracking().FirstAsync(u => u.Id == session.UserId, cancellationToken);
        bool mfaEnabled = await identityDb.UserMfaMethods.AsNoTracking()
            .AnyAsync(m => m.UserId == session.UserId && m.MethodType == "Totp" && m.IsEnabled, cancellationToken);

        // Load ALL active memberships belonging strictly to this user (app.user_id RLS)
        currentActor.SetActor(session.UserId, "user", true);
        tenantContext.Clear();
        List<UserTenantMembership> memberships;
        await using (var tx = await identityDb.Database.BeginTransactionAsync(cancellationToken))
        {
            memberships = await identityDb.UserTenantMemberships
                .AsNoTracking()
                .Where(m => m.UserId == session.UserId && m.IsActive)
                .ToListAsync(cancellationToken);
        }

        var summaries = await platformService.GetTenantSummariesAsync(
            memberships.Select(m => m.TenantId).Distinct().ToArray(),
            cancellationToken);

        var membershipDtos = memberships
            .Where(m => summaries.ContainsKey(m.TenantId))
            .Select(m =>
            {
                var summary = summaries[m.TenantId];
                return new
                {
                    membershipId = m.Id,
                    tenantId = m.TenantId,
                    slug = summary.Slug,
                    name = summary.Name,
                    institutionType = summary.InstitutionType switch { 1 => "School", 2 => "Coaching", 3 => "Hybrid", _ => "School" },
                    status = summary.Status switch { 1 => "PendingVerification", 2 => "Active", 3 => "GracePeriod", 4 => "RestrictedReadOnly", 5 => "Suspended", 6 => "Offboarding", 7 => "Closed", _ => "Active" },
                    timezone = summary.DefaultTimezone,
                    currency = summary.DefaultCurrency,
                    branches = summary.Branches
                };
            })
            .ToList();

        string? subscriptionStatus = null;
        DateTimeOffset? trialEndsAtUtc = null;
        int? trialDaysRemaining = null;
        bool isTrialExpired = false;
        if (session.ActiveTenantId.HasValue)
        {
            var entitlementResolver = serviceProvider.GetService<IEntitlementResolver>();
            if (entitlementResolver is not null)
            {
                var resolved = await entitlementResolver.ResolveAsync(session.ActiveTenantId.Value, cancellationToken);
                subscriptionStatus = resolved.SubscriptionStatus;
                trialEndsAtUtc = resolved.TrialEndsAtUtc;
                isTrialExpired = resolved.IsTrialExpired;
                if (string.Equals(subscriptionStatus, "Trialing", StringComparison.OrdinalIgnoreCase) && trialEndsAtUtc.HasValue)
                {
                    double remDays = (trialEndsAtUtc.Value - clock.UtcNow).TotalDays;
                    trialDaysRemaining = remDays <= 0 ? 0 : (int)Math.Ceiling(remDays);
                }
            }
        }

        return ServiceOutcome.Ok(new
        {
            sessionId = session.SessionId,
            userId = user.Id,
            email = user.Email,
            fullName = user.FullName,
            isEmailVerified = user.IsEmailVerified,
            mustChangePassword = user.MustChangePassword,
            isPlatformSuperAdmin = user.IsPlatformSuperAdmin || string.Equals(user.PlatformRoleCode, RoleCodes.PlatformSuperAdmin, StringComparison.OrdinalIgnoreCase),
            isPlatformSupportAgent = user.IsPlatformSupportAgent || string.Equals(user.PlatformRoleCode, RoleCodes.PlatformSupport, StringComparison.OrdinalIgnoreCase),
            platformRoleCode = SessionAuthService.ResolvePlatformRoleCode(user),
            isPlatformMode = session.IsPlatformMode,
            activeTenantId = session.ActiveTenantId,
            activeBranchId = session.ActiveBranchId,
            mfaEnabled,
            mfaPaused = !mfaOptions.Enabled,
            mfaVerified = session.MfaVerified,
            mfaSetupRequired = mfaOptions.Enabled && session.MfaSetupRequired,
            subscriptionStatus,
            trialEndsAtUtc,
            trialDaysRemaining,
            isTrialExpired,
            lastStepUpAtUtc = session.LastStepUpAtUtc,
            roles = session.Roles,
            permissions = session.Permissions,
            allBranchesAllowed = session.AllBranchesAllowed,
            allowedBranchIds = session.AllowedBranchIds,
            memberships = membershipDtos
        });
    }



    public async Task<ServiceOutcome> ListSessionsAsync(AuthClientContext client, AuthCookieMutations cookies, CancellationToken cancellationToken)

    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: true);

        if (authErr is not null || session is null) { return authErr!; }

        DateTimeOffset now = clock.UtcNow;
        var items = await identityDb.UserSessions
            .AsNoTracking()
            .Where(s => s.UserId == session.UserId && s.RevokedAtUtc == null && s.ExpiresAtUtc > now)
            .OrderByDescending(s => s.LastSeenAtUtc)
            .Take(50)
            .Select(s => new
            {
                id = s.Id,
                isCurrent = s.Id == session.SessionId,
                deviceLabel = s.DeviceLabel,
                activeTenantId = s.ActiveTenantId,
                activeBranchId = s.ActiveBranchId,
                mfaVerified = s.MfaVerified,
                createdAtUtc = s.CreatedAtUtc,
                lastSeenAtUtc = s.LastSeenAtUtc,
                expiresAtUtc = s.ExpiresAtUtc
            })
            .ToListAsync(cancellationToken);

        return ServiceOutcome.Ok(items);
    }



    public async Task<ServiceOutcome> RevokeSessionAsync(Guid sessionId, AuthClientContext client, AuthCookieMutations cookies, CancellationToken cancellationToken)

    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: true);

        if (authErr is not null || session is null) { return authErr!; }

        var target = await identityDb.UserSessions
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == session.UserId, cancellationToken);
        if (target is null)
        {
            return ServiceOutcome.Fail( 404, "SESSION_NOT_FOUND", "Not found", "Session not found.");
        }

        await sessionService.RevokeSessionAsync(sessionId, "user_revoked", cancellationToken);
        await audit.RecordAsync(session.ActiveTenantId, session.ActiveBranchId, session.UserId, "user",
            "auth.session_revoked", "session", sessionId.ToString("D"), "succeeded", null, client.CorrelationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new { revoked = true, sessionId });
    }



    public async Task<ServiceOutcome> SetupTotpAsync(AuthClientContext client, AuthCookieMutations cookies, CancellationToken cancellationToken)

    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: true);

        if (authErr is not null || session is null) { return authErr!; }

        if (!mfaOptions.Enabled)
        {
            return ServiceOutcome.Fail(403, "MFA_PAUSED", "MFA temporarily paused",
                "Two-factor authentication enrollment is temporarily paused by platform configuration.");
        }

        var existing = await identityDb.UserMfaMethods
            .FirstOrDefaultAsync(m => m.UserId == session.UserId && m.MethodType == "Totp", cancellationToken);
        if (existing is not null && existing.IsEnabled)
        {
            return ServiceOutcome.Fail( 409, "MFA_ALREADY_ENABLED", "MFA already active",
                "TOTP MFA is already enabled on this account.");
        }

        string base32Secret = totpService.GenerateBase32Secret();
        string encrypted = secretProtector.Protect(base32Secret);

        if (existing is null)
        {
            existing = new UserMfaMethod
            {
                UserId = session.UserId,
                MethodType = "Totp",
                EncryptedSecret = encrypted,
                IsVerified = false,
                IsEnabled = false,
                CreatedAtUtc = clock.UtcNow
            };
            identityDb.UserMfaMethods.Add(existing);
        }
        else
        {
            existing.EncryptedSecret = encrypted;
            existing.IsVerified = false;
            existing.IsEnabled = false;
            existing.LastUsedTimeStep = null;
        }

        await identityDb.SaveChangesAsync(cancellationToken);

        string uri = totpService.BuildOtpAuthUri("EduCare", session.Email, base32Secret);
        return ServiceOutcome.Ok(new { manualEntryKey = base32Secret, otpAuthUri = uri });
    }



    public async Task<ServiceOutcome> ConfirmTotpAsync(ConfirmTotpRequest request, AuthClientContext client, AuthCookieMutations cookies, CancellationToken cancellationToken)

    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: true);

        if (authErr is not null || session is null) { return authErr!; }

        if (!mfaOptions.Enabled)
        {
            return ServiceOutcome.Fail(403, "MFA_PAUSED", "MFA temporarily paused",
                "Two-factor authentication enrollment is temporarily paused by platform configuration.");
        }

        var method = await identityDb.UserMfaMethods
            .FirstOrDefaultAsync(m => m.UserId == session.UserId && m.MethodType == "Totp", cancellationToken);
        if (method is null)
        {
            return ServiceOutcome.Fail( 400, "MFA_SETUP_NOT_STARTED", "Setup required",
                "Start TOTP setup before confirming.");
        }

        string secret = secretProtector.Unprotect(method.EncryptedSecret);
        DateTimeOffset now = clock.UtcNow;
        if (!totpService.VerifyCode(secret, request.Code, now, method.LastUsedTimeStep, out long step))
        {
            return ServiceOutcome.Fail( 400, "INVALID_TOTP", "Invalid code", "The 6-digit TOTP code did not match.");
        }

        method.IsVerified = true;
        method.IsEnabled = true;
        method.LastUsedTimeStep = step;
        method.VerifiedAtUtc = now;

        // Replace recovery codes with 8 fresh single-use hashed codes
        var oldCodes = await identityDb.UserMfaRecoveryCodes.Where(c => c.UserId == session.UserId).ToListAsync(cancellationToken);
        identityDb.UserMfaRecoveryCodes.RemoveRange(oldCodes);

        var plainCodes = new List<string>(8);
        for (int i = 0; i < 8; i++)
        {
            string code = $"{tokenGenerator.GenerateOpaqueToken(16)[..5].ToUpperInvariant()}-{tokenGenerator.GenerateOpaqueToken(16)[..5].ToUpperInvariant()}";
            plainCodes.Add(code);
            identityDb.UserMfaRecoveryCodes.Add(new UserMfaRecoveryCode
            {
                UserId = session.UserId,
                CodeHash = tokenGenerator.HashTokenSha256(code),
                CreatedAtUtc = now
            });
        }

        var dbSession = await identityDb.UserSessions.FirstAsync(s => s.Id == session.SessionId, cancellationToken);
        dbSession.MfaVerified = true;
        dbSession.MfaSetupRequired = false;
        dbSession.LastStepUpAtUtc = now;

        await identityDb.SaveChangesAsync(cancellationToken);

        if (session.ActiveTenantId.HasValue)
        {
            await sessionService.InvalidateUserPermissionsAsync(session.UserId, session.ActiveTenantId.Value, cancellationToken);
        }

        await audit.RecordAsync(session.ActiveTenantId, session.ActiveBranchId, session.UserId, "user",
            "identity.mfa_enabled", "user_mfa", method.Id.ToString("D"), "succeeded", null, client.CorrelationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new { mfaEnabled = true, recoveryCodes = plainCodes });
    }



    public async Task<ServiceOutcome> DisableTotpAsync(DisableTotpRequest request, AuthClientContext client, AuthCookieMutations cookies, CancellationToken cancellationToken)

    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);

        if (authErr is not null || session is null) { return authErr!; }

        if (!mfaOptions.Enabled)
        {
            return ServiceOutcome.Fail(403, "MFA_PAUSED", "MFA temporarily paused",
                "Two-factor authentication changes are temporarily paused by platform configuration.");
        }

        // SEC-IAM-001: disabling MFA requires recent step-up + password + TOTP verification
        if (!authz.HasRecentStepUp(TimeSpan.FromMinutes(10)))
        {
            return ServiceOutcome.Fail( 403, "STEP_UP_REQUIRED", "Step-up authentication required",
                "Verify your identity via /api/v1/auth/step-up before disabling MFA.");
        }

        var user = await identityDb.Users.FirstAsync(u => u.Id == session.UserId, cancellationToken);

        // Enforce mandatory MFA: privileged roles and RequireMfaForAllUsers tenants cannot disable MFA.
        bool hasPrivilegedTenantRole = false;
        bool requireAllPolicy = false;
        if (session.ActiveTenantId.HasValue)
        {
            tenantContext.SetVerifiedTenant(session.ActiveTenantId.Value);
            await using var mfaTx = await identityDb.Database.BeginTransactionAsync(cancellationToken);
            hasPrivilegedTenantRole = await identityDb.UserRoles
                .AsNoTracking()
                .AnyAsync(ur => ur.TenantId == session.ActiveTenantId.Value
                    && ur.Membership!.UserId == user.Id
                    && ur.Membership.IsActive
                    && ur.Role!.IsPrivileged, cancellationToken);
            requireAllPolicy = await identityDb.SecurityPolicies
                .AsNoTracking()
                .AnyAsync(p => p.TenantId == session.ActiveTenantId.Value && p.RequireMfaForAllUsers, cancellationToken);
        }

        if (!IdentityDomainRules.CanDisableMfa(
            SessionAuthService.IsPlatformAccount(user),
            SessionAuthService.ResolvePlatformRoleCode(user),
            hasPrivilegedTenantRole,
            requireAllPolicy))
        {
            return ServiceOutcome.Fail(403, "MFA_MANDATORY_FOR_ROLE", "MFA cannot be disabled",
                "Multi-factor authentication is mandatory for your role or institution security policy and cannot be disabled.");
        }

        if (!passwordHasher.VerifyPassword(request.Password ?? string.Empty, user.PasswordHash))
        {
            return ServiceOutcome.Fail( 401, "INVALID_PASSWORD", "Denied", "Current password is incorrect.");
        }

        bool ok = await VerifyTotpOrRecoveryCodeAsync(identityDb, user.Id, request.TotpCode ?? string.Empty,
            totpService, secretProtector, tokenGenerator, clock.UtcNow, cancellationToken);
        if (!ok)
        {
            return ServiceOutcome.Fail( 401, "INVALID_TOTP", "Denied", "Valid MFA code required.");
        }

        var method = await identityDb.UserMfaMethods
            .FirstOrDefaultAsync(m => m.UserId == user.Id && m.MethodType == "Totp", cancellationToken);
        if (method is not null)
        {
            identityDb.UserMfaMethods.Remove(method);
        }

        var codes = await identityDb.UserMfaRecoveryCodes.Where(c => c.UserId == user.Id).ToListAsync(cancellationToken);
        identityDb.UserMfaRecoveryCodes.RemoveRange(codes);
        await identityDb.SaveChangesAsync(cancellationToken);

        await audit.RecordAsync(session.ActiveTenantId, session.ActiveBranchId, user.Id, "user",
            "identity.mfa_disabled", "user", user.Id.ToString("D"), "succeeded", "step_up_verified", client.CorrelationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new { mfaEnabled = false });
    }



    public Task<ServiceOutcome> AcceptInvitationAsync(AcceptInvitationRequest request, AuthClientContext client, AuthCookieMutations cookies, CancellationToken cancellationToken)
    {
        _ = request;
        _ = client;
        _ = cookies;
        _ = cancellationToken;
        return Task.FromResult(ServiceOutcome.Fail(
            403,
            "DIRECT_ACCOUNT_CREATION_ONLY",
            "Self-service invitation signup disabled",
            "User accounts are created directly by your institution owner or admin. Sign in with the email and temporary password sent to your inbox."));
    }

}

