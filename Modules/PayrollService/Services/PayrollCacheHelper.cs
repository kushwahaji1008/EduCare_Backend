using EduCare.BuildingBlocks.Application.Caching;
using EduCare.Modules.Payroll.Domain;
using Microsoft.Extensions.Logging;

namespace EduCare.Modules.Payroll.Services;

public sealed class PayrollCacheHelper(IDistributedCacheService cache, ILogger<PayrollCacheHelper> logger)
{
    public static readonly TimeSpan RunTtl = TimeSpan.FromMinutes(10);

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

    public Task InvalidateRunAsync(Guid tenantId, Guid runId, CancellationToken ct) =>
        TryRemoveAsync(PayrollDomainRules.BuildRunCacheKey(tenantId, runId), ct);
}
