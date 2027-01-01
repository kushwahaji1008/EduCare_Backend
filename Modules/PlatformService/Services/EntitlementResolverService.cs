using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Application.Caching;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.Modules.Platform.Contracts;
using EduCare.Modules.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Platform.Services;

/// <summary>
/// Resolves effective tenant feature entitlements by merging the tenant's base subscription
/// plan_features with active, non-expired tenant_feature_overrides, cached in Redis under
/// 'tenant:{tenantId}:entitlements' and invalidated immediately on plan/subscription/override changes.
/// </summary>
public sealed class EntitlementResolverService(
    PlatformDbContext db,
    ScopedTenantContext tenantContext,
    IClock clock,
    IServiceProvider serviceProvider) : IEntitlementResolver
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(15);

    private static string CacheKey(Guid tenantId) => $"tenant:{tenantId:D}:entitlements";

    public async Task<ResolvedTenantEntitlements> ResolveAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        var cache = serviceProvider.GetService<IDistributedCacheService>();
        string key = CacheKey(tenantId);

        if (cache is not null)
        {
            var cached = await cache.GetAsync<ResolvedTenantEntitlements>(key, cancellationToken);
            if (cached is not null)
            {
                return cached;
            }
        }

        DateTimeOffset now = clock.UtcNow;
        var prev = (tenantContext.IsResolved, tenantContext.IsPlatformScope, tenantContext.TenantId, tenantContext.BranchId);
        tenantContext.SetPlatformScope();
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

            var tenant = await db.Tenants.AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken);

            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT set_config('app.tenant_id', {tenantId.ToString("D")}, true), set_config('app.platform_scope', 'false', true);",
                cancellationToken);

            var sub = await db.TenantSubscriptions.AsNoTracking()
                .Include(s => s.Plan!)
                    .ThenInclude(p => p.Features)
                .Where(s => s.TenantId == tenantId)
                .OrderByDescending(s => s.StartedAtUtc)
                .FirstOrDefaultAsync(cancellationToken);

            var overrides = await db.TenantFeatureOverrides.AsNoTracking()
                .Where(o => o.TenantId == tenantId && (o.ExpiresAtUtc == null || o.ExpiresAtUtc > now))
                .ToListAsync(cancellationToken);

            var usages = await db.TenantUsages.AsNoTracking()
                .Where(u => u.TenantId == tenantId)
                .ToListAsync(cancellationToken);

            var features = new Dictionary<string, ResolvedFeatureEntitlement>(StringComparer.Ordinal);
            foreach (string featureKey in EntitlementKeys.All)
            {
                features[featureKey] = new ResolvedFeatureEntitlement(featureKey, false, null, "None", null);
            }

            if (sub?.Plan is not null)
            {
                foreach (var pf in sub.Plan.Features)
                {
                    if (EntitlementKeys.IsKnown(pf.FeatureKey))
                    {
                        features[pf.FeatureKey] = new ResolvedFeatureEntitlement(
                            pf.FeatureKey, pf.IsEnabled, pf.LimitValue, "Plan", null);
                    }
                }
            }

            foreach (var ov in overrides)
            {
                if (EntitlementKeys.IsKnown(ov.FeatureKey))
                {
                    features[ov.FeatureKey] = new ResolvedFeatureEntitlement(
                        ov.FeatureKey, ov.IsEnabled, ov.LimitValue, ov.Source, ov.ExpiresAtUtc);
                }
            }

            bool isTrialExpired = sub is not null
                && sub.Status == SubscriptionStatus.Trialing
                && sub.TrialEndsAtUtc.HasValue
                && sub.TrialEndsAtUtc.Value <= now;

            bool tenantUsable = !isTrialExpired
                && tenant is not null
                && tenant.Status is TenantStatus.PendingVerification or TenantStatus.Active or TenantStatus.GracePeriod;

            if (tenantUsable)
            {
                // service.core is always enabled for active/grace-period/onboarding tenants; only limits apply.
                var core = features[EntitlementKeys.Core];
                long? studentLimit = core.LimitValue ?? sub?.Plan?.MaxStudents;
                features[EntitlementKeys.Core] = core with { IsEnabled = true, LimitValue = studentLimit, Source = core.IsEnabled ? core.Source : "Base" };
            }
            else if (tenant is not null)
            {
                // Suspended/Closed/Offboarding/Trial-Expired tenants retain no write-gated add-on entitlements except core read access.
                foreach (string k in EntitlementKeys.All)
                {
                    if (k != EntitlementKeys.Core)
                    {
                        features[k] = features[k] with { IsEnabled = false };
                    }
                }
            }

            var usageCurrent = usages.ToDictionary(u => u.MetricKey, u => u.CurrentValue, StringComparer.Ordinal);
            var usageLimits = usages.ToDictionary(u => u.MetricKey, u => u.LimitValue, StringComparer.Ordinal);

            var resolved = new ResolvedTenantEntitlements(
                TenantId: tenantId,
                PlanCode: sub?.Plan?.Code,
                TenantStatus: tenant?.Status.ToString(),
                Features: features,
                UsageCurrent: usageCurrent,
                UsageLimits: usageLimits,
                ResolvedAtUtc: now,
                SubscriptionStatus: sub?.Status.ToString(),
                TrialEndsAtUtc: sub?.TrialEndsAtUtc,
                IsTrialExpired: isTrialExpired);

            if (cache is not null)
            {
                TimeSpan ttl = CacheTtl;
                if (sub?.Status == SubscriptionStatus.Trialing && sub.TrialEndsAtUtc.HasValue && sub.TrialEndsAtUtc.Value > now)
                {
                    TimeSpan remaining = sub.TrialEndsAtUtc.Value - now;
                    if (remaining < ttl)
                    {
                        ttl = remaining < TimeSpan.FromSeconds(5) ? TimeSpan.FromSeconds(5) : remaining;
                    }
                }

                await cache.SetAsync(key, resolved, ttl, cancellationToken);
            }

            return resolved;
        }
        finally
        {
            RestoreContext(prev.IsResolved, prev.IsPlatformScope, prev.TenantId, prev.BranchId);
        }
    }

    public async Task<bool> IsEnabledAsync(Guid tenantId, string featureKey, CancellationToken cancellationToken = default)
    {
        if (!EntitlementKeys.IsKnown(featureKey))
        {
            return false;
        }

        var resolved = await ResolveAsync(tenantId, cancellationToken);
        return resolved.Features.TryGetValue(featureKey, out var item) && item.IsEnabled;
    }

    public async Task InvalidateTenantAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        var cache = serviceProvider.GetService<IDistributedCacheService>();
        if (cache is not null)
        {
            await cache.RemoveAsync(CacheKey(tenantId), cancellationToken);
        }
    }

    public async Task InvalidatePlanAsync(Guid planId, CancellationToken cancellationToken = default)
    {
        var cache = serviceProvider.GetService<IDistributedCacheService>();
        if (cache is null)
        {
            return;
        }

        var prev = (tenantContext.IsResolved, tenantContext.IsPlatformScope, tenantContext.TenantId, tenantContext.BranchId);
        tenantContext.SetPlatformScope();
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
            var tenantIds = await db.TenantSubscriptions.AsNoTracking()
                .Where(s => s.PlanId == planId)
                .Select(s => s.TenantId)
                .Distinct()
                .ToListAsync(cancellationToken);

            foreach (Guid tid in tenantIds)
            {
                await cache.RemoveAsync(CacheKey(tid), cancellationToken);
            }
        }
        finally
        {
            RestoreContext(prev.IsResolved, prev.IsPlatformScope, prev.TenantId, prev.BranchId);
        }
    }

    private void RestoreContext(bool wasResolved, bool wasPlatform, Guid? tenantId, Guid? branchId)
    {
        if (!wasResolved) { tenantContext.Clear(); }
        else if (wasPlatform) { tenantContext.SetPlatformScope(); }
        else if (tenantId.HasValue) { tenantContext.SetVerifiedTenant(tenantId.Value, branchId); }
        else { tenantContext.Clear(); }
    }
}
