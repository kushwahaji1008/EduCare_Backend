using EduCare.BuildingBlocks.Application.Caching;
using EduCare.Modules.Attendance.Domain;
using Microsoft.Extensions.Logging;

namespace EduCare.Modules.Attendance.Services;

/// <summary>
/// Fault-tolerant Redis caching &amp; device-punch deduplication helper.
/// </summary>
public sealed class AttendanceCacheHelper(IDistributedCacheService cache, ILogger<AttendanceCacheHelper> logger)
{
    public static readonly TimeSpan SummaryTtl = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan DeviceDedupeTtl = TimeSpan.FromMinutes(10);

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

    public async Task<bool> IsDevicePunchDuplicateAsync(Guid deviceId, string externalUserId, DateTimeOffset punchedAtUtc, CancellationToken ct)
    {
        long bucket = AttendanceDomainRules.ComputeDedupeBucket(punchedAtUtc);
        string key = AttendanceDomainRules.BuildDeviceDedupeKey(deviceId, externalUserId, bucket);
        var seen = await TryGetAsync<string>(key, ct);
        if (seen is not null)
        {
            return true;
        }

        await TrySetAsync(key, "1", DeviceDedupeTtl, ct);
        return false;
    }

    public Task InvalidateStudentSummaryAsync(Guid tenantId, Guid studentId, Guid? academicSessionId, CancellationToken ct) =>
        Task.WhenAll(
            TryRemoveAsync(AttendanceDomainRules.BuildSummaryCacheKey(tenantId, studentId, academicSessionId), ct),
            TryRemoveAsync(AttendanceDomainRules.BuildSummaryCacheKey(tenantId, studentId, null), ct));
}
