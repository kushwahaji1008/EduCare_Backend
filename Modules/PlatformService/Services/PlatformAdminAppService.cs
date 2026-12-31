using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Caching;
using EduCare.BuildingBlocks.Application.Pagination;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.Modules.Platform.Contracts;
using EduCare.Modules.Platform.Domain;
using EduCare.Modules.Platform.Models;
using EduCare.Modules.Platform.Persistence;
using EduCare.Modules.System.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using EduCare.BuildingBlocks.Application.Results;
using System.Text.Json;

namespace EduCare.Modules.Platform.Services;

public sealed class PlatformAdminAppService(
    PlatformDbContext db,
    IAuthorizationPolicyContext authz,
    FoundationDbContext foundationDb,
    IEntitlementResolver entitlementResolver,
    IAuditEventRecorder audit,
    IClock clock,
    IServiceProvider serviceProvider)
{
    private const string PublicPlansCacheKey = "platform:public-plans";
    private const string FeatureCatalogCacheKey = "platform:feature-catalog";
    private static readonly TimeSpan PublicPlansCacheTtl = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan FeatureCatalogCacheTtl = TimeSpan.FromMinutes(30);

    private sealed record PublicPlanLimitsDto(int MaxBranches, int MaxStudents, int MaxEmployees, int MaxStorageMb);
    private sealed record PublicPlanFeatureDetailDto(string FeatureKey, bool IsEnabled, long? LimitValue);
    private sealed record PublicPlanCacheItem(
        Guid Id,
        string Code,
        string Name,
        string Description,
        string BillingInterval,
        decimal PriceAmount,
        decimal MonthlyPrice,
        decimal AnnualPrice,
        string Currency,
        int TrialDays,
        PublicPlanLimitsDto Limits,
        List<string> Features,
        List<PublicPlanFeatureDetailDto> FeatureDetails);

    private sealed record FeatureCatalogCacheItem(
        string Key,
        string ModuleName,
        string DisplayName,
        string Category,
        bool IsMetered,
        string? MeterUnit,
        int SortOrder);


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


    public async Task<ServiceOutcome> ListPublicPlansAsync(CancellationToken cancellationToken)
    {
        var cache = serviceProvider.GetService<IDistributedCacheService>();
        if (cache is not null)
        {
            var cached = await cache.GetAsync<List<PublicPlanCacheItem>>(PublicPlansCacheKey, cancellationToken);
            if (cached is not null)
            {
                return ServiceOutcome.Ok(cached);
            }
        }

        var plans = await db.SubscriptionPlans
            .AsNoTracking()
            .Include(p => p.Features)
            .Where(p => p.IsActive && p.IsPublic)
            .OrderBy(p => p.PriceAmount)
            .Select(p => new PublicPlanCacheItem(
                p.Id,
                p.Code,
                p.Name,
                p.Description,
                p.BillingInterval,
                p.PriceAmount,
                p.MonthlyPrice > 0m ? p.MonthlyPrice : p.PriceAmount,
                p.AnnualPrice > 0m ? p.AnnualPrice : p.PriceAmount * 10m,
                p.Currency,
                p.TrialDays,
                new PublicPlanLimitsDto(p.MaxBranches, p.MaxStudents, p.MaxEmployees, p.MaxStorageMb),
                p.Features.Where(f => f.IsEnabled).Select(f => f.FeatureKey).OrderBy(k => k).ToList(),
                p.Features.Where(f => f.IsEnabled).OrderBy(f => f.FeatureKey).Select(f => new PublicPlanFeatureDetailDto(f.FeatureKey, f.IsEnabled, f.LimitValue)).ToList()))
            .ToListAsync(cancellationToken);

        if (cache is not null)
        {
            await cache.SetAsync(PublicPlansCacheKey, plans, PublicPlansCacheTtl, cancellationToken);
        }

        return ServiceOutcome.Ok(plans);
    }



    public async Task<ServiceOutcome> ListAuditLogsAsync(int? page, int? pageSize, string? action, CancellationToken cancellationToken)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AuditRead, requireTenantScope: false, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        var paging = PageRequest.CreateClamped(page, pageSize);

        await using var tx = await foundationDb.Database.BeginTransactionAsync(cancellationToken);
        var query = foundationDb.AuditLogs.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(action))
        {
            query = query.Where(a => a.Action.Contains(action.Trim()));
        }

        long total = await query.LongCountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(a => a.OccurredAtUtc)
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .Select(a => new
            {
                a.Id,
                a.TenantId,
                a.BranchId,
                a.ActorUserId,
                a.ActorType,
                a.Action,
                a.ResourceType,
                a.ResourceId,
                a.Outcome,
                a.Reason,
                a.CorrelationId,
                a.MetadataJson,
                a.OccurredAtUtc
            })
            .ToListAsync(cancellationToken);

        return ServiceOutcome.Ok(new PagedResponse<object>(items, paging.Page, paging.PageSize, total));
    }



    public async Task<ServiceOutcome> GetPlatformOverviewAsync(CancellationToken cancellationToken)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.PlatformAnalyticsRead, requireTenantScope: false, requirePlatformScope: true);

        if (authErr is not null) { return authErr; }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        int totalTenants = await db.Tenants.CountAsync(cancellationToken);
        var byStatus = await db.Tenants
            .GroupBy(t => t.Status)
            .Select(g => new { status = g.Key.ToString(), count = g.Count() })
            .ToListAsync(cancellationToken);
        var byType = await db.Tenants
            .GroupBy(t => t.InstitutionType)
            .Select(g => new { institutionType = g.Key.ToString(), count = g.Count() })
            .ToListAsync(cancellationToken);
        int totalPlans = await db.SubscriptionPlans.CountAsync(p => p.IsActive, cancellationToken);

        return ServiceOutcome.Ok(new
        {
            totalTenants,
            activePlans = totalPlans,
            tenantsByStatus = byStatus,
            tenantsByType = byType
        });
    }



    public async Task<ServiceOutcome> ListPlatformTenantsAsync(
        int? page,
        int? pageSize,
        string? search,
        string? status = null,
        string? planCode = null,
        string? institutionType = null,
        CancellationToken cancellationToken = default)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.PlatformTenantsRead, requireTenantScope: false, requirePlatformScope: true);

        if (authErr is not null) { return authErr; }

        var paging = PageRequest.CreateClamped(page, pageSize);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        var query = db.Tenants.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            string pattern = $"%{search.Trim()}%";
            query = query.Where(t => EF.Functions.ILike(t.Name, pattern) || EF.Functions.ILike(t.Slug, pattern) || EF.Functions.ILike(t.ContactEmail, pattern));
        }

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<TenantStatus>(status.Trim(), ignoreCase: true, out var parsedStatus))
        {
            query = query.Where(t => t.Status == parsedStatus);
        }

        if (!string.IsNullOrWhiteSpace(institutionType) && Enum.TryParse<InstitutionType>(institutionType.Trim(), ignoreCase: true, out var parsedType))
        {
            query = query.Where(t => t.InstitutionType == parsedType);
        }

        if (!string.IsNullOrWhiteSpace(planCode))
        {
            string code = planCode.Trim().ToUpperInvariant();
            var matchingTenantIds = db.TenantSubscriptions.AsNoTracking()
                .Where(s => s.Plan != null && s.Plan.Code == code)
                .Select(s => s.TenantId)
                .Distinct();
            query = query.Where(t => matchingTenantIds.Contains(t.Id));
        }

        long total = await query.LongCountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(t => t.CreatedAtUtc)
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .Select(t => new
            {
                t.Id,
                t.Slug,
                t.Name,
                institutionType = t.InstitutionType.ToString(),
                status = t.Status.ToString(),
                t.ContactEmail,
                t.EmailVerifiedAtUtc,
                t.DefaultTimezone,
                t.DefaultCurrency,
                t.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);

        return ServiceOutcome.Ok(new PagedResponse<object>(items, paging.Page, paging.PageSize, total));
    }



    public async Task<ServiceOutcome> UpdateTenantStatusAsync(Guid tenantId, UpdateTenantStatusRequest request, string correlationId, CancellationToken cancellationToken)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.PlatformTenantsManage, requireTenantScope: false, requirePlatformScope: true);

        if (authErr is not null || session is null) { return authErr!; }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var tenant = await db.Tenants.FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken);
        if (tenant is null)
        {
            return ServiceOutcome.Fail( 404, "TENANT_NOT_FOUND", "Not found", "Tenant not found.");
        }

        if (!PlatformLifecycleRules.IsValidTenantTransition(tenant.Status, request.Status))
        {
            return ServiceOutcome.Fail(
                409,
                "INVALID_LIFECYCLE_TRANSITION",
                "Invalid tenant transition",
                $"Transition from '{tenant.Status}' to '{request.Status}' is not permitted.");
        }

        string previousStatus = tenant.Status.ToString();
        tenant.Status = request.Status;
        tenant.UpdatedAtUtc = clock.UtcNow;

        if (request.Status == TenantStatus.GracePeriod)
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT set_config('app.tenant_id', {tenantId.ToString("D")}, true);",
                cancellationToken);
            var sub = await db.TenantSubscriptions
                .OrderByDescending(s => s.StartedAtUtc)
                .FirstOrDefaultAsync(s => s.TenantId == tenantId, cancellationToken);
            if (sub is not null)
            {
                sub.Status = SubscriptionStatus.GracePeriod;
                sub.GracePeriodEndsAtUtc = clock.UtcNow.AddDays(Math.Clamp(request.GraceDays ?? 7, 1, 60));
                sub.UpdatedAtUtc = clock.UtcNow;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        await entitlementResolver.InvalidateTenantAsync(tenantId, cancellationToken);

        await audit.RecordAsync(null, null, session.UserId, "platform-admin",
            "platform.tenant_status_changed", "tenant", tenantId.ToString("D"),
            "succeeded", request.Reason, correlationId, null,
            JsonSerializer.Serialize(new { from = previousStatus, to = request.Status.ToString() }),
            cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new { tenantId, previousStatus, newStatus = request.Status.ToString() });
    }

    public async Task<ServiceOutcome> GetPlatformTenantDetailAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.PlatformTenantsRead, requireTenantScope: false, requirePlatformScope: true);
        if (authErr is not null) { return authErr; }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var tenant = await db.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken);
        if (tenant is null) { return ServiceOutcome.Fail(404, "TENANT_NOT_FOUND", "Not found", "Tenant not found."); }

        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT set_config('app.tenant_id', {tenantId.ToString("D")}, true);", cancellationToken);
        var branches = await db.Branches.AsNoTracking().Where(b => b.TenantId == tenantId).Select(b => new { b.Id, b.Code, b.Name, b.IsPrimary, b.IsActive, b.TimezoneId }).ToListAsync(cancellationToken);
        var subscription = await db.TenantSubscriptions.AsNoTracking().Include(s => s.Plan).Where(s => s.TenantId == tenantId).OrderByDescending(s => s.StartedAtUtc).Select(s => new { s.Status, planCode = s.Plan!.Code, s.StartedAtUtc, s.CurrentPeriodEndUtc }).FirstOrDefaultAsync(cancellationToken);
        var usages = await db.TenantUsages.AsNoTracking().Where(u => u.TenantId == tenantId).Select(u => new { u.MetricKey, u.CurrentValue, u.LimitValue }).ToListAsync(cancellationToken);

        return ServiceOutcome.Ok(new { tenant.Id, tenant.Slug, tenant.Name, status = tenant.Status.ToString(), tenant.ContactEmail, tenant.EmailVerifiedAtUtc, tenant.DefaultTimezone, tenant.DefaultCurrency, branches, subscription, usages });
    }

    public async Task<ServiceOutcome> ListFeatureCatalogAsync(CancellationToken cancellationToken)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.PlatformFeaturesRead, requireTenantScope: false, requirePlatformScope: true);
        if (authErr is not null) { return authErr; }

        var cache = serviceProvider.GetService<IDistributedCacheService>();
        if (cache is not null)
        {
            var cached = await cache.GetAsync<List<FeatureCatalogCacheItem>>(FeatureCatalogCacheKey, cancellationToken);
            if (cached is not null)
            {
                return ServiceOutcome.Ok(cached);
            }
        }

        var items = await db.FeatureCatalog
            .AsNoTracking()
            .OrderBy(f => f.SortOrder)
            .Select(f => new FeatureCatalogCacheItem(
                f.Key,
                f.ModuleName,
                f.DisplayName,
                f.Category,
                f.IsMetered,
                f.MeterUnit,
                f.SortOrder))
            .ToListAsync(cancellationToken);

        if (cache is not null)
        {
            await cache.SetAsync(FeatureCatalogCacheKey, items, FeatureCatalogCacheTtl, cancellationToken);
        }

        return ServiceOutcome.Ok(items);
    }

    public async Task<ServiceOutcome> ListAllPlatformPlansAsync(CancellationToken cancellationToken)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.PlatformPlansRead, requireTenantScope: false, requirePlatformScope: true);
        if (authErr is not null) { return authErr; }

        var plans = await db.SubscriptionPlans
            .AsNoTracking()
            .Include(p => p.Features)
            .OrderBy(p => p.PriceAmount)
            .Select(p => new
            {
                p.Id,
                p.Code,
                p.Name,
                p.Description,
                p.BillingInterval,
                p.PriceAmount,
                monthlyPrice = p.MonthlyPrice > 0m ? p.MonthlyPrice : p.PriceAmount,
                annualPrice = p.AnnualPrice > 0m ? p.AnnualPrice : p.PriceAmount * 10m,
                p.Currency,
                p.TrialDays,
                p.MaxBranches,
                p.MaxStudents,
                p.MaxEmployees,
                p.MaxStorageMb,
                p.IsActive,
                p.IsPublic,
                features = p.Features.Where(f => f.IsEnabled).Select(f => f.FeatureKey).OrderBy(k => k).ToList(),
                featureDetails = p.Features.OrderBy(f => f.FeatureKey).Select(f => new { f.FeatureKey, f.IsEnabled, f.LimitValue }).ToList()
            })
            .ToListAsync(cancellationToken);

        return ServiceOutcome.Ok(plans);
    }

    public async Task<ServiceOutcome> GetPlatformPlanByIdAsync(Guid planId, CancellationToken cancellationToken)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.PlatformPlansRead, requireTenantScope: false, requirePlatformScope: true);
        if (authErr is not null) { return authErr; }

        var plan = await db.SubscriptionPlans
            .AsNoTracking()
            .Include(p => p.Features)
            .FirstOrDefaultAsync(p => p.Id == planId, cancellationToken);
        if (plan is null)
        {
            return ServiceOutcome.Fail(404, "PLAN_NOT_FOUND", "Not found", "Subscription plan not found.");
        }

        return ServiceOutcome.Ok(ToPlanResponse(plan));
    }

    public async Task<ServiceOutcome> SetPlatformPlanStatusAsync(Guid planId, SetPlanStatusRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.PlatformPlansManage, requireTenantScope: false, requirePlatformScope: true);
        if (authErr is not null || session is null) { return authErr!; }

        var plan = await db.SubscriptionPlans.Include(p => p.Features).FirstOrDefaultAsync(p => p.Id == planId, cancellationToken);
        if (plan is null)
        {
            return ServiceOutcome.Fail(404, "PLAN_NOT_FOUND", "Not found", "Subscription plan not found.");
        }

        bool previous = plan.IsActive;
        plan.IsActive = request.IsActive;
        plan.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        await entitlementResolver.InvalidatePlanAsync(plan.Id, cancellationToken);
        var planCache = serviceProvider.GetService<IDistributedCacheService>();
        if (planCache is not null)
        {
            await planCache.RemoveAsync(PublicPlansCacheKey, cancellationToken);
        }

        await audit.RecordAsync(null, null, session.UserId, "platform-admin",
            request.IsActive ? "platform.plan_activated" : "platform.plan_deactivated",
            "subscription_plan", plan.Id.ToString("D"), "succeeded", plan.Code, correlationId, null,
            JsonSerializer.Serialize(new { from = previous, to = request.IsActive }),
            cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(ToPlanResponse(plan));
    }

    public async Task<ServiceOutcome> UpsertPlatformPlanAsync(UpsertSubscriptionPlanRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.PlatformPlansManage, requireTenantScope: false, requirePlatformScope: true);
        if (authErr is not null || session is null) { return authErr!; }

        string code = (request.Code ?? string.Empty).Trim().ToUpperInvariant();
        if (code.Length < 2 || code.Length > 64)
        {
            return ServiceOutcome.Fail(400, "INVALID_PLAN_CODE", "Invalid code", "Plan code must be 2-64 characters.");
        }

        decimal monthly = request.MonthlyPrice ?? request.PriceAmount;
        decimal annual = request.AnnualPrice ?? (monthly * 10m);
        if (monthly < 0m || annual < 0m)
        {
            return ServiceOutcome.Fail(400, "INVALID_PRICE", "Invalid price", "Plan prices must be zero or positive.");
        }

        var (desiredFeatures, featErr) = await ValidatePlanFeaturesAsync(request.FeatureKeys, request.Features, cancellationToken);
        if (featErr is not null) { return featErr; }

        DateTimeOffset now = clock.UtcNow;
        var plan = await db.SubscriptionPlans
            .Include(p => p.Features)
            .FirstOrDefaultAsync(p => p.Code == code, cancellationToken);
        bool created = plan is null;
        if (plan is null)
        {
            plan = new SubscriptionPlan
            {
                Code = code,
                CreatedAtUtc = now
            };
            db.SubscriptionPlans.Add(plan);
        }

        plan.Name = request.Name.Trim();
        plan.Description = (request.Description ?? string.Empty).Trim();
        plan.BillingInterval = string.IsNullOrWhiteSpace(request.BillingInterval) ? "monthly" : request.BillingInterval.Trim().ToLowerInvariant();
        plan.MonthlyPrice = decimal.Round(monthly, 2, MidpointRounding.AwayFromZero);
        plan.AnnualPrice = decimal.Round(annual, 2, MidpointRounding.AwayFromZero);
        plan.PriceAmount = string.Equals(plan.BillingInterval, "yearly", StringComparison.OrdinalIgnoreCase) ? plan.AnnualPrice : plan.MonthlyPrice;
        plan.Currency = string.IsNullOrWhiteSpace(request.Currency) ? "INR" : request.Currency.Trim().ToUpperInvariant();
        plan.TrialDays = Math.Clamp(request.TrialDays, 0, 365);
        plan.MaxBranches = Math.Max(1, request.MaxBranches);
        plan.MaxStudents = Math.Max(1, request.MaxStudents);
        plan.MaxEmployees = Math.Max(1, request.MaxEmployees);
        plan.MaxStorageMb = Math.Max(100, request.MaxStorageMb);
        plan.IsActive = request.IsActive;
        plan.IsPublic = request.IsPublic;
        plan.UpdatedAtUtc = now;

        await db.SaveChangesAsync(cancellationToken);

        if (desiredFeatures is not null)
        {
            ApplyPlanFeatures(plan, desiredFeatures);
            await db.SaveChangesAsync(cancellationToken);
        }

        await entitlementResolver.InvalidatePlanAsync(plan.Id, cancellationToken);
        var planCache = serviceProvider.GetService<IDistributedCacheService>();
        if (planCache is not null)
        {
            await planCache.RemoveAsync(PublicPlansCacheKey, cancellationToken);
        }

        await audit.RecordAsync(null, null, session.UserId, "platform-admin",
            created ? "platform.plan_created" : "platform.plan_updated", "subscription_plan", plan.Id.ToString("D"),
            "succeeded", plan.Code, correlationId, null, cancellationToken: cancellationToken);

        var dto = ToPlanResponse(plan);
        return created
            ? ServiceOutcome.Created($"/api/v1/platform/plans/{plan.Id}", dto)
            : ServiceOutcome.Ok(dto);
    }

    public async Task<ServiceOutcome> UpdatePlatformPlanAsync(Guid planId, UpdateSubscriptionPlanRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.PlatformPlansManage, requireTenantScope: false, requirePlatformScope: true);
        if (authErr is not null || session is null) { return authErr!; }

        var (desiredFeatures, featErr) = await ValidatePlanFeaturesAsync(request.FeatureKeys, request.Features, cancellationToken);
        if (featErr is not null) { return featErr; }

        var plan = await db.SubscriptionPlans
            .Include(p => p.Features)
            .FirstOrDefaultAsync(p => p.Id == planId, cancellationToken);
        if (plan is null)
        {
            return ServiceOutcome.Fail(404, "PLAN_NOT_FOUND", "Not found", "Subscription plan not found.");
        }

        if (request.MonthlyPrice.HasValue && request.MonthlyPrice.Value < 0m || request.AnnualPrice.HasValue && request.AnnualPrice.Value < 0m)
        {
            return ServiceOutcome.Fail(400, "INVALID_PRICE", "Invalid price", "Plan prices must be zero or positive.");
        }

        plan.Name = string.IsNullOrWhiteSpace(request.Name) ? plan.Name : request.Name.Trim();
        if (request.Description is not null) { plan.Description = request.Description.Trim(); }
        if (!string.IsNullOrWhiteSpace(request.BillingInterval)) { plan.BillingInterval = request.BillingInterval.Trim().ToLowerInvariant(); }
        if (request.MonthlyPrice.HasValue) { plan.MonthlyPrice = decimal.Round(request.MonthlyPrice.Value, 2, MidpointRounding.AwayFromZero); }
        if (request.AnnualPrice.HasValue) { plan.AnnualPrice = decimal.Round(request.AnnualPrice.Value, 2, MidpointRounding.AwayFromZero); }
        plan.PriceAmount = string.Equals(plan.BillingInterval, "yearly", StringComparison.OrdinalIgnoreCase)
            ? (plan.AnnualPrice > 0m ? plan.AnnualPrice : plan.PriceAmount)
            : (plan.MonthlyPrice > 0m ? plan.MonthlyPrice : plan.PriceAmount);
        if (!string.IsNullOrWhiteSpace(request.Currency)) { plan.Currency = request.Currency.Trim().ToUpperInvariant(); }
        if (request.TrialDays.HasValue) { plan.TrialDays = Math.Clamp(request.TrialDays.Value, 0, 365); }
        if (request.MaxBranches.HasValue) { plan.MaxBranches = Math.Max(1, request.MaxBranches.Value); }
        if (request.MaxStudents.HasValue) { plan.MaxStudents = Math.Max(1, request.MaxStudents.Value); }
        if (request.MaxEmployees.HasValue) { plan.MaxEmployees = Math.Max(1, request.MaxEmployees.Value); }
        if (request.MaxStorageMb.HasValue) { plan.MaxStorageMb = Math.Max(100, request.MaxStorageMb.Value); }
        if (request.IsActive.HasValue) { plan.IsActive = request.IsActive.Value; }
        if (request.IsPublic.HasValue) { plan.IsPublic = request.IsPublic.Value; }
        plan.UpdatedAtUtc = clock.UtcNow;

        if (desiredFeatures is not null)
        {
            ApplyPlanFeatures(plan, desiredFeatures);
        }

        await db.SaveChangesAsync(cancellationToken);
        await entitlementResolver.InvalidatePlanAsync(plan.Id, cancellationToken);
        var planCache = serviceProvider.GetService<IDistributedCacheService>();
        if (planCache is not null)
        {
            await planCache.RemoveAsync(PublicPlansCacheKey, cancellationToken);
        }

        await audit.RecordAsync(null, null, session.UserId, "platform-admin",
            "platform.plan_updated", "subscription_plan", plan.Id.ToString("D"),
            "succeeded", plan.Code, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(ToPlanResponse(plan));
    }

    public async Task<ServiceOutcome> GetPlatformTenantEntitlementsAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var session = authz.CurrentSession;
        if (session is null) { return ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue."); }
        if (session.MfaSetupRequired) { return ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA required", "Enroll TOTP MFA before continuing."); }
        if (!session.IsPlatformMode) { return ServiceOutcome.Fail(403, "PLATFORM_SCOPE_REQUIRED", "Platform scope required", "Switch to Platform Control Plane context to perform this action."); }
        if (!authz.HasPermission(PermissionCodes.PlatformTenantsRead) && !authz.HasPermission(PermissionCodes.PlatformEntitlementsOverride))
        {
            return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Missing required permission 'platform.tenants.read' or 'platform.entitlements.override'.");
        }

        var resolved = await entitlementResolver.ResolveAsync(tenantId, cancellationToken);
        return ServiceOutcome.Ok(new
        {
            tenantId = resolved.TenantId,
            planCode = resolved.PlanCode,
            tenantStatus = resolved.TenantStatus,
            resolvedAtUtc = resolved.ResolvedAtUtc,
            enabledFeatures = resolved.Features.Values.Where(f => f.IsEnabled).Select(f => f.Key).OrderBy(k => k).ToList(),
            features = resolved.Features.Values.OrderBy(f => f.Key).ToList(),
            usage = resolved.UsageCurrent,
            limits = resolved.UsageLimits
        });
    }

    public async Task<ServiceOutcome> SetTenantFeatureOverrideAsync(
        Guid tenantId,
        SetTenantFeatureOverrideRequest request,
        string correlationId,
        CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.PlatformEntitlementsOverride, requireTenantScope: false, requirePlatformScope: true);
        if (authErr is not null || session is null) { return authErr!; }

        string featureKey = (request.FeatureKey ?? string.Empty).Trim();
        if (!EntitlementKeys.IsKnown(featureKey))
        {
            return ServiceOutcome.Fail(400, "UNKNOWN_FEATURE_KEY", "Invalid feature key", $"Feature key '{featureKey}' is not one of the 18 catalog features.");
        }

        DateTimeOffset now = clock.UtcNow;
        if (request.ExpiresAtUtc.HasValue && request.ExpiresAtUtc.Value <= now)
        {
            return ServiceOutcome.Fail(400, "INVALID_EXPIRY", "Invalid expiry", "Override expiry must be in the future.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        bool tenantExists = await db.Tenants.AsNoTracking().AnyAsync(t => t.Id == tenantId, cancellationToken);
        if (!tenantExists)
        {
            return ServiceOutcome.Fail(404, "TENANT_NOT_FOUND", "Not found", "Tenant not found.");
        }

        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT set_config('app.tenant_id', {tenantId.ToString("D")}, true);", cancellationToken);
        var ov = await db.TenantFeatureOverrides.FirstOrDefaultAsync(o => o.TenantId == tenantId && o.FeatureKey == featureKey, cancellationToken);
        string source = string.IsNullOrWhiteSpace(request.Source) ? (request.IsEnabled ? "Addon" : "Revoked") : request.Source.Trim();
        object? before = ov is null ? null : new { ov.FeatureKey, ov.IsEnabled, ov.LimitValue, ov.Source, ov.ExpiresAtUtc, ov.Reason };

        if (ov is null)
        {
            ov = new TenantFeatureOverride
            {
                TenantId = tenantId,
                FeatureKey = featureKey
            };
            db.TenantFeatureOverrides.Add(ov);
        }

        ov.IsEnabled = request.IsEnabled;
        ov.LimitValue = request.LimitValue;
        ov.Source = source;
        ov.ExpiresAtUtc = request.ExpiresAtUtc;
        ov.Reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
        ov.UpdatedByUserId = session.UserId;
        ov.UpdatedAtUtc = now;

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await entitlementResolver.InvalidateTenantAsync(tenantId, cancellationToken);

        await audit.RecordAsync(tenantId, null, session.UserId, "platform-admin",
            "platform.tenant_feature_override_set", "tenant_feature_override", $"{tenantId:D}:{featureKey}",
            "succeeded", $"{source}:enabled={request.IsEnabled}", correlationId, null,
            JsonSerializer.Serialize(new
            {
                before,
                after = new { featureKey, request.IsEnabled, request.LimitValue, source, request.ExpiresAtUtc, ov.Reason }
            }),
            cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(ov);
    }

    public async Task<ServiceOutcome> RemoveTenantFeatureOverrideAsync(
        Guid tenantId,
        string featureKey,
        string correlationId,
        CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.PlatformEntitlementsOverride, requireTenantScope: false, requirePlatformScope: true);
        if (authErr is not null || session is null) { return authErr!; }

        string key = (featureKey ?? string.Empty).Trim();
        if (!EntitlementKeys.IsKnown(key))
        {
            return ServiceOutcome.Fail(400, "UNKNOWN_FEATURE_KEY", "Invalid feature key", $"Feature key '{key}' is not one of the 18 catalog features.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT set_config('app.tenant_id', {tenantId.ToString("D")}, true);", cancellationToken);
        var ov = await db.TenantFeatureOverrides.FirstOrDefaultAsync(o => o.TenantId == tenantId && o.FeatureKey == key, cancellationToken);
        if (ov is null)
        {
            return ServiceOutcome.Fail(404, "OVERRIDE_NOT_FOUND", "Not found", $"No override found for feature '{key}'.");
        }

        var before = new { ov.FeatureKey, ov.IsEnabled, ov.LimitValue, ov.Source, ov.ExpiresAtUtc, ov.Reason };
        db.TenantFeatureOverrides.Remove(ov);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await entitlementResolver.InvalidateTenantAsync(tenantId, cancellationToken);

        await audit.RecordAsync(tenantId, null, session.UserId, "platform-admin",
            "platform.tenant_feature_override_removed", "tenant_feature_override", $"{tenantId:D}:{key}",
            "succeeded", "reverted_to_plan_default", correlationId, null,
            JsonSerializer.Serialize(new { before, after = (object?)null }),
            cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new { removed = true, tenantId, featureKey = key });
    }

    private async Task<(List<PlanFeatureInput>? Items, ServiceOutcome? Error)> ValidatePlanFeaturesAsync(
        IReadOnlyList<string>? featureKeys,
        IReadOnlyList<PlanFeatureInput>? features,
        CancellationToken cancellationToken)
    {
        if (featureKeys is null && features is null)
        {
            return (null, null);
        }

        var merged = new List<PlanFeatureInput>();
        if (features is not null) { merged.AddRange(features); }
        else if (featureKeys is not null)
        {
            merged.AddRange(featureKeys.Where(k => !string.IsNullOrWhiteSpace(k)).Distinct(StringComparer.Ordinal).Select(k => new PlanFeatureInput(k.Trim(), true, null)));
        }

        var catalogKeys = (await db.FeatureCatalog.AsNoTracking().Select(f => f.Key).ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);

        foreach (var item in merged)
        {
            if (!catalogKeys.Contains(item.FeatureKey))
            {
                return (null, ServiceOutcome.Fail(400, "UNKNOWN_FEATURE_KEY", "Invalid feature key", $"Feature key '{item.FeatureKey}' does not exist in feature_catalog."));
            }
        }

        return (merged, null);
    }

    private void ApplyPlanFeatures(SubscriptionPlan plan, List<PlanFeatureInput> desired)
    {
        var desiredMap = desired.GroupBy(f => f.FeatureKey, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Last(), StringComparer.Ordinal);

        var existingMap = plan.Features.ToDictionary(f => f.FeatureKey, StringComparer.Ordinal);

        foreach (var (key, spec) in desiredMap)
        {
            if (existingMap.TryGetValue(key, out var pf))
            {
                pf.IsEnabled = spec.IsEnabled;
                pf.LimitValue = spec.LimitValue;
            }
            else
            {
                db.PlanFeatures.Add(new PlanFeature
                {
                    PlanId = plan.Id,
                    FeatureKey = key,
                    IsEnabled = spec.IsEnabled,
                    LimitValue = spec.LimitValue
                });
            }
        }

        foreach (var (key, pf) in existingMap)
        {
            if (!desiredMap.ContainsKey(key))
            {
                pf.IsEnabled = false;
            }
        }
    }

    private static object ToPlanResponse(SubscriptionPlan plan) => new
    {
        plan.Id,
        plan.Code,
        plan.Name,
        plan.Description,
        plan.BillingInterval,
        plan.PriceAmount,
        plan.MonthlyPrice,
        plan.AnnualPrice,
        plan.Currency,
        plan.TrialDays,
        plan.MaxBranches,
        plan.MaxStudents,
        plan.MaxEmployees,
        plan.MaxStorageMb,
        plan.IsActive,
        plan.IsPublic,
        features = plan.Features.Where(f => f.IsEnabled).Select(f => f.FeatureKey).OrderBy(k => k).ToList(),
        featureDetails = plan.Features.OrderBy(f => f.FeatureKey).Select(f => new { f.FeatureKey, f.IsEnabled, f.LimitValue }).ToList()
    };



}

