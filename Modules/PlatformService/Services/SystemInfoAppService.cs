using System.Diagnostics;

using System.Reflection;

using System.Runtime.InteropServices;

using EduCare.BuildingBlocks.Application.Caching;

using EduCare.BuildingBlocks.Application.Storage;

using EduCare.BuildingBlocks.Domain.Abstractions;

using EduCare.BuildingBlocks.Infrastructure.Caching;

using EduCare.Modules.System.Persistence;

using Microsoft.AspNetCore.Http;

using Microsoft.EntityFrameworkCore;

using Microsoft.Extensions.Configuration;

using Microsoft.Extensions.DependencyInjection;

using Microsoft.Extensions.Hosting;

using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Observability;
using EduCare.Modules.Platform.Models;



namespace EduCare.Modules.Platform.Services;



public sealed class SystemInfoAppService(IClock clock, IConfiguration configuration, FoundationDbContext dbContext, RedisOptions redisOptions, StorageOptions storageOptions, IServiceProvider serviceProvider)

{

    public async Task<ServiceOutcome> GetSystemInfoAsync(string correlationId, CancellationToken cancellationToken)

    {
        var database = await CheckDatabaseAsync(dbContext, cancellationToken);
        var redis = await CheckRedisAsync(redisOptions, serviceProvider, cancellationToken);
        var storage = CheckStorageConfig(storageOptions);

        string serviceName = configuration["EDUCARE_SERVICE_NAME"] ?? "educare-api";
        string version = VersionManifest.Current.GetHostVersion(Assembly.GetEntryAssembly()?.GetName().Name);
        string env = serviceProvider.GetRequiredService<IHostEnvironment>().EnvironmentName;

        return ServiceOutcome.Ok(new SystemInfoResponse(
            ServiceName: serviceName,
            Version: version,
            Environment: env,
            Framework: RuntimeInformation.FrameworkDescription,
            CorrelationId: correlationId,
            UtcNow: clock.UtcNow,
            Database: database,
            Redis: redis,
            Storage: storage));
    }

    public static ServiceOutcome GetVersions()
        => ServiceOutcome.Ok(VersionManifest.Current);



    private static async Task<DatabaseStatusDto> CheckDatabaseAsync(FoundationDbContext dbContext, CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var connection = dbContext.Database.GetDbConnection();
            if (connection.State != global::System.Data.ConnectionState.Open)
            {
                await connection.OpenAsync(cancellationToken);
            }

            await using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                SELECT
                    split_part(version(), ' ', 2),
                    current_user,
                    COALESCE((SELECT rolbypassrls FROM pg_roles WHERE rolname = current_user), false),
                    (SELECT count(*)::int
                       FROM information_schema.columns c
                       JOIN information_schema.tables t ON t.table_schema = c.table_schema AND t.table_name = c.table_name
                       JOIN pg_namespace pn ON pn.nspname = c.table_schema
                       JOIN pg_class pc ON pc.relnamespace = pn.oid AND pc.relname = c.table_name
                      WHERE c.table_schema = 'public' AND t.table_type = 'BASE TABLE' AND c.column_name = 'tenant_id'
                        AND pc.relrowsecurity AND pc.relforcerowsecurity),
                    (SELECT count(*)::int
                       FROM information_schema.columns c
                       JOIN information_schema.tables t ON t.table_schema = c.table_schema AND t.table_name = c.table_name
                       JOIN pg_namespace pn ON pn.nspname = c.table_schema
                       JOIN pg_class pc ON pc.relnamespace = pn.oid AND pc.relname = c.table_name
                      WHERE c.table_schema = 'public' AND t.table_type = 'BASE TABLE' AND c.column_name = 'tenant_id'
                        AND (NOT pc.relrowsecurity OR NOT pc.relforcerowsecurity));
                """;

            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            await reader.ReadAsync(cancellationToken);
            sw.Stop();

            return new DatabaseStatusDto("connected", reader.GetString(0), reader.GetString(1), reader.GetBoolean(2),
                reader.GetInt32(3), reader.GetInt32(4), Math.Round(sw.Elapsed.TotalMilliseconds, 2), null);
        }
        catch
        {
            sw.Stop();
            return new DatabaseStatusDto("unreachable", null, null, false, 0, 0, Math.Round(sw.Elapsed.TotalMilliseconds, 2), "DB_UNAVAILABLE");
        }
    }

    private static async Task<RedisStatusDto> CheckRedisAsync(RedisOptions redisOptions, IServiceProvider serviceProvider, CancellationToken cancellationToken)
    {
        if (!redisOptions.Enabled) { return new RedisStatusDto("disabled", false, null, null); }
        var cacheService = serviceProvider.GetService<IDistributedCacheService>();
        if (cacheService is null) { return new RedisStatusDto("unconfigured", true, null, "REDIS_NOT_REGISTERED"); }

        var sw = Stopwatch.StartNew();
        try
        {
            bool ok = await cacheService.PingAsync(cancellationToken);
            sw.Stop();
            return new RedisStatusDto(ok ? "connected" : "degraded", true, Math.Round(sw.Elapsed.TotalMilliseconds, 2), ok ? null : "REDIS_PING_FAILED");
        }
        catch
        {
            sw.Stop();
            return new RedisStatusDto("unreachable", true, Math.Round(sw.Elapsed.TotalMilliseconds, 2), "REDIS_UNAVAILABLE");
        }
    }

    private static StorageStatusDto CheckStorageConfig(StorageOptions storageOptions)
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(storageOptions.BucketName)) { missing.Add("Storage__BucketName"); }
        if (string.IsNullOrWhiteSpace(storageOptions.AccessKeyId)) { missing.Add("Storage__AccessKeyId"); }
        if (string.IsNullOrWhiteSpace(storageOptions.SecretAccessKey)) { missing.Add("Storage__SecretAccessKey"); }
        if (string.IsNullOrWhiteSpace(storageOptions.Region) && string.IsNullOrWhiteSpace(storageOptions.Endpoint)) { missing.Add("Storage__Region"); }

        string? endpointHost = null;
        if (!string.IsNullOrWhiteSpace(storageOptions.Endpoint) && Uri.TryCreate(storageOptions.Endpoint, UriKind.Absolute, out var uri))
        {
            endpointHost = uri.Host;
        }

        bool configured = missing.Count == 0;
        return new StorageStatusDto(configured ? "configured" : "missing_configuration", configured,
            configured ? storageOptions.BucketName : null, endpointHost,
            string.IsNullOrWhiteSpace(storageOptions.Region) ? null : storageOptions.Region, missing);
    }



}

