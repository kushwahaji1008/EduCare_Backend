using EduCare.BuildingBlocks.Application.Caching;
using EduCare.Modules.Learning.Domain;
using Microsoft.Extensions.Logging;

namespace EduCare.Modules.Learning.Services;

public sealed class LearningCacheHelper(IDistributedCacheService cache, ILogger<LearningCacheHelper> logger)
{
    public static readonly TimeSpan CourseTtl = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan ProgressTtl = TimeSpan.FromMinutes(15);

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

    public Task InvalidateCourseAsync(Guid tenantId, Guid courseId, CancellationToken ct) =>
        TryRemoveAsync(LearningDomainRules.BuildCourseCacheKey(tenantId, courseId), ct);

    public Task InvalidateProgressAsync(Guid tenantId, Guid studentId, Guid courseId, CancellationToken ct) =>
        TryRemoveAsync(LearningDomainRules.BuildProgressCacheKey(tenantId, studentId, courseId), ct);
}
