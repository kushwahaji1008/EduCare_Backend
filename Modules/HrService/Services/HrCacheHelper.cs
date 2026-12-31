using EduCare.BuildingBlocks.Application.Caching;
using EduCare.Modules.Hr.Domain;
using Microsoft.Extensions.Logging;

namespace EduCare.Modules.Hr.Services;

public sealed class HrCacheHelper(IDistributedCacheService cache, ILogger<HrCacheHelper> logger)
{
    public static readonly TimeSpan EmployeeTtl = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan LeaveBalanceTtl = TimeSpan.FromMinutes(10);

    public async Task<T?> TryGetAsync<T>(string key, CancellationToken ct)
    {
        try { return await cache.GetAsync<T>(key, ct); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Redis read failed for {CacheKey}; falling back to PostgreSQL.", key);
            return default;
        }
    }

    public async Task TrySetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken ct)
    {
        try { await cache.SetAsync(key, value, ttl, ct); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Redis write failed for {CacheKey}.", key);
        }
    }

    public async Task TryRemoveAsync(string key, CancellationToken ct)
    {
        try { await cache.RemoveAsync(key, ct); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Redis invalidation failed for {CacheKey}.", key);
        }
    }

    public Task InvalidateEmployeeAsync(Guid tenantId, Guid employeeId, CancellationToken ct) =>
        TryRemoveAsync(HrDomainRules.BuildEmployeeCacheKey(tenantId, employeeId), ct);

    public Task InvalidateLeaveBalanceAsync(Guid tenantId, Guid employeeId, int year, CancellationToken ct) =>
        TryRemoveAsync(HrDomainRules.BuildLeaveBalanceCacheKey(tenantId, employeeId, year), ct);
}
