using Microsoft.AspNetCore.Http;

using EduCare.BuildingBlocks.Abstractions.Ports;

using System.Text.Json;

using EduCare.BuildingBlocks.Security;

using EduCare.BuildingBlocks.Application.Messaging;

using EduCare.BuildingBlocks.Application.Security;

using EduCare.BuildingBlocks.Domain.Abstractions;

using System.Globalization;
using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.Modules.Platform.Contracts;

using EduCare.Modules.Platform.Domain;

using EduCare.Modules.Platform.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using EduCare.BuildingBlocks.Application.Caching;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.Modules.Platform.Models;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Platform.Services;

public sealed class TenantsAppService(
    IAuthorizationPolicyContext authz,
    PlatformDbContext db,
    IEntitlementResolver entitlementResolver,
    IAuditEventRecorder audit,
    IClock clock,
    ITokenGenerator tokenGenerator,
    IEmailSender emailSender,
    SmtpOptions smtpOptions,
    IServiceProvider serviceProvider)
{
    private static readonly TimeSpan SettingsCacheTtl = TimeSpan.FromMinutes(30);
    private static string SettingsCacheKey(Guid tenantId) => $"tenant:{tenantId:D}:settings";

    private sealed record TenantSettingsCacheDto(
        Guid Id,
        string Slug,
        string Name,
        string InstitutionType,
        string Status,
        string ContactEmail,
        DateTimeOffset? EmailVerifiedAtUtc,
        string DefaultTimezone,
        string DefaultCurrency,
        string Locale,
        string BrandingDisplayName,
        string? SupportEmail,
        string? SupportPhone,
        int WorkingDaysMask,
        int AcademicYearStartMonth,
        string DateFormat,
        string? GstNumber,
        string PrimaryColorHex,
        string? LogoObjectKey,
        int AttendanceThresholdPercent,
        int LateFeeGraceDays);


    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckAuthenticated(IAuthorizationPolicyContext ctx, bool allowDuringMfaSetup = false)
    {
        var session = ctx.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired && !allowDuringMfaSetup) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA enrollment required", "Your role requires MFA enrollment before accessing this resource.")); }
        return (session, null);
    }

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckPermission(IAuthorizationPolicyContext ctx, string permissionCode, bool requireTenantScope = false, bool requirePlatformScope = false)
    {
        var (session, err) = CheckAuthenticated(ctx);
        if (err is not null || session is null) { return (null, err); }
        if (requirePlatformScope && !session.IsPlatformMode) { return (null, ServiceOutcome.Fail(403, "PLATFORM_SCOPE_REQUIRED", "Platform scope required", "Switch to Platform Control Plane context to perform this action.")); }
        if (requireTenantScope && !session.ActiveTenantId.HasValue) { return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant scope required", "Select an active institution tenant to perform this action.")); }
        if (!ctx.HasPermission(permissionCode)) { return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'.")); }
        return (session, null);
    }


    public async Task<ServiceOutcome> GetSettingsAsync(CancellationToken cancellationToken)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.TenantSettingsRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        var cache = serviceProvider.GetService<IDistributedCacheService>();
        if (cache is not null)
        {
            var cached = await cache.GetAsync<TenantSettingsCacheDto>(SettingsCacheKey(tenantId), cancellationToken);
            if (cached is not null)
            {
                return ServiceOutcome.Ok(cached);
            }
        }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var tenant = await db.Tenants.AsNoTracking().Include(t => t.Settings)
            .FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken);
        if (tenant is null)
        {
            return ServiceOutcome.Fail( 404, "TENANT_NOT_FOUND", "Not found", "Institution not found.");
        }

        var dto = new TenantSettingsCacheDto(
            tenant.Id,
            tenant.Slug,
            tenant.Name,
            tenant.InstitutionType.ToString(),
            tenant.Status.ToString(),
            tenant.ContactEmail,
            tenant.EmailVerifiedAtUtc,
            tenant.DefaultTimezone,
            tenant.DefaultCurrency,
            tenant.Locale,
            tenant.Settings?.BrandingDisplayName ?? tenant.Name,
            tenant.Settings?.SupportEmail,
            tenant.Settings?.SupportPhone,
            tenant.Settings?.WorkingDaysMask ?? 63,
            tenant.Settings?.AcademicYearStartMonth ?? 4,
            tenant.Settings?.DateFormat ?? "dd MMM yyyy",
            tenant.Settings?.GstNumber,
            tenant.Settings?.PrimaryColorHex ?? "#0f172a",
            tenant.Settings?.LogoObjectKey,
            tenant.Settings?.AttendanceThresholdPercent ?? 75,
            tenant.Settings?.LateFeeGraceDays ?? 5);

        if (cache is not null)
        {
            await cache.SetAsync(SettingsCacheKey(tenantId), dto, SettingsCacheTtl, cancellationToken);
        }

        return ServiceOutcome.Ok(dto);
    }



    public async Task<ServiceOutcome> UpdateSettingsAsync(UpdateTenantSettingsRequest request, string correlationId, CancellationToken cancellationToken)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.TenantSettingsWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        try
        {
            _ = TimeZoneInfo.FindSystemTimeZoneById(request.DefaultTimezone);
        }
        catch
        {
            return ServiceOutcome.Fail( 400, "INVALID_TIMEZONE", "Invalid timezone", "Provide a valid IANA/system timezone identifier.");
        }

        if (!PlatformLifecycleRules.IsValidHexColor(request.PrimaryColorHex))
        {
            return ServiceOutcome.Fail(400, "INVALID_COLOR", "Invalid branding color", "Primary color must be a 6-digit hex code (e.g. #0f172a).");
        }

        if (request.AttendanceThresholdPercent.HasValue && request.AttendanceThresholdPercent.Value is < 1 or > 100)
        {
            return ServiceOutcome.Fail(400, "INVALID_ATTENDANCE_THRESHOLD", "Invalid threshold", "Attendance threshold must be between 1 and 100%.");
        }

        if (request.LateFeeGraceDays.HasValue && request.LateFeeGraceDays.Value is < 0 or > 90)
        {
            return ServiceOutcome.Fail(400, "INVALID_GRACE_DAYS", "Invalid grace days", "Late-fee grace days must be between 0 and 90.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var tenant = await db.Tenants.Include(t => t.Settings).FirstAsync(t => t.Id == tenantId, cancellationToken);
        tenant.DefaultTimezone = request.DefaultTimezone.Trim();
        tenant.DefaultCurrency = request.DefaultCurrency.Trim().ToUpperInvariant();
        tenant.UpdatedAtUtc = now;

        tenant.Settings ??= new TenantSettings { TenantId = tenantId };
        tenant.Settings.BrandingDisplayName = request.BrandingDisplayName.Trim();
        tenant.Settings.SupportEmail = request.SupportEmail?.Trim();
        tenant.Settings.SupportPhone = request.SupportPhone?.Trim();
        tenant.Settings.WorkingDaysMask = request.WorkingDaysMask;
        tenant.Settings.AcademicYearStartMonth = Math.Clamp(request.AcademicYearStartMonth, 1, 12);
        tenant.Settings.DateFormat = string.IsNullOrWhiteSpace(request.DateFormat) ? "dd MMM yyyy" : request.DateFormat.Trim();
        if (request.GstNumber is not null) { tenant.Settings.GstNumber = string.IsNullOrWhiteSpace(request.GstNumber) ? null : request.GstNumber.Trim().ToUpperInvariant(); }
        if (!string.IsNullOrWhiteSpace(request.PrimaryColorHex)) { tenant.Settings.PrimaryColorHex = request.PrimaryColorHex.Trim().ToLowerInvariant(); }
        if (request.LogoObjectKey is not null) { tenant.Settings.LogoObjectKey = string.IsNullOrWhiteSpace(request.LogoObjectKey) ? null : request.LogoObjectKey.Trim(); }
        if (request.AttendanceThresholdPercent.HasValue) { tenant.Settings.AttendanceThresholdPercent = request.AttendanceThresholdPercent.Value; }
        if (request.LateFeeGraceDays.HasValue) { tenant.Settings.LateFeeGraceDays = request.LateFeeGraceDays.Value; }
        tenant.Settings.UpdatedAtUtc = now;

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        var cache = serviceProvider.GetService<IDistributedCacheService>();
        if (cache is not null)
        {
            await cache.RemoveAsync(SettingsCacheKey(tenantId), cancellationToken);
        }

        await audit.RecordAsync(tenantId, session.ActiveBranchId, session.UserId, "user",
            "tenant.settings_updated", "tenant", tenantId.ToString("D"), "succeeded", null, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new { updated = true });
    }



    public async Task<ServiceOutcome> GetOnboardingAsync(CancellationToken cancellationToken)

    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null || !session.ActiveTenantId.HasValue)
        {
            return err ?? ServiceOutcome.Fail( 403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active tenant.");
        }

        Guid tenantId = session.ActiveTenantId.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var steps = await db.TenantOnboardingSteps.AsNoTracking()
            .Where(s => s.TenantId == tenantId)
            .OrderBy(s => s.SortOrder)
            .ToListAsync(cancellationToken);

        int completed = steps.Count(s => s.IsCompleted);
        return ServiceOutcome.Ok(new
        {
            total = steps.Count,
            completed,
            percentComplete = steps.Count == 0 ? 0 : (int)Math.Round(completed * 100.0 / steps.Count),
            steps
        });
    }



    public async Task<ServiceOutcome> CompleteOnboardingStepAsync(string stepKey, CancellationToken cancellationToken)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.OnboardingManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var step = await db.TenantOnboardingSteps
            .FirstOrDefaultAsync(s => s.TenantId == tenantId && s.StepKey == stepKey, cancellationToken);
        if (step is null)
        {
            return ServiceOutcome.Fail( 404, "STEP_NOT_FOUND", "Not found", "Onboarding step not found.");
        }

        step.IsCompleted = true;
        step.CompletedAtUtc = clock.UtcNow;
        step.CompletedByUserId = session.UserId;
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return ServiceOutcome.Ok(step);
    }



    public async Task<ServiceOutcome> ListBranchesAsync(CancellationToken cancellationToken)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.BranchesRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var query = db.Branches.AsNoTracking().Where(b => b.TenantId == tenantId);
        if (!session.AllBranchesAllowed)
        {
            query = query.Where(b => session.AllowedBranchIds.Contains(b.Id));
        }

        var items = await query.OrderByDescending(b => b.IsPrimary).ThenBy(b => b.Name).ToListAsync(cancellationToken);
        return ServiceOutcome.Ok(items);
    }



    public async Task<ServiceOutcome> CreateBranchAsync(CreateBranchRequest request, string correlationId, CancellationToken cancellationToken)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.BranchesWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        string code = (request.Code ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(request.Name))
        {
            return ServiceOutcome.Fail( 400, "INVALID_BRANCH", "Invalid branch", "Branch code and name are required.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var usage = await db.TenantUsages.FirstOrDefaultAsync(u => u.TenantId == tenantId && u.MetricKey == "branches", cancellationToken);
        int currentCount = await db.Branches.CountAsync(b => b.TenantId == tenantId && b.IsActive, cancellationToken);

        if (usage is not null && currentCount >= usage.LimitValue)
        {
            return ServiceOutcome.Fail( 403, "PLAN_LIMIT_REACHED", "Branch limit reached",
                $"Your current plan allows up to {usage.LimitValue} active branch(es). Upgrade to add more.");
        }

        if (await db.Branches.AnyAsync(b => b.TenantId == tenantId && b.Code == code, cancellationToken))
        {
            return ServiceOutcome.Fail( 409, "BRANCH_CODE_EXISTS", "Duplicate code", "A branch with that code already exists.");
        }

        var branch = new Branch
        {
            TenantId = tenantId,
            Code = code,
            Name = request.Name.Trim(),
            AddressLine = request.AddressLine?.Trim(),
            City = request.City?.Trim(),
            State = request.State?.Trim(),
            TimezoneId = string.IsNullOrWhiteSpace(request.TimezoneId) ? "Asia/Kolkata" : request.TimezoneId.Trim(),
            CountryCode = "IN",
            IsPrimary = false,
            IsActive = true,
            CreatedBy = session.UserId.ToString("D"),
            CreatedAtUtc = clock.UtcNow
        };
        db.Branches.Add(branch);

        if (usage is not null)
        {
            usage.CurrentValue = currentCount + 1;
            usage.MeasuredAtUtc = clock.UtcNow;
        }

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(tenantId, branch.Id, session.UserId, "user",
            "branch.created", "branch", branch.Id.ToString("D"), "succeeded", branch.Code, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Created($"/api/v1/tenant/branches/{branch.Id}", branch);
    }



    public async Task<ServiceOutcome> UpdateBranchAsync(Guid branchId, UpdateBranchRequest request, string correlationId, CancellationToken cancellationToken)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.BranchesWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        if (!authz.HasBranchAccess(branchId))
        {
            return ServiceOutcome.Fail( 403, "BRANCH_ACCESS_DENIED", "Access denied", "You cannot manage this branch.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var branch = await db.Branches.FirstOrDefaultAsync(b => b.TenantId == tenantId && b.Id == branchId, cancellationToken);
        if (branch is null)
        {
            return ServiceOutcome.Fail( 404, "BRANCH_NOT_FOUND", "Not found", "Branch not found.");
        }

        branch.Name = request.Name.Trim();
        branch.AddressLine = request.AddressLine?.Trim();
        branch.City = request.City?.Trim();
        branch.State = request.State?.Trim();
        branch.TimezoneId = request.TimezoneId.Trim();
        if (!branch.IsPrimary)
        {
            branch.IsActive = request.IsActive;
        }

        branch.UpdatedAtUtc = clock.UtcNow;
        branch.UpdatedBy = session.UserId.ToString("D");

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(tenantId, branch.Id, session.UserId, "user",
            "branch.updated", "branch", branch.Id.ToString("D"), "succeeded", null, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(branch);
    }

    public async Task<ServiceOutcome> GetBranchAsync(Guid branchId, CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.BranchesRead, requireTenantScope: true);
        if (authErr is not null || session is null) { return authErr!; }
        if (!authz.HasBranchAccess(branchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var branch = await db.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.TenantId == tenantId && b.Id == branchId, cancellationToken);
        return branch is null
            ? ServiceOutcome.Fail(404, "BRANCH_NOT_FOUND", "Not found", "Branch not found.")
            : ServiceOutcome.Ok(branch);
    }

    public async Task<ServiceOutcome> SetBranchStatusAsync(Guid branchId, bool isActive, string correlationId, CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.BranchesWrite, requireTenantScope: true);
        if (authErr is not null || session is null) { return authErr!; }
        if (!authz.HasBranchAccess(branchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You cannot manage this branch.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var branch = await db.Branches.FirstOrDefaultAsync(b => b.TenantId == tenantId && b.Id == branchId, cancellationToken);
        if (branch is null) { return ServiceOutcome.Fail(404, "BRANCH_NOT_FOUND", "Not found", "Branch not found."); }
        if (branch.IsPrimary && !isActive)
        {
            return ServiceOutcome.Fail(400, "CANNOT_DEACTIVATE_PRIMARY", "Not allowed", "The primary campus branch cannot be deactivated.");
        }

        branch.IsActive = isActive;
        branch.UpdatedAtUtc = clock.UtcNow;
        branch.UpdatedBy = session.UserId.ToString("D");
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(tenantId, branch.Id, session.UserId, "user",
            isActive ? "branch.activated" : "branch.deactivated", "branch", branch.Id.ToString("D"), "succeeded", null, correlationId, null, cancellationToken: cancellationToken);
        return ServiceOutcome.Ok(branch);
    }



    public async Task<ServiceOutcome> ListInvitationsAsync(CancellationToken cancellationToken)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.InvitationsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var items = await db.TenantInvitations.AsNoTracking()
            .Where(i => i.TenantId == tenantId)
            .OrderByDescending(i => i.CreatedAtUtc)
            .Take(100)
            .Select(i => new
            {
                id = i.Id,
                email = i.Email,
                roleCode = i.RoleCode,
                branchId = i.BranchId,
                createdAtUtc = i.CreatedAtUtc,
                expiresAtUtc = i.ExpiresAtUtc,
                acceptedAtUtc = i.AcceptedAtUtc,
                revokedAtUtc = i.RevokedAtUtc
            })
            .ToListAsync(cancellationToken);

        return ServiceOutcome.Ok(items);
    }



    public async Task<ServiceOutcome> CreateInvitationAsync(CreateInvitationRequest request, string correlationId, CancellationToken cancellationToken)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.InvitationsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        string rawToken = tokenGenerator.GenerateOpaqueToken(32);
        DateTimeOffset now = clock.UtcNow;

        var invite = new TenantInvitation
        {
            TenantId = tenantId,
            BranchId = request.BranchId,
            Email = request.Email.Trim().ToLowerInvariant(),
            RoleCode = request.RoleCode.Trim(),
            TokenHash = tokenGenerator.HashTokenSha256(rawToken),
            InvitedByUserId = session.UserId,
            CreatedAtUtc = now,
            ExpiresAtUtc = now.AddDays(7)
        };

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        db.TenantInvitations.Add(invite);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        string deliveryStatus;
        IReadOnlyList<string> missingKeys = [];
        if (smtpOptions.IsConfigured)
        {
            await emailSender.SendAsync(new EmailMessage(
                invite.Email,
                "You've been invited to EduCare",
                $"<p>Use this invitation token within 7 days:</p><p><code>{rawToken}</code></p>",
                $"Invitation token: {rawToken}",
                tenantId,
                correlationId), cancellationToken);
            deliveryStatus = "sent";
        }
        else
        {
            deliveryStatus = "smtp_not_configured";
            missingKeys = smtpOptions.GetMissingKeys();
        }

        await audit.RecordAsync(tenantId, invite.BranchId, session.UserId, "user",
            "tenant.invitation_created", "invitation", invite.Id.ToString("D"), "succeeded",
            invite.RoleCode, correlationId, null,
            JsonSerializer.Serialize(new { email = DataMasking.MaskEmail(invite.Email), deliveryStatus }), cancellationToken: cancellationToken);

        return ServiceOutcome.Created($"/api/v1/tenant/invitations", new
        {
            id = invite.Id,
            email = invite.Email,
            roleCode = invite.RoleCode,
            expiresAtUtc = invite.ExpiresAtUtc,
            deliveryStatus,
            missingSmtpKeys = missingKeys
        });
    }



    public async Task<ServiceOutcome> RevokeInvitationAsync(Guid invitationId, string correlationId, CancellationToken cancellationToken)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.InvitationsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var invite = await db.TenantInvitations.FirstOrDefaultAsync(i => i.TenantId == tenantId && i.Id == invitationId, cancellationToken);
        if (invite is null)
        {
            return ServiceOutcome.Fail( 404, "INVITE_NOT_FOUND", "Not found", "Invitation not found.");
        }

        invite.RevokedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(tenantId, invite.BranchId, session.UserId, "user",
            "tenant.invitation_revoked", "invitation", invite.Id.ToString("D"), "succeeded", null, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new { revoked = true });
    }



    public async Task<ServiceOutcome> GetSubscriptionAsync(CancellationToken cancellationToken)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.SubscriptionRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var sub = await db.TenantSubscriptions.AsNoTracking()
            .Include(s => s.Plan)
            .OrderByDescending(s => s.StartedAtUtc)
            .FirstOrDefaultAsync(s => s.TenantId == tenantId, cancellationToken);

        var entitlements = await db.FeatureEntitlements.AsNoTracking()
            .Where(e => e.TenantId == tenantId)
            .OrderBy(e => e.FeatureKey)
            .ToListAsync(cancellationToken);

        var usage = await db.TenantUsages.AsNoTracking()
            .Where(u => u.TenantId == tenantId)
            .OrderBy(u => u.MetricKey)
            .ToListAsync(cancellationToken);

        var invoices = await db.SubscriptionInvoices.AsNoTracking()
            .Where(i => i.TenantId == tenantId)
            .OrderByDescending(i => i.IssuedAtUtc)
            .Take(25)
            .ToListAsync(cancellationToken);

        return ServiceOutcome.Ok(new
        {
            subscription = sub is null ? null : new
            {
                sub.Id,
                status = sub.Status.ToString(),
                planCode = sub.Plan?.Code,
                planName = sub.Plan?.Name,
                billingInterval = (sub.CurrentPeriodEndUtc - sub.CurrentPeriodStartUtc).TotalDays >= 300
                    ? "yearly"
                    : (sub.Plan?.BillingInterval ?? "monthly"),
                priceAmount = sub.Plan?.PriceAmount,
                monthlyPrice = sub.Plan is null ? 0m : (sub.Plan.MonthlyPrice > 0m ? sub.Plan.MonthlyPrice : sub.Plan.PriceAmount),
                annualPrice = sub.Plan is null ? 0m : (sub.Plan.AnnualPrice > 0m ? sub.Plan.AnnualPrice : sub.Plan.PriceAmount * 10m),
                currency = sub.Plan?.Currency,
                sub.StartedAtUtc,
                sub.TrialEndsAtUtc,
                isTrialExpired = sub.Status == SubscriptionStatus.Trialing && sub.TrialEndsAtUtc.HasValue && sub.TrialEndsAtUtc.Value <= clock.UtcNow,
                trialDaysRemaining = sub.Status == SubscriptionStatus.Trialing && sub.TrialEndsAtUtc.HasValue
                    ? Math.Max(0, (int)Math.Ceiling((sub.TrialEndsAtUtc.Value - clock.UtcNow).TotalDays))
                    : (int?)null,
                sub.CurrentPeriodStartUtc,
                sub.CurrentPeriodEndUtc,
                sub.GracePeriodEndsAtUtc,
                sub.AutoRenew
            },
            canManageSubscription = authz.HasPermission(PermissionCodes.SubscriptionManage),
            entitlements,
            usage,
            invoices
        });
    }



    public async Task<ServiceOutcome> ListExportsAsync(CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.OffboardingManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var jobs = await db.DataExportJobs.AsNoTracking()
            .Where(j => j.TenantId == tenantId)
            .OrderByDescending(j => j.RequestedAtUtc)
            .Take(50)
            .ToListAsync(cancellationToken);

        return ServiceOutcome.Ok(jobs);
    }

    public async Task<ServiceOutcome> GetOffboardingStatusAsync(CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.OffboardingManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var requests = await db.TenantOffboardingRequests.AsNoTracking()
            .Where(o => o.TenantId == tenantId)
            .OrderByDescending(o => o.RequestedAtUtc)
            .Take(10)
            .ToListAsync(cancellationToken);

        return ServiceOutcome.Ok(requests);
    }

    public async Task<ServiceOutcome> CancelSubscriptionAsync(CancelSubscriptionRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.SubscriptionManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var sub = await db.TenantSubscriptions
            .Include(s => s.Plan)
            .Where(s => s.TenantId == tenantId)
            .OrderByDescending(s => s.StartedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
        if (sub is null)
        {
            return ServiceOutcome.Fail(404, "SUBSCRIPTION_NOT_FOUND", "Subscription missing", "No active subscription found for this institution.");
        }

        if (sub.Status == SubscriptionStatus.Cancelled)
        {
            return ServiceOutcome.Fail(409, "ALREADY_CANCELLED", "Already cancelled", "Subscription is already cancelled.");
        }

        sub.AutoRenew = false;
        sub.CancelledAtUtc = now;
        sub.CancelReason = string.IsNullOrWhiteSpace(request.Reason) ? "Cancelled by Tenant Owner" : request.Reason.Trim();
        sub.Status = SubscriptionStatus.Cancelled;
        sub.UpdatedAtUtc = now;

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        await entitlementResolver.InvalidateTenantAsync(tenantId, cancellationToken);

        await audit.RecordAsync(tenantId, null, session.UserId, "user",
            "tenant.subscription_cancelled", "tenant_subscription", sub.Id.ToString("D"),
            "succeeded", sub.CancelReason, correlationId, null,
            JsonSerializer.Serialize(new { planCode = sub.Plan?.Code, sub.CurrentPeriodEndUtc }),
            cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new
        {
            subscriptionId = sub.Id,
            status = sub.Status.ToString(),
            cancelledAtUtc = sub.CancelledAtUtc,
            accessUntilUtc = sub.CurrentPeriodEndUtc,
            reason = sub.CancelReason
        });
    }

    public async Task<ServiceOutcome> RequestExportAsync(string correlationId, CancellationToken cancellationToken)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.OffboardingManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        if (!authz.HasRecentStepUp(TimeSpan.FromMinutes(10)))
        {
            return ServiceOutcome.Fail(403, "STEP_UP_REQUIRED", "Step-up required",
                "Verify your identity via /api/v1/auth/step-up before requesting a governed tenant export.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        var job = new DataExportJob
        {
            TenantId = tenantId,
            RequestedByUserId = session.UserId,
            ExportType = "tenant_full_export",
            Status = "Queued",
            RequestedAtUtc = clock.UtcNow
        };

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        db.DataExportJobs.Add(job);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(tenantId, null, session.UserId, "user",
            "tenant.data_export_requested", "data_export_job", job.Id.ToString("D"),
            "succeeded", null, correlationId, null,
            outboxEventType: "platform.tenant.export_requested",
            outboxPayloadJson: JsonSerializer.Serialize(new { tenantId, jobId = job.Id }),
            cancellationToken: cancellationToken);

        return new ServiceOutcome(202, Body: job, Location: $"/api/v1/tenant/exports/{job.Id}");
    }



    public async Task<ServiceOutcome> RequestOffboardingAsync(RequestOffboardingRequest request, string correlationId, CancellationToken cancellationToken)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.OffboardingManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        if (!authz.HasRecentStepUp(TimeSpan.FromMinutes(10)))
        {
            return ServiceOutcome.Fail( 403, "STEP_UP_REQUIRED", "Step-up required",
                "Verify your identity via /api/v1/auth/step-up before requesting tenant offboarding.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        if (request.ConfirmInstitutionName is not null)
        {
            var tenant = await db.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken);
            if (tenant is null || !string.Equals(tenant.Name.Trim(), request.ConfirmInstitutionName.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return ServiceOutcome.Fail(400, "CONFIRMATION_MISMATCH", "Confirmation mismatch", "Type the exact institution name to confirm offboarding.");
            }
        }

        var offboarding = new TenantOffboardingRequest
        {
            TenantId = tenantId,
            RequestedByUserId = session.UserId,
            Reason = request.Reason.Trim(),
            Status = "Requested",
            RequestedAtUtc = clock.UtcNow,
            ScheduledDeletionAfterUtc = clock.UtcNow.AddDays(30)
        };

        db.TenantOffboardingRequests.Add(offboarding);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(tenantId, null, session.UserId, "user",
            "tenant.offboarding_requested", "offboarding", offboarding.Id.ToString("D"),
            "succeeded", request.Reason, correlationId, null, cancellationToken: cancellationToken);

        return new ServiceOutcome(202, Body: offboarding);
    }

    public async Task<ServiceOutcome> GetEntitlementsAsync(CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.TenantEntitlementsRead, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        var resolved = await entitlementResolver.ResolveAsync(tenantId, cancellationToken);

        var remaining = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var (metric, limit) in resolved.UsageLimits)
        {
            long used = resolved.UsageCurrent.GetValueOrDefault(metric, 0L);
            remaining[metric] = Math.Max(0L, limit - used);
        }

        return ServiceOutcome.Ok(new
        {
            tenantId = resolved.TenantId,
            planCode = resolved.PlanCode,
            tenantStatus = resolved.TenantStatus,
            resolvedAtUtc = resolved.ResolvedAtUtc,
            enabledFeatures = resolved.Features.Values.Where(f => f.IsEnabled).Select(f => f.Key).OrderBy(k => k).ToList(),
            features = resolved.Features.Values.OrderBy(f => f.Key).ToList(),
            usage = resolved.UsageCurrent,
            limits = resolved.UsageLimits,
            remaining
        });
    }

    public async Task<ServiceOutcome> ChangeSubscriptionAsync(
        ChangeSubscriptionPlanRequest request,
        string correlationId,
        CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.SubscriptionManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }

        string targetCode = (request.PlanCode ?? string.Empty).Trim().ToUpperInvariant();
        string billingInterval = string.Equals(request.BillingInterval?.Trim(), "yearly", StringComparison.OrdinalIgnoreCase) ? "yearly" : "monthly";
        if (targetCode.Length < 2)
        {
            return ServiceOutcome.Fail(400, "INVALID_PLAN_CODE", "Invalid plan code", "Select a valid subscription plan.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        var targetPlan = await db.SubscriptionPlans.AsNoTracking()
            .Include(p => p.Features)
            .FirstOrDefaultAsync(p => p.Code == targetCode && p.IsActive && p.IsPublic, cancellationToken);
        if (targetPlan is null)
        {
            return ServiceOutcome.Fail(404, "PLAN_NOT_FOUND", "Plan unavailable", $"Public active plan '{targetCode}' was not found.");
        }

        var sub = await db.TenantSubscriptions
            .Include(s => s.Plan)
            .Where(s => s.TenantId == tenantId)
            .OrderByDescending(s => s.StartedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
        if (sub is null)
        {
            return ServiceOutcome.Fail(404, "SUBSCRIPTION_NOT_FOUND", "Subscription missing", "No active subscription found for this institution.");
        }

        string previousPlanCode = sub.Plan?.Code ?? "NONE";
        string currentInterval = (sub.CurrentPeriodEndUtc - sub.CurrentPeriodStartUtc).TotalDays >= 300
            ? "yearly"
            : (sub.Plan?.BillingInterval ?? "monthly");
        bool isTrialing = sub.Status == SubscriptionStatus.Trialing;
        if (!isTrialing && sub.PlanId == targetPlan.Id && string.Equals(currentInterval, billingInterval, StringComparison.OrdinalIgnoreCase))
        {
            return ServiceOutcome.Fail(409, "SAME_PLAN", "Already on this plan", $"Your institution is already subscribed to '{targetPlan.Code}'.");
        }

        // Block downgrading below current actual resource usage.
        var usages = await db.TenantUsages.Where(u => u.TenantId == tenantId).ToListAsync(cancellationToken);
        var limitByMetric = new Dictionary<string, long>(StringComparer.Ordinal)
        {
            ["branches"] = targetPlan.MaxBranches,
            ["students"] = targetPlan.MaxStudents,
            ["employees"] = targetPlan.MaxEmployees,
            ["storage_mb"] = targetPlan.MaxStorageMb
        };

        foreach (var u in usages)
        {
            if (limitByMetric.TryGetValue(u.MetricKey, out long newLimit) && u.CurrentValue > newLimit)
            {
                return ServiceOutcome.Fail(
                    409,
                    "DOWNGRADE_EXCEEDS_LIMIT",
                    "Current usage exceeds target plan limit",
                    $"Cannot switch to '{targetPlan.Code}': current '{u.MetricKey}' usage ({u.CurrentValue}) exceeds the new limit ({newLimit}).");
            }
        }

        foreach (var u in usages)
        {
            if (limitByMetric.TryGetValue(u.MetricKey, out long newLimit))
            {
                u.LimitValue = newLimit;
                u.MeasuredAtUtc = now;
            }
        }

        sub.PlanId = targetPlan.Id;
        sub.Status = SubscriptionStatus.Active;
        sub.TrialEndsAtUtc = isTrialing ? sub.TrialEndsAtUtc : null;
        sub.CurrentPeriodStartUtc = now;
        sub.CurrentPeriodEndUtc = billingInterval == "yearly" ? now.AddYears(1) : now.AddMonths(1);
        sub.GracePeriodEndsAtUtc = null;
        sub.CancelledAtUtc = null;
        sub.CancelReason = null;
        sub.UpdatedAtUtc = now;

        // Sync legacy feature_entitlements rows so all views stay consistent.
        var existingEnts = await db.FeatureEntitlements.Where(e => e.TenantId == tenantId).ToListAsync(cancellationToken);
        var planFeatMap = targetPlan.Features.ToDictionary(f => f.FeatureKey, f => f.IsEnabled, StringComparer.Ordinal);
        foreach (var ent in existingEnts)
        {
            ent.IsEnabled = planFeatMap.GetValueOrDefault(ent.FeatureKey, false);
            ent.Source = "Plan";
        }
        var existingKeys = existingEnts.Select(e => e.FeatureKey).ToHashSet(StringComparer.Ordinal);
        foreach (var pf in targetPlan.Features.Where(f => f.IsEnabled && !existingKeys.Contains(f.FeatureKey)))
        {
            db.FeatureEntitlements.Add(new FeatureEntitlement
            {
                TenantId = tenantId,
                FeatureKey = pf.FeatureKey,
                IsEnabled = true,
                Source = "Plan"
            });
        }

        SubscriptionInvoice? issuedInvoice = null;
        decimal basePrice = billingInterval == "yearly"
            ? (targetPlan.AnnualPrice > 0m ? targetPlan.AnnualPrice : targetPlan.PriceAmount * 10m)
            : (targetPlan.MonthlyPrice > 0m ? targetPlan.MonthlyPrice : targetPlan.PriceAmount);

        if (basePrice > 0m)
        {
            var conn = db.Database.GetDbConnection();
            if (conn.State != global::System.Data.ConnectionState.Open) { await conn.OpenAsync(cancellationToken); }
            await using var seqCmd = conn.CreateCommand();
            seqCmd.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
            seqCmd.CommandText = "SELECT nextval('public.saas_invoice_seq');";
            long seq = Convert.ToInt64(await seqCmd.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);

            decimal subtotal = decimal.Round(basePrice, 2, MidpointRounding.AwayFromZero);
            decimal tax = decimal.Round(subtotal * 0.18m, 2, MidpointRounding.AwayFromZero);
            issuedInvoice = new SubscriptionInvoice
            {
                TenantId = tenantId,
                SubscriptionId = sub.Id,
                InvoiceNumber = $"SAAS-{now.Year}-{seq.ToString("D6", CultureInfo.InvariantCulture)}",
                Currency = targetPlan.Currency,
                SubtotalAmount = subtotal,
                TaxAmount = tax,
                TotalAmount = subtotal + tax,
                Status = "Issued",
                PeriodStartUtc = sub.CurrentPeriodStartUtc,
                PeriodEndUtc = sub.CurrentPeriodEndUtc,
                IssuedAtUtc = now,
                DueAtUtc = now.AddDays(14)
            };
            db.SubscriptionInvoices.Add(issuedInvoice);
        }

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await entitlementResolver.InvalidateTenantAsync(tenantId, cancellationToken);

        await audit.RecordAsync(
            tenantId, null, session.UserId, "user",
            "tenant.subscription_changed", "tenant_subscription", sub.Id.ToString("D"),
            "succeeded", $"{previousPlanCode}->{targetPlan.Code}:{billingInterval}", correlationId, null,
            JsonSerializer.Serialize(new { from = previousPlanCode, to = targetPlan.Code, billingInterval, invoiceNumber = issuedInvoice?.InvoiceNumber }),
            cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new
        {
            subscriptionId = sub.Id,
            previousPlanCode,
            planCode = targetPlan.Code,
            planName = targetPlan.Name,
            billingInterval,
            status = sub.Status.ToString(),
            currentPeriodStartUtc = sub.CurrentPeriodStartUtc,
            currentPeriodEndUtc = sub.CurrentPeriodEndUtc,
            invoice = issuedInvoice is null ? null : new
            {
                issuedInvoice.Id,
                issuedInvoice.InvoiceNumber,
                issuedInvoice.TotalAmount,
                issuedInvoice.Currency,
                issuedInvoice.DueAtUtc
            }
        });
    }



}

