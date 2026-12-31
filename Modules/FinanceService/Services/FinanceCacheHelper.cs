using EduCare.BuildingBlocks.Application.Caching;
using EduCare.Modules.Finance.Domain;
using Microsoft.Extensions.Logging;

namespace EduCare.Modules.Finance.Services;

public sealed class FinanceCacheHelper(IDistributedCacheService cache, ILogger<FinanceCacheHelper> logger)
{
    public static readonly TimeSpan IdempotencyTtl = TimeSpan.FromHours(24);
    public static readonly TimeSpan WebhookDedupeTtl = TimeSpan.FromHours(48);
    public static readonly TimeSpan DashboardTtl = TimeSpan.FromMinutes(2);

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

    public Task<Guid?> TryGetIdempotentPaymentIdAsync(Guid tenantId, string key, CancellationToken ct) =>
        TryGetAsync<Guid?>(FinanceDomainRules.BuildIdempotencyCacheKey(tenantId, key), ct);

    public Task SetIdempotentPaymentIdAsync(Guid tenantId, string key, Guid paymentId, CancellationToken ct) =>
        TrySetAsync<Guid?>(FinanceDomainRules.BuildIdempotencyCacheKey(tenantId, key), paymentId, IdempotencyTtl, ct);

    public async Task<bool> IsWebhookSeenAsync(string providerEventId, CancellationToken ct)
    {
        string? seen = await TryGetAsync<string>(FinanceDomainRules.BuildWebhookCacheKey(providerEventId), ct);
        return seen is not null;
    }

    public Task MarkWebhookSeenAsync(string providerEventId, CancellationToken ct) =>
        TrySetAsync(FinanceDomainRules.BuildWebhookCacheKey(providerEventId), "1", WebhookDedupeTtl, ct);
}
