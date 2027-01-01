using EduCare.BuildingBlocks.Application.Security;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Domain.Exceptions;
using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.Modules.Platform.Contracts;
using EduCare.Modules.Platform.Domain;
using EduCare.Modules.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Platform.Services;

public sealed class PlatformProvisioningService(
    PlatformDbContext db,
    ScopedTenantContext tenantContext,
    IClock clock,
    ITokenGenerator tokenGenerator) : ITenantProvisioningService, IEntitlementChecker
{
    public async Task<RegisteredTenantResult> ProvisionTenantAsync(
        string institutionName,
        string slug,
        InstitutionType institutionType,
        string contactEmail,
        string primaryBranchName,
        string timezoneId,
        string currency,
        string planCode,
        Guid ownerUserId,
        int? trialDaysOverride = null,
        bool activateImmediately = false,
        CancellationToken cancellationToken = default)
    {
        string normalizedSlug = slug.Trim().ToLowerInvariant();
        string normalizedPlanCode = string.IsNullOrWhiteSpace(planCode) ? "STARTER" : planCode.Trim().ToUpperInvariant();
        DateTimeOffset now = clock.UtcNow;

        // Provisioning runs in explicit platform scope during anonymous tenant registration.
        var previousTenant = tenantContext.TenantId;
        var previousBranch = tenantContext.BranchId;
        var previousPlatform = tenantContext.IsPlatformScope;
        var previousResolved = tenantContext.IsResolved;

        tenantContext.SetPlatformScope();
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

            if (await db.Tenants.AnyAsync(t => t.Slug == normalizedSlug, cancellationToken))
            {
                throw new DomainException("TENANT_SLUG_TAKEN", "That institution identifier (slug) is already registered.");
            }

            var plan = await db.SubscriptionPlans
                .Include(p => p.Features)
                .FirstOrDefaultAsync(p => p.Code == normalizedPlanCode && p.IsActive, cancellationToken)
                ?? throw new DomainException("PLAN_NOT_FOUND", $"Subscription plan '{normalizedPlanCode}' is not available.");

            var tenant = new Tenant
            {
                Slug = normalizedSlug,
                Name = institutionName.Trim(),
                InstitutionType = institutionType,
                ContactEmail = contactEmail.Trim().ToLowerInvariant(),
                Status = activateImmediately ? TenantStatus.Active : TenantStatus.PendingVerification,
                DefaultTimezone = string.IsNullOrWhiteSpace(timezoneId) ? "Asia/Kolkata" : timezoneId.Trim(),
                DefaultCurrency = string.IsNullOrWhiteSpace(currency) ? "INR" : currency.Trim().ToUpperInvariant(),
                Locale = "en-IN",
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            db.Tenants.Add(tenant);
            await db.SaveChangesAsync(cancellationToken);

            // Switch transaction-local RLS context to the newly created tenant for child records
            tenantContext.SetVerifiedTenant(tenant.Id);
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT set_config('app.tenant_id', {tenant.Id.ToString("D")}, true), set_config('app.platform_scope', 'false', true);",
                cancellationToken);

            db.TenantSettings.Add(new TenantSettings
            {
                TenantId = tenant.Id,
                BrandingDisplayName = tenant.Name,
                SupportEmail = tenant.ContactEmail,
                WorkingDaysMask = 63,
                AcademicYearStartMonth = 4,
                DateFormat = "dd MMM yyyy",
                UpdatedAtUtc = now
            });

            var primaryBranch = new Branch
            {
                TenantId = tenant.Id,
                Code = "MAIN",
                Name = string.IsNullOrWhiteSpace(primaryBranchName) ? "Main Campus" : primaryBranchName.Trim(),
                TimezoneId = tenant.DefaultTimezone,
                CountryCode = "IN",
                IsPrimary = true,
                IsActive = true,
                CreatedBy = ownerUserId.ToString("D"),
                CreatedAtUtc = now
            };
            db.Branches.Add(primaryBranch);

            int effectiveTrialDays = trialDaysOverride.HasValue
                ? Math.Clamp(trialDaysOverride.Value, 1, 90)
                : plan.TrialDays;

            var subscription = new TenantSubscription
            {
                TenantId = tenant.Id,
                PlanId = plan.Id,
                Status = SubscriptionStatus.Trialing,
                StartedAtUtc = now,
                TrialEndsAtUtc = now.AddDays(effectiveTrialDays),
                CurrentPeriodStartUtc = now,
                CurrentPeriodEndUtc = now.AddDays(effectiveTrialDays),
                AutoRenew = true,
                UpdatedAtUtc = now
            };
            db.TenantSubscriptions.Add(subscription);

            foreach (var feature in plan.Features.Where(f => f.IsEnabled))
            {
                db.FeatureEntitlements.Add(new FeatureEntitlement
                {
                    TenantId = tenant.Id,
                    FeatureKey = feature.FeatureKey,
                    IsEnabled = true,
                    Source = "Plan"
                });
            }

            db.TenantUsages.AddRange(
                new TenantUsage { TenantId = tenant.Id, MetricKey = "branches", CurrentValue = 1, LimitValue = plan.MaxBranches, MeasuredAtUtc = now },
                new TenantUsage { TenantId = tenant.Id, MetricKey = "students", CurrentValue = 0, LimitValue = plan.MaxStudents, MeasuredAtUtc = now },
                new TenantUsage { TenantId = tenant.Id, MetricKey = "employees", CurrentValue = 0, LimitValue = plan.MaxEmployees, MeasuredAtUtc = now },
                new TenantUsage { TenantId = tenant.Id, MetricKey = "storage_mb", CurrentValue = 0, LimitValue = plan.MaxStorageMb, MeasuredAtUtc = now });

            var onboardingSteps = new[]
            {
                ("verify_email", "Verify institution contact email", 1),
                ("institution_profile", "Complete institution profile & timezone", 2),
                ("configure_branches", "Review or add campus branches", 3),
                ("setup_mfa", "Enable MFA for privileged administrators", 4),
                ("invite_staff", "Invite core staff and assign roles", 5)
            };

            foreach (var (stepKey, title, order) in onboardingSteps)
            {
                db.TenantOnboardingSteps.Add(new TenantOnboardingStep
                {
                    TenantId = tenant.Id,
                    StepKey = stepKey,
                    Title = title,
                    SortOrder = order,
                    IsCompleted = false
                });
            }

            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);

            return new RegisteredTenantResult(
                tenant.Id,
                tenant.Slug,
                tenant.Name,
                primaryBranch.Id,
                primaryBranch.Name,
                tenant.DefaultTimezone,
                plan.Code,
                subscription.TrialEndsAtUtc);
        }
        finally
        {
            RestoreContext(previousResolved, previousPlatform, previousTenant, previousBranch);
        }
    }

    public async Task<TenantSummaryDto?> GetTenantSummaryAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        var map = await GetTenantSummariesAsync([tenantId], cancellationToken);
        return map.GetValueOrDefault(tenantId);
    }

    public async Task<IReadOnlyDictionary<Guid, TenantSummaryDto>> GetTenantSummariesAsync(
        IReadOnlyCollection<Guid> tenantIds,
        CancellationToken cancellationToken = default)
    {
        if (tenantIds.Count == 0)
        {
            return new Dictionary<Guid, TenantSummaryDto>();
        }

        var prev = (tenantContext.IsResolved, tenantContext.IsPlatformScope, tenantContext.TenantId, tenantContext.BranchId);
        tenantContext.SetPlatformScope();
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
            var tenants = await db.Tenants
                .AsNoTracking()
                .Where(t => tenantIds.Contains(t.Id))
                .ToListAsync(cancellationToken);

            var result = new Dictionary<Guid, TenantSummaryDto>(tenants.Count);
            foreach (var tenant in tenants)
            {
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT set_config('app.tenant_id', {tenant.Id.ToString("D")}, true);",
                    cancellationToken);

                var branches = await db.Branches
                    .AsNoTracking()
                    .Where(b => b.TenantId == tenant.Id && b.IsActive)
                    .OrderByDescending(b => b.IsPrimary)
                    .ThenBy(b => b.Name)
                    .Select(b => new BranchSummaryDto(b.Id, b.TenantId, b.Code, b.Name, b.IsPrimary, b.IsActive, b.TimezoneId))
                    .ToListAsync(cancellationToken);

                result[tenant.Id] = new TenantSummaryDto(
                    tenant.Id,
                    tenant.Slug,
                    tenant.Name,
                    tenant.InstitutionType,
                    tenant.Status,
                    tenant.DefaultTimezone,
                    tenant.DefaultCurrency,
                    branches);
            }

            return result;
        }
        finally
        {
            RestoreContext(prev.IsResolved, prev.IsPlatformScope, prev.TenantId, prev.BranchId);
        }
    }

    public async Task<bool> BranchBelongsToTenantAsync(Guid tenantId, Guid branchId, CancellationToken cancellationToken = default)
    {
        var prev = (tenantContext.IsResolved, tenantContext.IsPlatformScope, tenantContext.TenantId, tenantContext.BranchId);
        tenantContext.SetVerifiedTenant(tenantId);
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
            return await db.Branches.AnyAsync(b => b.TenantId == tenantId && b.Id == branchId && b.IsActive, cancellationToken);
        }
        finally
        {
            RestoreContext(prev.IsResolved, prev.IsPlatformScope, prev.TenantId, prev.BranchId);
        }
    }

    public async Task<InvitationAcceptanceInfo?> ValidateInvitationTokenAsync(string rawToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return null;
        }

        string tokenHash = tokenGenerator.HashTokenSha256(rawToken);
        DateTimeOffset now = clock.UtcNow;

        var prev = (tenantContext.IsResolved, tenantContext.IsPlatformScope, tenantContext.TenantId, tenantContext.BranchId);
        tenantContext.SetPlatformScope();
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
            // Lookup across tenants by unique cryptographic token hash via scoped SECURITY DEFINER lookup or active tenant scan.
            var tenantIds = await db.Tenants.AsNoTracking().Select(t => t.Id).ToListAsync(cancellationToken);
            foreach (var tenantId in tenantIds)
            {
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT set_config('app.tenant_id', {tenantId.ToString("D")}, true);",
                    cancellationToken);

                var invite = await db.TenantInvitations
                    .AsNoTracking()
                    .FirstOrDefaultAsync(i =>
                        i.TokenHash == tokenHash
                        && i.AcceptedAtUtc == null
                        && i.RevokedAtUtc == null
                        && i.ExpiresAtUtc > now,
                        cancellationToken);

                if (invite is not null)
                {
                    return new InvitationAcceptanceInfo(invite.Id, invite.TenantId, invite.BranchId, invite.Email, invite.RoleCode);
                }
            }

            return null;
        }
        finally
        {
            RestoreContext(prev.IsResolved, prev.IsPlatformScope, prev.TenantId, prev.BranchId);
        }
    }

    public async Task MarkInvitationAcceptedAsync(Guid invitationId, Guid tenantId, CancellationToken cancellationToken = default)
    {
        var prev = (tenantContext.IsResolved, tenantContext.IsPlatformScope, tenantContext.TenantId, tenantContext.BranchId);
        tenantContext.SetVerifiedTenant(tenantId);
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
            var invite = await db.TenantInvitations.FirstOrDefaultAsync(i => i.Id == invitationId && i.TenantId == tenantId, cancellationToken);
            if (invite is not null && invite.AcceptedAtUtc is null)
            {
                invite.AcceptedAtUtc = clock.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
            }

            await tx.CommitAsync(cancellationToken);
        }
        finally
        {
            RestoreContext(prev.IsResolved, prev.IsPlatformScope, prev.TenantId, prev.BranchId);
        }
    }

    public async Task MarkTenantEmailVerifiedAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        var prev = (tenantContext.IsResolved, tenantContext.IsPlatformScope, tenantContext.TenantId, tenantContext.BranchId);
        tenantContext.SetVerifiedTenant(tenantId);
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
            var tenant = await db.Tenants.FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken);
            if (tenant is not null && tenant.EmailVerifiedAtUtc is null)
            {
                tenant.EmailVerifiedAtUtc = clock.UtcNow;
                if (tenant.Status == TenantStatus.PendingVerification)
                {
                    tenant.Status = TenantStatus.Active;
                }

                tenant.UpdatedAtUtc = clock.UtcNow;

                var step = await db.TenantOnboardingSteps
                    .FirstOrDefaultAsync(s => s.TenantId == tenantId && s.StepKey == "verify_email", cancellationToken);
                if (step is not null && !step.IsCompleted)
                {
                    step.IsCompleted = true;
                    step.CompletedAtUtc = clock.UtcNow;
                }

                await db.SaveChangesAsync(cancellationToken);
            }

            await tx.CommitAsync(cancellationToken);
        }
        finally
        {
            RestoreContext(prev.IsResolved, prev.IsPlatformScope, prev.TenantId, prev.BranchId);
        }
    }

    public async Task<bool> IsFeatureEnabledAsync(Guid tenantId, string featureKey, CancellationToken cancellationToken = default)
    {
        var prev = (tenantContext.IsResolved, tenantContext.IsPlatformScope, tenantContext.TenantId, tenantContext.BranchId);
        tenantContext.SetVerifiedTenant(tenantId);
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
            DateTimeOffset now = clock.UtcNow;
            return await db.FeatureEntitlements
                .AsNoTracking()
                .AnyAsync(e => e.TenantId == tenantId
                    && e.FeatureKey == featureKey
                    && e.IsEnabled
                    && (e.ExpiresAtUtc == null || e.ExpiresAtUtc > now), cancellationToken);
        }
        finally
        {
            RestoreContext(prev.IsResolved, prev.IsPlatformScope, prev.TenantId, prev.BranchId);
        }
    }

    public async Task<bool> IsTenantWriteAllowedAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        var prev = (tenantContext.IsResolved, tenantContext.IsPlatformScope, tenantContext.TenantId, tenantContext.BranchId);
        tenantContext.SetVerifiedTenant(tenantId);
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
            var tenant = await db.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken);
            return tenant is not null
                && tenant.Status is TenantStatus.PendingVerification or TenantStatus.Active or TenantStatus.GracePeriod;
        }
        finally
        {
            RestoreContext(prev.IsResolved, prev.IsPlatformScope, prev.TenantId, prev.BranchId);
        }
    }

    public async Task<TenantSummaryDto?> ResolveTenantBySlugAsync(string slug, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(slug))
        {
            return null;
        }

        string normalized = slug.Trim().ToLowerInvariant();
        var prev = (tenantContext.IsResolved, tenantContext.IsPlatformScope, tenantContext.TenantId, tenantContext.BranchId);
        tenantContext.SetPlatformScope();
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
            var tenant = await db.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Slug == normalized, cancellationToken);
            if (tenant is null)
            {
                return null;
            }

            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT set_config('app.tenant_id', {tenant.Id.ToString("D")}, true);",
                cancellationToken);

            var branches = await db.Branches.AsNoTracking()
                .Where(b => b.TenantId == tenant.Id && b.IsActive)
                .OrderByDescending(b => b.IsPrimary)
                .Select(b => new BranchSummaryDto(b.Id, b.TenantId, b.Code, b.Name, b.IsPrimary, b.IsActive, b.TimezoneId))
                .ToListAsync(cancellationToken);

            return new TenantSummaryDto(tenant.Id, tenant.Slug, tenant.Name, tenant.InstitutionType,
                tenant.Status, tenant.DefaultTimezone, tenant.DefaultCurrency, branches);
        }
        finally
        {
            RestoreContext(prev.IsResolved, prev.IsPlatformScope, prev.TenantId, prev.BranchId);
        }
    }

    public async Task<string> AllocateAdmissionNumberAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        var prev = (tenantContext.IsResolved, tenantContext.IsPlatformScope, tenantContext.TenantId, tenantContext.BranchId);
        tenantContext.SetVerifiedTenant(tenantId);
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
            var seq = await db.AdmissionNumberSequences.FirstOrDefaultAsync(s => s.TenantId == tenantId, cancellationToken);
            if (seq is null)
            {
                seq = new AdmissionNumberSequence
                {
                    TenantId = tenantId,
                    Prefix = "ADM",
                    NextNumber = 1,
                    PaddingDigits = 5,
                    UpdatedAtUtc = clock.UtcNow
                };
                db.AdmissionNumberSequences.Add(seq);
            }

            int assigned = seq.NextNumber;
            seq.NextNumber++;
            seq.UpdatedAtUtc = clock.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);

            string year = clock.UtcNow.Year.ToString(global::System.Globalization.CultureInfo.InvariantCulture);
            return $"{seq.Prefix}-{year}-{assigned.ToString($"D{Math.Clamp(seq.PaddingDigits, 4, 8)}", global::System.Globalization.CultureInfo.InvariantCulture)}";
        }
        finally
        {
            RestoreContext(prev.IsResolved, prev.IsPlatformScope, prev.TenantId, prev.BranchId);
        }
    }

    private void RestoreContext(bool wasResolved, bool wasPlatform, Guid? tenantId, Guid? branchId)
    {
        if (!wasResolved)
        {
            tenantContext.Clear();
        }
        else if (wasPlatform)
        {
            tenantContext.SetPlatformScope();
        }
        else if (tenantId.HasValue)
        {
            tenantContext.SetVerifiedTenant(tenantId.Value, branchId);
        }
        else
        {
            tenantContext.Clear();
        }
    }
}
