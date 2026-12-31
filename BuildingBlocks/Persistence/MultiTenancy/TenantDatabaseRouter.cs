using System.Collections.Concurrent;
using EduCare.BuildingBlocks.Abstractions.MultiTenancy;
using EduCare.BuildingBlocks.Application.Security;
using EduCare.BuildingBlocks.Domain.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace EduCare.BuildingBlocks.Persistence.MultiTenancy;

/// <summary>
/// Thread-safe control-plane route cache mapping tenant IDs to their single decrypted
/// dedicated PostgreSQL connection string (when opted into Dedicated mode under Docker).
/// Invalidated immediately on route updates.
/// </summary>
public sealed class TenantDatabaseRouteCache
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(60);
    private readonly ConcurrentDictionary<Guid, CacheEntry> _entries = new();

    public sealed record RouteSnapshot(bool HasDedicatedRoute, string IsolationMode, string Status, string ConnectionString);
    private sealed record CacheEntry(DateTimeOffset ExpiresAtUtc, RouteSnapshot Snapshot);

    public RouteSnapshot? TryGet(Guid tenantId, DateTimeOffset nowUtc)
    {
        if (_entries.TryGetValue(tenantId, out var entry) && entry.ExpiresAtUtc > nowUtc)
        {
            return entry.Snapshot;
        }

        return null;
    }

    public void Set(Guid tenantId, RouteSnapshot snapshot, DateTimeOffset nowUtc) =>
        _entries[tenantId] = new CacheEntry(nowUtc.Add(CacheTtl), snapshot);

    public void Invalidate(Guid tenantId) => _entries.TryRemove(tenantId, out _);
}

/// <summary>
/// Scoped router used by all 12 tenant business module DbContexts.
/// - Without Docker (Tenancy:AllowDedicatedTenantDatabases = false): uses the single configured PostgreSQL URI.
/// - With Docker: if a SaaS manager provisioned 1 dedicated DB for the tenant, all 12 module DbContexts
///   route to that single isolated database (failing closed with 503 if disabled or unhealthy).
/// </summary>
public sealed class TenantDatabaseRouter(
    IConfiguration configuration,
    ITenantContext tenantContext,
    ISecretProtector secretProtector,
    IClock clock,
    TenantDatabaseRouteCache cache) : ITenantDatabaseRouter
{
    private readonly string _controlPlaneConnectionString = configuration.GetConnectionString("Default")
        ?? throw new InvalidOperationException("Missing required 'ConnectionStrings:Default'.");

    private readonly bool _allowDedicated = ResolveAllowDedicated(configuration);

    public static bool ResolveAllowDedicated(IConfiguration configuration)
    {
        if (bool.TryParse(configuration["Tenancy:AllowDedicatedTenantDatabases"], out bool explicitFlag))
        {
            return explicitFlag;
        }

        string mode = configuration[PostgresConnectionStringResolver.HostingModeEnvKey]
            ?? configuration["HostingMode"]
            ?? PostgresConnectionStringResolver.DockerMode;

        return string.Equals(mode, PostgresConnectionStringResolver.DockerMode, StringComparison.OrdinalIgnoreCase);
    }

    public string ResolveTenantConnectionString()
    {
        if (!_allowDedicated || !tenantContext.IsResolved || !tenantContext.TenantId.HasValue || tenantContext.IsPlatformScope)
        {
            return _controlPlaneConnectionString;
        }

        Guid tenantId = tenantContext.TenantId.Value;
        var snapshot = LoadRoute(tenantId);
        if (!snapshot.HasDedicatedRoute
            || string.Equals(snapshot.IsolationMode, TenantDatabaseIsolationModes.Shared, StringComparison.OrdinalIgnoreCase))
        {
            return _controlPlaneConnectionString;
        }

        if (!string.Equals(snapshot.Status, TenantDatabaseStatuses.Active, StringComparison.OrdinalIgnoreCase))
        {
            throw new TenantDatabaseUnavailableException(
                "TENANT_DATABASE_UNAVAILABLE",
                $"Dedicated database for this tenant is currently '{snapshot.Status}'.");
        }

        return snapshot.ConnectionString;
    }

    public void InvalidateTenant(Guid tenantId) => cache.Invalidate(tenantId);

    private TenantDatabaseRouteCache.RouteSnapshot LoadRoute(Guid tenantId)
    {
        var now = clock.UtcNow;
        var cached = cache.TryGet(tenantId, now);
        if (cached is not null)
        {
            return cached;
        }

        var snapshot = new TenantDatabaseRouteCache.RouteSnapshot(
            HasDedicatedRoute: false,
            IsolationMode: TenantDatabaseIsolationModes.Shared,
            Status: TenantDatabaseStatuses.Active,
            ConnectionString: string.Empty);

        using var conn = new NpgsqlConnection(_controlPlaneConnectionString);
        conn.Open();
        using var tx = conn.BeginTransaction();
        using (var setCtx = conn.CreateCommand())
        {
            setCtx.Transaction = tx;
            setCtx.CommandText = "SELECT set_config('app.tenant_id', @tenant_id, true);";
            setCtx.Parameters.AddWithValue("tenant_id", tenantId.ToString("D"));
            setCtx.ExecuteNonQuery();
        }

        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            SELECT isolation_mode, status, encrypted_connection_string
            FROM public.tenant_database_routes
            WHERE tenant_id = @tenant_id AND workload = @key
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("tenant_id", tenantId);
        cmd.Parameters.AddWithValue("key", TenantDatabaseConstants.PrimaryRouteKey);

        using var reader = cmd.ExecuteReader();
        if (reader.Read())
        {
            string isolationMode = reader.GetString(0);
            string status = reader.GetString(1);
            string encrypted = reader.GetString(2);

            string decrypted = string.Empty;
            if (string.Equals(status, TenantDatabaseStatuses.Active, StringComparison.OrdinalIgnoreCase)
                && string.Equals(isolationMode, TenantDatabaseIsolationModes.Dedicated, StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    decrypted = PostgresConnectionStringResolver.NormalizeToNpgsql(secretProtector.Unprotect(encrypted));
                }
                catch (Exception ex)
                {
                    throw new TenantDatabaseUnavailableException(
                        "TENANT_DATABASE_SECRET_INVALID",
                        $"Unable to decrypt database credentials for this tenant ({ex.GetType().Name}).");
                }
            }

            snapshot = new TenantDatabaseRouteCache.RouteSnapshot(
                HasDedicatedRoute: true,
                IsolationMode: isolationMode,
                Status: status,
                ConnectionString: decrypted);
        }

        reader.Close();
        tx.Commit();

        cache.Set(tenantId, snapshot, now);
        return snapshot;
    }
}

public static class TenantDbContextExtensions
{
    public static DbContextOptionsBuilder UseEduCareTenantDatabase(
        this DbContextOptionsBuilder options,
        IServiceProvider serviceProvider,
        string migrationsHistoryTable)
    {
        string cs = serviceProvider.GetRequiredService<ITenantDatabaseRouter>()
            .ResolveTenantConnectionString();

        return options
            .UseNpgsql(cs, npgsql =>
            {
                npgsql.MigrationsHistoryTable(migrationsHistoryTable, "public");
            })
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(serviceProvider.GetRequiredService<Infrastructure.Persistence.TenantRlsInterceptor>());
    }
}
