using System.Text.Json;
using EduCore.BuildingBlocks.Application.Caching;
using EduCore.BuildingBlocks.Domain.Exceptions;
using StackExchange.Redis;

namespace EduCore.BuildingBlocks.Infrastructure.Caching;

public sealed class RedisOptions
{
    public const string SectionName = "Redis";

    public bool Enabled { get; set; } = true;
    public string? ConnectionString { get; set; }
    public string KeyPrefix { get; set; } = "educore:";

    public void ValidateOrThrow()
    {
        if (Enabled && string.IsNullOrWhiteSpace(ConnectionString))
        {
            throw new ConfigurationMissingException(
                "Redis:ConnectionString",
                "Redis is enabled but 'Redis:ConnectionString' (env: Redis__ConnectionString) is not configured. See .env.example.");
        }
    }
}

public sealed class RedisCacheService(IConnectionMultiplexer connectionMultiplexer) : IDistributedCacheService
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var db = connectionMultiplexer.GetDatabase();
        RedisValue value = await db.StringGetAsync(key);
        if (value.IsNullOrEmpty)
        {
            return default;
        }

        return JsonSerializer.Deserialize<T>(value.ToString(), SerializerOptions);
    }

    public async Task SetAsync<T>(
        string key,
        T value,
        TimeSpan absoluteExpiration,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var db = connectionMultiplexer.GetDatabase();
        string json = JsonSerializer.Serialize(value, SerializerOptions);
        await db.StringSetAsync(key, json, absoluteExpiration);
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var db = connectionMultiplexer.GetDatabase();
        await db.KeyDeleteAsync(key);
    }

    public async Task<bool> PingAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var db = connectionMultiplexer.GetDatabase();
        var latency = await db.PingAsync();
        return latency >= TimeSpan.Zero;
    }
}
