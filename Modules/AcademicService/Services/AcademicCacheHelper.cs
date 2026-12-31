using EduCare.BuildingBlocks.Application.Caching;
using EduCare.Modules.Academics.Domain;
using Microsoft.Extensions.Logging;

namespace EduCare.Modules.Academics.Services;

/// <summary>
/// Fault-tolerant Redis cache helper enforcing tenant-namespaced keys and graceful degradation
/// so transient cache outages never compromise tenant isolation or database correctness.
/// </summary>
public sealed class AcademicCacheHelper(IDistributedCacheService cache, ILogger<AcademicCacheHelper> logger)
{
    public static readonly TimeSpan ActiveSessionTtl = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan TimetableTtl = TimeSpan.FromMinutes(15);

    public async Task<T?> TryGetAsync<T>(string key, CancellationToken ct)
    {
        try
        {
            return await cache.GetAsync<T>(key, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Redis cache read failed for academic key {CacheKey}; falling back to PostgreSQL.", key);
            return default;
        }
    }

    public async Task TrySetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken ct)
    {
        try
        {
            await cache.SetAsync(key, value, ttl, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Redis cache write failed for academic key {CacheKey}.", key);
        }
    }

    public async Task TryRemoveAsync(string key, CancellationToken ct)
    {
        try
        {
            await cache.RemoveAsync(key, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Redis cache invalidation failed for academic key {CacheKey}.", key);
        }
    }

    public Task InvalidateActiveSessionAsync(Guid tenantId, CancellationToken ct) =>
        TryRemoveAsync(AcademicDomainRules.BuildActiveSessionCacheKey(tenantId), ct);

    public async Task InvalidateTimetableScopeAsync(
        Guid tenantId,
        Guid branchId,
        Guid? sectionId,
        Guid? batchId,
        CancellationToken ct)
    {
        if (sectionId.HasValue)
        {
            await TryRemoveAsync(AcademicDomainRules.BuildTimetableCacheKey(tenantId, branchId, "section", sectionId.Value), ct);
        }

        if (batchId.HasValue)
        {
            await TryRemoveAsync(AcademicDomainRules.BuildTimetableCacheKey(tenantId, branchId, "batch", batchId.Value), ct);
        }

        await TrySetAsync(AcademicDomainRules.BuildTimetableVersionKey(tenantId, branchId), Guid.NewGuid().ToString("N"), TimetableTtl * 2, ct);
    }
}
