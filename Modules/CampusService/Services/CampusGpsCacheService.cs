using EduCare.BuildingBlocks.Application.Caching;
using EduCare.Modules.Campus.Domain;
using Microsoft.Extensions.Logging;

namespace EduCare.Modules.Campus.Services;

public sealed class CampusGpsCacheService(IDistributedCacheService cache, ILogger<CampusGpsCacheService> logger)
{
    public static readonly TimeSpan GpsTtl = TimeSpan.FromSeconds(CampusDomainRules.DefaultGpsTtlSeconds);

    public async Task<CachedGpsPing?> TryGetLatestPingAsync(Guid tenantId, Guid vehicleId, CancellationToken ct)
    {
        string key = CampusDomainRules.BuildGpsCacheKey(tenantId, vehicleId);
        try
        {
            return await cache.GetAsync<CachedGpsPing>(key, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Redis GPS cache read failed for {CacheKey}.", key);
            return null;
        }
    }

    public async Task TrySetLatestPingAsync(CachedGpsPing ping, CancellationToken ct)
    {
        string key = CampusDomainRules.BuildGpsCacheKey(ping.TenantId, ping.VehicleId);
        try
        {
            await cache.SetAsync(key, ping, GpsTtl, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Redis GPS cache write failed for {CacheKey}.", key);
        }
    }

    public async Task TryRemoveLatestPingAsync(Guid tenantId, Guid vehicleId, CancellationToken ct)
    {
        string key = CampusDomainRules.BuildGpsCacheKey(tenantId, vehicleId);
        try
        {
            await cache.RemoveAsync(key, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Redis GPS cache eviction failed for {CacheKey}.", key);
        }
    }
}
