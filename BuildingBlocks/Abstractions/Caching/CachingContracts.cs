namespace EduCare.BuildingBlocks.Application.Caching;

public interface ITenantCacheKeyBuilder
{
    string BuildTenantKey(string scope, string key);
    string BuildPlatformKey(string scope, string key);
}

public interface IDistributedCacheService
{
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default);
    Task SetAsync<T>(string key, T value, TimeSpan absoluteExpiration, CancellationToken cancellationToken = default);
    Task RemoveAsync(string key, CancellationToken cancellationToken = default);
    Task<bool> PingAsync(CancellationToken cancellationToken = default);
}
