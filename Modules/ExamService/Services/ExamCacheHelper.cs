using EduCare.BuildingBlocks.Application.Caching;
using EduCare.Modules.Exam.Domain;
using Microsoft.Extensions.Logging;

namespace EduCare.Modules.Exam.Services;

public sealed class ExamCacheHelper(IDistributedCacheService cache, ILogger<ExamCacheHelper> logger)
{
    public static readonly TimeSpan ResultTtl = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan AnalyticsTtl = TimeSpan.FromMinutes(15);

    public async Task<T?> TryGetAsync<T>(string key, CancellationToken ct)
    {
        try
        {
            return await cache.GetAsync<T>(key, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Redis read failed for {CacheKey}; falling back to PostgreSQL.", key);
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
            logger.LogWarning(ex, "Redis write failed for {CacheKey}.", key);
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
            logger.LogWarning(ex, "Redis invalidation failed for {CacheKey}.", key);
        }
    }

    public async Task InvalidateExamAsync(Guid tenantId, Guid examId, IEnumerable<Guid> studentIds, CancellationToken ct)
    {
        await TryRemoveAsync(ExamDomainRules.BuildAnalyticsCacheKey(tenantId, examId), ct);
        foreach (Guid sid in studentIds.Distinct())
        {
            await TryRemoveAsync(ExamDomainRules.BuildResultCacheKey(tenantId, examId, sid), ct);
        }
    }
}
