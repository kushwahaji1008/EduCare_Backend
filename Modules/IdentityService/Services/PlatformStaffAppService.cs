using System.Net;
using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Ports;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Messaging;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Application.Security;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Identity.Domain;
using EduCare.Modules.Identity.Models;
using EduCare.Modules.Identity.Persistence;
using EduCare.Modules.Identity.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace EduCare.Modules.Identity.Services;

/// <summary>
/// Manages global SaaS control-plane staff across the 8 platform roles:
/// Super Admin, Operations Manager, Billing &amp; Finance, Support Agent, Developer / SRE,
/// Security &amp; Compliance Auditor, Sales / Partner Manager, and Read-Only Viewer.
/// Strictly restricted to IsPlatformMode sessions with platform.staff.* permissions.
/// </summary>
public sealed class PlatformStaffAppService(
    IAuthorizationPolicyContext authz,
    IdentityDbContext db,
    IPasswordHasher passwordHasher,
    IEmailSender emailSender,
    SmtpOptions smtpOptions,
    IConfiguration configuration,
    IAuditEventRecorder audit,
    IClock clock,
    MfaFeatureOptions mfaOptions)
{
    private (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) Authorize(string permissionCode)
    {
        var session = authz.CurrentSession;
        if (session is null)
        {
            return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in through the Platform Admin portal."));
        }

        if (session.MfaSetupRequired)
        {
            return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA required", "Enroll TOTP MFA before accessing SaaS staff administration."));
        }

        if (!session.IsPlatformMode)
        {
            return (null, ServiceOutcome.Fail(403, "PLATFORM_SCOPE_REQUIRED", "Platform scope required", "This endpoint requires a Platform Admin portal session."));
        }

        if (!authz.HasPermission(permissionCode))
        {
            return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'."));
        }

        return (session, null);
    }

    public async Task<ServiceOutcome> ListPlatformRolesAsync(CancellationToken cancellationToken)
    {
        var (_, err) = Authorize(PermissionCodes.PlatformStaffRead);
        if (err is not null) { return err; }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.platform_scope', 'true', true);", cancellationToken);

        var roles = await db.Roles
            .AsNoTracking()
            .Include(r => r.RolePermissions).ThenInclude(rp => rp.Permission)
            .Where(r => r.TenantId == null && RoleCodes.AllPlatformRoles.Contains(r.Code))
            .OrderBy(r => r.Code)
            .Select(r => new
            {
                r.Id,
                r.Code,
                r.Name,
                r.Description,
                r.IsPrivileged,
                permissions = r.RolePermissions
                    .Where(rp => rp.Permission != null)
                    .Select(rp => rp.Permission!.Code)
                    .OrderBy(c => c)
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        return ServiceOutcome.Ok(roles);
    }

    public async Task<ServiceOutcome> ListStaffAsync(CancellationToken cancellationToken)
    {
        var (_, err) = Authorize(PermissionCodes.PlatformStaffRead);
        if (err is not null) { return err; }

        var users = await db.Users
            .AsNoTracking()
            .Where(u => u.IsPlatformSuperAdmin || u.IsPlatformSupportAgent || (u.PlatformRoleCode != null && RoleCodes.AllPlatformRoles.Contains(u.PlatformRoleCode)))
            .OrderByDescending(u => u.IsActive)
            .ThenBy(u => u.FullName)
            .ToListAsync(cancellationToken);

        var userIds = users.Select(u => u.Id).ToList();
        var mfaEnabledUserIds = (await db.UserMfaMethods
            .AsNoTracking()
            .Where(m => userIds.Contains(m.UserId) && m.MethodType == "Totp" && m.IsEnabled)
            .Select(m => m.UserId)
            .ToListAsync(cancellationToken))
            .ToHashSet();

        var items = users.Select(u => new
        {
            userId = u.Id,
            fullName = u.FullName,
            email = u.Email,
            phone = u.Phone,
            roleCode = SessionAuthService.ResolvePlatformRoleCode(u) ?? RoleCodes.PlatformSupport,
            isActive = u.IsActive,
            mfaEnabled = mfaEnabledUserIds.Contains(u.Id),
            mustChangePassword = u.MustChangePassword,
            lastLoginAtUtc = u.LastLoginAtUtc,
            createdAtUtc = u.CreatedAtUtc
        });

        return ServiceOutcome.Ok(items);
    }

    public async Task<ServiceOutcome> CreateStaffAsync(CreatePlatformStaffRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = Authorize(PermissionCodes.PlatformStaffManage);
        if (err is not null || session is null) { return err!; }

        string fullName = (request.FullName ?? string.Empty).Trim();
        string email = (request.Email ?? string.Empty).Trim().ToLowerInvariant();
        string roleCode = (request.RoleCode ?? string.Empty).Trim();

        if (fullName.Length < 2 || fullName.Length > 160)
        {
            return ServiceOutcome.Fail(400, "INVALID_NAME", "Invalid name", "Full name must be between 2 and 160 characters.");
        }

        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@', StringComparison.Ordinal) || email.Length > 256)
        {
            return ServiceOutcome.Fail(400, "INVALID_EMAIL", "Invalid email", "Enter a valid work email address.");
        }

        if (!RoleCodes.IsPlatformRole(roleCode))
        {
            return ServiceOutcome.Fail(400, "INVALID_PLATFORM_ROLE", "Invalid platform role",
                $"Role must be one of: {string.Join(", ", RoleCodes.AllPlatformRoles)}.");
        }

        if (!smtpOptions.IsConfigured)
        {
            return ServiceOutcome.Fail(
                503,
                "CONFIGURATION_MISSING",
                "Email delivery unavailable",
                $"SMTP is required to email login credentials to newly created SaaS staff. Missing required environment variables: {string.Join(", ", smtpOptions.GetMissingKeys())}.");
        }

        string normalizedEmail = email.ToUpperInvariant();
        bool exists = await db.Users.AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);
        if (exists)
        {
            return ServiceOutcome.Fail(409, "EMAIL_ALREADY_EXISTS", "Already exists", "An account with this email already exists.");
        }

        string canonicalRole = RoleCodes.AllPlatformRoles.First(r => string.Equals(r, roleCode, StringComparison.OrdinalIgnoreCase));
        string temporaryPassword = PasswordPolicy.GenerateTemporaryPassword(16);
        DateTimeOffset now = clock.UtcNow;

        var user = new User
        {
            Email = email,
            NormalizedEmail = normalizedEmail,
            FullName = fullName,
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            PasswordHash = passwordHasher.HashPassword(temporaryPassword),
            IsEmailVerified = true,
            EmailVerifiedAtUtc = now,
            IsActive = true,
            MustChangePassword = true,
            IsPlatformSuperAdmin = string.Equals(canonicalRole, RoleCodes.PlatformSuperAdmin, StringComparison.Ordinal),
            IsPlatformSupportAgent = string.Equals(canonicalRole, RoleCodes.PlatformSupport, StringComparison.Ordinal),
            PlatformRoleCode = canonicalRole,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        string adminPortalUrl = (configuration["EDUCARE_PLATFORM_ADMIN_URL"] ?? "http://127.0.0.1:5200").TrimEnd('/');
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);

        string firstLoginNotice = mfaOptions.Enabled
            ? "You must change your password and enroll TOTP MFA on first sign-in."
            : "You must change your password on first sign-in.";

        await emailSender.SendAsync(new EmailMessage(
            user.Email,
            "Your EduCare SaaS Platform Admin Account",
            $"<p>Hello {WebUtility.HtmlEncode(user.FullName)},</p><p>A SaaS Platform staff account has been created for you with role <strong>{WebUtility.HtmlEncode(canonicalRole)}</strong>.</p><p><strong>Portal URL:</strong> <a href=\"{WebUtility.HtmlEncode(adminPortalUrl)}\">{WebUtility.HtmlEncode(adminPortalUrl)}</a><br/><strong>Username:</strong> <code>{WebUtility.HtmlEncode(user.Email)}</code><br/><strong>Temporary Password:</strong> <code>{WebUtility.HtmlEncode(temporaryPassword)}</code></p><p>{firstLoginNotice}</p>",
            $"Hello {user.FullName},\nYour SaaS Platform staff account ({canonicalRole}) is ready.\nPortal URL: {adminPortalUrl}\nUsername: {user.Email}\nTemporary Password: {temporaryPassword}\n{firstLoginNotice}",
            null,
            correlationId), cancellationToken);

        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(null, null, session.UserId, "platform-admin",
            "platform.staff_created", "user", user.Id.ToString("D"),
            "succeeded", canonicalRole, correlationId, null,
            JsonSerializer.Serialize(new { targetUserId = user.Id, roleCode = canonicalRole, deliveryStatus = "sent" }),
            cancellationToken: cancellationToken);

        return ServiceOutcome.Created($"/api/v1/platform/staff/{user.Id}", new
        {
            userId = user.Id,
            user.FullName,
            user.Email,
            roleCode = canonicalRole,
            user.IsActive,
            user.MustChangePassword,
            deliveryStatus = "sent"
        });
    }

    public async Task<ServiceOutcome> UpdateStaffRoleAsync(Guid userId, UpdatePlatformStaffRoleRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = Authorize(PermissionCodes.PlatformStaffManage);
        if (err is not null || session is null) { return err!; }

        if (!RoleCodes.IsPlatformRole(request.RoleCode))
        {
            return ServiceOutcome.Fail(400, "INVALID_PLATFORM_ROLE", "Invalid platform role",
                $"Role must be one of: {string.Join(", ", RoleCodes.AllPlatformRoles)}.");
        }

        string canonicalRole = RoleCodes.AllPlatformRoles.First(r => string.Equals(r, request.RoleCode, StringComparison.OrdinalIgnoreCase));
        if (userId == session.UserId && !string.Equals(canonicalRole, RoleCodes.PlatformSuperAdmin, StringComparison.Ordinal))
        {
            return ServiceOutcome.Fail(400, "SELF_DEMOTION_FORBIDDEN", "Cannot demote yourself", "Another Super Admin must change your role.");
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null || !SessionAuthService.IsPlatformAccount(user))
        {
            return ServiceOutcome.Fail(404, "STAFF_NOT_FOUND", "Not found", "SaaS staff account not found.");
        }

        string? previous = SessionAuthService.ResolvePlatformRoleCode(user);
        user.PlatformRoleCode = canonicalRole;
        user.IsPlatformSuperAdmin = string.Equals(canonicalRole, RoleCodes.PlatformSuperAdmin, StringComparison.Ordinal);
        user.IsPlatformSupportAgent = string.Equals(canonicalRole, RoleCodes.PlatformSupport, StringComparison.Ordinal);
        user.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        await audit.RecordAsync(null, null, session.UserId, "platform-admin",
            "platform.staff_role_updated", "user", user.Id.ToString("D"),
            "succeeded", $"{previous}->{canonicalRole}", correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new { userId, previousRole = previous, roleCode = canonicalRole });
    }

    public async Task<ServiceOutcome> UpdateStaffStatusAsync(Guid userId, UpdatePlatformStaffStatusRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = Authorize(PermissionCodes.PlatformStaffManage);
        if (err is not null || session is null) { return err!; }

        if (userId == session.UserId && !request.IsActive)
        {
            return ServiceOutcome.Fail(400, "SELF_DEACTIVATION_FORBIDDEN", "Cannot deactivate yourself", "Another Super Admin must deactivate your account.");
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null || !SessionAuthService.IsPlatformAccount(user))
        {
            return ServiceOutcome.Fail(404, "STAFF_NOT_FOUND", "Not found", "SaaS staff account not found.");
        }

        user.IsActive = request.IsActive;
        user.UpdatedAtUtc = clock.UtcNow;

        if (!request.IsActive)
        {
            DateTimeOffset now = clock.UtcNow;
            var activeSessions = await db.UserSessions
                .Where(s => s.UserId == user.Id && s.RevokedAtUtc == null)
                .ToListAsync(cancellationToken);
            foreach (var s in activeSessions)
            {
                s.RevokedAtUtc = now;
                s.RevokedReason = "staff_deactivated";
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        await audit.RecordAsync(null, null, session.UserId, "platform-admin",
            request.IsActive ? "platform.staff_activated" : "platform.staff_deactivated", "user", user.Id.ToString("D"),
            "succeeded", null, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new { userId, isActive = request.IsActive });
    }
}
