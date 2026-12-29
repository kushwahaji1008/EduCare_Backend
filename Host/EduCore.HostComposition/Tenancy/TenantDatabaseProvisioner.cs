using System.Globalization;
using System.Text.RegularExpressions;
using EduCore.BuildingBlocks.Abstractions.MultiTenancy;
using EduCore.BuildingBlocks.Application.Security;
using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.BuildingBlocks.Domain.Exceptions;
using EduCore.BuildingBlocks.Infrastructure.Persistence.MultiTenancy;
using EduCore.BuildingBlocks.Persistence;
using EduCore.BuildingBlocks.Persistence.MultiTenancy;
using EduCore.Modules.Academics.Persistence;
using EduCore.Modules.Attendance.Persistence;
using EduCore.Modules.Automation.Persistence;
using EduCore.Modules.Campus.Persistence;
using EduCore.Modules.Communications.Persistence;
using EduCore.Modules.Crm.Persistence;
using EduCore.Modules.Exam.Persistence;
using EduCore.Modules.Finance.Persistence;
using EduCore.Modules.Hr.Persistence;
using EduCore.Modules.Learning.Persistence;
using EduCore.Modules.Payroll.Persistence;
using EduCore.Modules.Students.Persistence;
using EduCore.Modules.System.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace EduCore.HostComposition.Tenancy;

/// <summary>
/// Provisions, migrates, and verifies 1 physically isolated PostgreSQL database per tenant
/// (containing all 12 business module table schemas plus ENABLE + FORCE ROW LEVEL SECURITY).
/// Allowed ONLY in Docker / dedicated-DB mode (<c>Tenancy:AllowDedicatedTenantDatabases = true</c>);
/// non-Docker hosting (e.g. MonsterASP.NET) runs strictly in a single PostgreSQL database URI.
/// </summary>
public sealed partial class TenantDatabaseProvisioner(
    IConfiguration configuration,
    FoundationDbContext foundationDb,
    ISecretProtector secretProtector,
    ITenantDatabaseRouter router,
    IClock clock,
    ICurrentActor actor) : ITenantDatabaseProvisioner
{
    public bool DedicatedDatabasesAllowed { get; } = TenantDatabaseRouter.ResolveAllowDedicated(configuration);

    [GeneratedRegex(@"^educore_t_[a-z0-9_]{8,48}$", RegexOptions.Compiled)]
    private static partial Regex SafeDbNameRegex();

    [GeneratedRegex(@"^[a-zA-Z_][a-zA-Z0-9_]{0,62}$", RegexOptions.Compiled)]
    private static partial Regex SafeRoleNameRegex();

    [GeneratedRegex(@"[^a-z0-9]", RegexOptions.Compiled)]
    private static partial Regex NonAlphaNumRegex();

    private void EnsureDedicatedAllowed()
    {
        if (!DedicatedDatabasesAllowed)
        {
            throw new DomainException(
                "DEDICATED_DATABASE_DOCKER_ONLY",
                "Dedicated per-tenant databases are only enabled in Docker mode. When hosted without Docker (e.g. MonsterASP.NET), all tenants share the single configured PostgreSQL database URI protected by FORCE ROW LEVEL SECURITY.");
        }
    }

    public async Task<TenantDatabaseRouteInfo?> GetRouteAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default)
    {
        await using var tx = await BeginPlatformScopeTransactionAsync(cancellationToken);
        var route = await foundationDb.TenantDatabaseRoutes
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.TenantId == tenantId && r.Workload == TenantDatabaseConstants.PrimaryRouteKey, cancellationToken);

        return route is null ? null : ToInfo(route);
    }

    public async Task<TenantDatabaseRouteInfo> AutoProvisionTenantDatabaseAsync(
        Guid tenantId,
        string tenantSlug,
        CancellationToken cancellationToken = default)
    {
        EnsureDedicatedAllowed();

        string? clusterAdminRaw = FirstNonEmpty(
            configuration["EDUCORE_CLUSTER_ADMIN_URI"],
            configuration.GetConnectionString("ClusterAdmin"),
            configuration.GetConnectionString("Migrations"));

        if (string.IsNullOrWhiteSpace(clusterAdminRaw))
        {
            throw new ConfigurationMissingException(
                "ClusterAdminDatabase",
                "Dedicated tenant database provisioning requires 'EDUCORE_CLUSTER_ADMIN_URI' or 'ConnectionStrings__ClusterAdmin' (with CREATEDB privilege).");
        }

        string runtimeDefaultRaw = configuration.GetConnectionString("Default")
            ?? throw new ConfigurationMissingException("DefaultDatabase", "Missing required 'ConnectionStrings:Default'.");

        var adminBuilder = new NpgsqlConnectionStringBuilder(PostgresConnectionStringResolver.NormalizeToNpgsql(clusterAdminRaw))
        {
            Pooling = false,
            Timeout = 30
        };
        var runtimeTemplate = new NpgsqlConnectionStringBuilder(PostgresConnectionStringResolver.NormalizeToNpgsql(runtimeDefaultRaw));
        string appRole = runtimeTemplate.Username ?? string.Empty;
        if (!SafeRoleNameRegex().IsMatch(appRole))
        {
            throw new DomainException("INVALID_APP_ROLE", "Runtime PostgreSQL role name contains unsupported characters.");
        }

        await using (var probeConn = new NpgsqlConnection(adminBuilder.ConnectionString))
        {
            await probeConn.OpenAsync(cancellationToken);
            await using var cmd = probeConn.CreateCommand();
            cmd.CommandText = "SELECT rolsuper OR rolcreatedb FROM pg_roles WHERE rolname = current_user;";
            bool canCreateDb = Convert.ToBoolean(await cmd.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
            if (!canCreateDb)
            {
                throw new DomainException(
                    "CREATEDB_REQUIRED",
                    "The configured database user lacks CREATEDB privilege. Attach a pre-created database URI manually or grant CREATEDB.");
            }
        }

        string sanitizedSlug = NonAlphaNumRegex().Replace((tenantSlug ?? "tenant").ToLowerInvariant(), string.Empty);
        if (sanitizedSlug.Length == 0) { sanitizedSlug = "tenant"; }
        if (sanitizedSlug.Length > 20) { sanitizedSlug = sanitizedSlug[..20]; }

        string shortTenantId = tenantId.ToString("N")[..8];
        string dbName = $"educore_t_{sanitizedSlug}_{shortTenantId}";
        if (!SafeDbNameRegex().IsMatch(dbName))
        {
            throw new DomainException("INVALID_DATABASE_NAME", $"Generated database name '{dbName}' failed safety validation.");
        }

        var targetAdminBuilder = new NpgsqlConnectionStringBuilder(adminBuilder.ConnectionString)
        {
            Database = dbName,
            Pooling = false,
            Timeout = 30
        };
        var targetRuntimeBuilder = new NpgsqlConnectionStringBuilder(runtimeTemplate.ConnectionString)
        {
            Host = adminBuilder.Host,
            Port = adminBuilder.Port,
            Database = dbName,
            SslMode = adminBuilder.SslMode,
            IncludeErrorDetail = false
        };

        DateTimeOffset now = clock.UtcNow;
        Guid routeId;
        await using (var tx = await BeginPlatformScopeTransactionAsync(cancellationToken))
        {
            var route = await foundationDb.TenantDatabaseRoutes
                .FirstOrDefaultAsync(r => r.TenantId == tenantId && r.Workload == TenantDatabaseConstants.PrimaryRouteKey, cancellationToken)
                ?? new TenantDatabaseRoute
                {
                    TenantId = tenantId,
                    Workload = TenantDatabaseConstants.PrimaryRouteKey,
                    CreatedAtUtc = now
                };

            bool isNew = foundationDb.Entry(route).State == EntityState.Detached;
            route.DatabaseName = dbName;
            route.HostSummary = $"{targetRuntimeBuilder.Host}:{targetRuntimeBuilder.Port}";
            route.EncryptedConnectionString = secretProtector.Protect(targetRuntimeBuilder.ConnectionString);
            route.EncryptedMigrationsConnectionString = secretProtector.Protect(targetAdminBuilder.ConnectionString);
            route.IsolationMode = TenantDatabaseIsolationModes.Dedicated;
            route.ProvisioningMode = TenantDatabaseProvisioningModes.AutoProvisioned;
            route.Status = TenantDatabaseStatuses.Provisioning;
            route.LastErrorCode = null;
            route.UpdatedAtUtc = now;
            if (isNew) { foundationDb.TenantDatabaseRoutes.Add(route); }
            await foundationDb.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            routeId = route.Id;
        }

        try
        {
            await EnsureDatabaseExistsAsync(adminBuilder.ConnectionString, dbName, cancellationToken);
            await GrantAppRolePrivilegesAsync(targetAdminBuilder.ConnectionString, dbName, appRole, beforeMigrations: true, cancellationToken);
            string schemaVersion = await ApplyAllTenantModuleMigrationsAsync(targetAdminBuilder.ConnectionString, cancellationToken);
            await GrantAppRolePrivilegesAsync(targetAdminBuilder.ConnectionString, dbName, appRole, beforeMigrations: false, cancellationToken);

            await using var okTx = await BeginPlatformScopeTransactionAsync(cancellationToken);
            var tracked = await foundationDb.TenantDatabaseRoutes.FirstAsync(r => r.Id == routeId, cancellationToken);
            tracked.SchemaVersion = schemaVersion;
            tracked.Status = TenantDatabaseStatuses.Active;
            tracked.LastVerifiedAtUtc = clock.UtcNow;
            tracked.LastErrorCode = null;
            tracked.UpdatedAtUtc = clock.UtcNow;
            await foundationDb.SaveChangesAsync(cancellationToken);
            await okTx.CommitAsync(cancellationToken);
            router.InvalidateTenant(tenantId);
            return ToInfo(tracked);
        }
        catch (Exception ex)
        {
            await using var failTx = await BeginPlatformScopeTransactionAsync(cancellationToken);
            var tracked = await foundationDb.TenantDatabaseRoutes.FirstOrDefaultAsync(r => r.Id == routeId, cancellationToken);
            if (tracked is not null)
            {
                tracked.Status = TenantDatabaseStatuses.Failed;
                tracked.LastErrorCode = ex.GetType().Name;
                tracked.UpdatedAtUtc = clock.UtcNow;
                await foundationDb.SaveChangesAsync(cancellationToken);
                await failTx.CommitAsync(cancellationToken);
            }

            router.InvalidateTenant(tenantId);
            throw;
        }
    }

    public async Task<TenantDatabaseRouteInfo> RegisterManualTenantDatabaseAsync(
        Guid tenantId,
        ManualTenantDatabaseRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureDedicatedAllowed();

        string normalizedRuntime = PostgresConnectionStringResolver.NormalizeToNpgsql(request.ConnectionUriOrString);
        var runtimeBuilder = new NpgsqlConnectionStringBuilder(normalizedRuntime) { IncludeErrorDetail = false };
        if (string.IsNullOrWhiteSpace(runtimeBuilder.Host) || string.IsNullOrWhiteSpace(runtimeBuilder.Database))
        {
            throw new DomainException("INVALID_DATABASE_URI", "Database URI must include a host and database name.");
        }

        string? normalizedMigrations = string.IsNullOrWhiteSpace(request.MigrationsUriOrString)
            ? null
            : PostgresConnectionStringResolver.NormalizeToNpgsql(request.MigrationsUriOrString);

        var check = await InspectDatabaseSecurityAsync(runtimeBuilder.Database, runtimeBuilder.ConnectionString, cancellationToken);
        if (!check.Connected)
        {
            throw new TenantDatabaseUnavailableException("TENANT_DATABASE_CONNECTION_FAILED", check.Detail ?? "Unable to connect to the provided database URI.");
        }

        if (check.RoleIsBypassRls)
        {
            throw new DomainException("BYPASS_RLS_FORBIDDEN", "Runtime database role must NOT have BYPASSRLS or SUPERUSER privileges (SEC-TEN-002).");
        }

        string? schemaVersion = null;
        if (request.RunMigrations)
        {
            string migCs = normalizedMigrations ?? normalizedRuntime;
            schemaVersion = await ApplyAllTenantModuleMigrationsAsync(migCs, cancellationToken);
            if (!string.IsNullOrWhiteSpace(runtimeBuilder.Username) && SafeRoleNameRegex().IsMatch(runtimeBuilder.Username))
            {
                await GrantAppRolePrivilegesAsync(migCs, runtimeBuilder.Database, runtimeBuilder.Username, beforeMigrations: false, cancellationToken);
            }
        }

        DateTimeOffset now = clock.UtcNow;
        await using var tx = await BeginPlatformScopeTransactionAsync(cancellationToken);
        var route = await foundationDb.TenantDatabaseRoutes
            .FirstOrDefaultAsync(r => r.TenantId == tenantId && r.Workload == TenantDatabaseConstants.PrimaryRouteKey, cancellationToken);

        if (route is null)
        {
            route = new TenantDatabaseRoute
            {
                TenantId = tenantId,
                Workload = TenantDatabaseConstants.PrimaryRouteKey,
                CreatedAtUtc = now
            };
            foundationDb.TenantDatabaseRoutes.Add(route);
        }

        route.DatabaseName = runtimeBuilder.Database;
        route.HostSummary = $"{runtimeBuilder.Host}:{runtimeBuilder.Port}";
        route.EncryptedConnectionString = secretProtector.Protect(runtimeBuilder.ConnectionString);
        route.EncryptedMigrationsConnectionString = normalizedMigrations is null ? null : secretProtector.Protect(normalizedMigrations);
        route.IsolationMode = TenantDatabaseIsolationModes.Dedicated;
        route.ProvisioningMode = TenantDatabaseProvisioningModes.ManualUri;
        route.Status = TenantDatabaseStatuses.Active;
        route.SchemaVersion = schemaVersion ?? route.SchemaVersion;
        route.LastVerifiedAtUtc = now;
        route.LastErrorCode = null;
        route.UpdatedAtUtc = now;

        await foundationDb.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        router.InvalidateTenant(tenantId);
        return ToInfo(route);
    }

    public async Task<TenantDatabaseRouteInfo> MigrateTenantDatabaseAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default)
    {
        EnsureDedicatedAllowed();

        TenantDatabaseRoute route;
        await using (var readTx = await BeginPlatformScopeTransactionAsync(cancellationToken))
        {
            route = await foundationDb.TenantDatabaseRoutes
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.TenantId == tenantId && r.Workload == TenantDatabaseConstants.PrimaryRouteKey, cancellationToken)
                ?? throw new DomainException("TENANT_DATABASE_ROUTE_MISSING", $"No dedicated database route found for tenant '{tenantId}'.");
        }

        string migCs = route.EncryptedMigrationsConnectionString is not null
            ? secretProtector.Unprotect(route.EncryptedMigrationsConnectionString)
            : secretProtector.Unprotect(route.EncryptedConnectionString);

        string runtimeCs = secretProtector.Unprotect(route.EncryptedConnectionString);
        var runtimeBuilder = new NpgsqlConnectionStringBuilder(runtimeCs);

        string schemaVersion = await ApplyAllTenantModuleMigrationsAsync(migCs, cancellationToken);
        if (!string.IsNullOrWhiteSpace(runtimeBuilder.Username) && SafeRoleNameRegex().IsMatch(runtimeBuilder.Username))
        {
            await GrantAppRolePrivilegesAsync(migCs, route.DatabaseName, runtimeBuilder.Username, beforeMigrations: false, cancellationToken);
        }

        await using var writeTx = await BeginPlatformScopeTransactionAsync(cancellationToken);
        var tracked = await foundationDb.TenantDatabaseRoutes.FirstAsync(r => r.Id == route.Id, cancellationToken);
        tracked.SchemaVersion = schemaVersion;
        tracked.Status = TenantDatabaseStatuses.Active;
        tracked.LastVerifiedAtUtc = clock.UtcNow;
        tracked.LastErrorCode = null;
        tracked.UpdatedAtUtc = clock.UtcNow;
        await foundationDb.SaveChangesAsync(cancellationToken);
        await writeTx.CommitAsync(cancellationToken);
        router.InvalidateTenant(tenantId);
        return ToInfo(tracked);
    }

    public async Task<TenantDatabaseVerificationResult> VerifyTenantDatabaseAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default)
    {
        TenantDatabaseRoute? route = null;
        if (DedicatedDatabasesAllowed)
        {
            await using var readTx = await BeginPlatformScopeTransactionAsync(cancellationToken);
            route = await foundationDb.TenantDatabaseRoutes
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.TenantId == tenantId && r.Workload == TenantDatabaseConstants.PrimaryRouteKey, cancellationToken);
        }

        if (route is null)
        {
            string sharedCs = PostgresConnectionStringResolver.NormalizeToNpgsql(
                configuration.GetConnectionString("Default")
                ?? throw new ConfigurationMissingException("DefaultDatabase", "Missing required 'ConnectionStrings:Default'."));
            string sharedDbName = new NpgsqlConnectionStringBuilder(sharedCs).Database ?? "default";
            return await InspectDatabaseSecurityAsync(sharedDbName, sharedCs, cancellationToken);
        }

        try
        {
            string runtimeCs = PostgresConnectionStringResolver.NormalizeToNpgsql(secretProtector.Unprotect(route.EncryptedConnectionString));
            return await InspectDatabaseSecurityAsync(route.DatabaseName, runtimeCs, cancellationToken);
        }
        catch (Exception ex)
        {
            return new TenantDatabaseVerificationResult(route.DatabaseName, false, null, false, 0, 0, "DECRYPT_FAILED", ex.GetType().Name);
        }
    }

    public async Task RunFleetMigrationsAsync(CancellationToken cancellationToken = default)
    {
        if (!DedicatedDatabasesAllowed)
        {
            return;
        }

        List<TenantDatabaseRoute> activeRoutes;
        await using (var readTx = await BeginPlatformScopeTransactionAsync(cancellationToken))
        {
            activeRoutes = await foundationDb.TenantDatabaseRoutes
                .AsNoTracking()
                .Where(r => r.Workload == TenantDatabaseConstants.PrimaryRouteKey
                    && r.IsolationMode == TenantDatabaseIsolationModes.Dedicated
                    && r.Status == TenantDatabaseStatuses.Active)
                .OrderBy(r => r.TenantId)
                .ToListAsync(cancellationToken);
        }

        foreach (var route in activeRoutes)
        {
            Console.WriteLine($"Fleet migrating tenant {route.TenantId} dedicated DB ({route.DatabaseName})...");
            await MigrateTenantDatabaseAsync(route.TenantId, cancellationToken);
        }
    }

    private async Task<IDbContextTransaction> BeginPlatformScopeTransactionAsync(CancellationToken cancellationToken)
    {
        var tx = await foundationDb.Database.BeginTransactionAsync(cancellationToken);
        await foundationDb.Database.ExecuteSqlRawAsync("SELECT set_config('app.platform_scope', 'true', true);", cancellationToken);
        return tx;
    }

    private static async Task EnsureDatabaseExistsAsync(string adminConnectionString, string dbName, CancellationToken cancellationToken)
    {
        await using var conn = new NpgsqlConnection(adminConnectionString);
        await conn.OpenAsync(cancellationToken);

        await using var existsCmd = conn.CreateCommand();
        existsCmd.CommandText = "SELECT 1 FROM pg_database WHERE datname = @name;";
        existsCmd.Parameters.AddWithValue("name", dbName);
        if (await existsCmd.ExecuteScalarAsync(cancellationToken) is not null)
        {
            return;
        }

        await using var createCmd = conn.CreateCommand();
        createCmd.CommandText = $"CREATE DATABASE \"{dbName}\" ENCODING 'UTF8';";
        await createCmd.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task GrantAppRolePrivilegesAsync(string dbAdminConnectionString, string dbName, string appRole, bool beforeMigrations, CancellationToken cancellationToken)
    {
        await using var conn = new NpgsqlConnection(dbAdminConnectionString);
        await conn.OpenAsync(cancellationToken);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = beforeMigrations
            ? $"""
                GRANT CONNECT ON DATABASE "{dbName}" TO "{appRole}";
                GRANT USAGE ON SCHEMA public TO "{appRole}";
                ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO "{appRole}";
                ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT USAGE, SELECT ON SEQUENCES TO "{appRole}";
                """
            : $"""
                GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO "{appRole}";
                GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO "{appRole}";
                """;
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>
    /// Applies ALL 12 tenant business module schemas (many tables) into the tenant's ONE dedicated database.
    /// </summary>
    private async Task<string> ApplyAllTenantModuleMigrationsAsync(string migrationsCs, CancellationToken cancellationToken)
    {
        string lastVersion = "none";
        lastVersion = await MigrateDbAsync<CrmDbContext>(migrationsCs, "__ef_migrations_crm", o => new CrmDbContext(o, clock, actor), cancellationToken);
        lastVersion = await MigrateDbAsync<StudentsDbContext>(migrationsCs, "__ef_migrations_students", o => new StudentsDbContext(o, clock, actor), cancellationToken);
        lastVersion = await MigrateDbAsync<HrDbContext>(migrationsCs, "__ef_migrations_hr", o => new HrDbContext(o, clock, actor), cancellationToken);
        lastVersion = await MigrateDbAsync<AcademicsDbContext>(migrationsCs, "__ef_migrations_academics", o => new AcademicsDbContext(o, clock, actor), cancellationToken);
        lastVersion = await MigrateDbAsync<AttendanceDbContext>(migrationsCs, "__ef_migrations_attendance", o => new AttendanceDbContext(o, clock, actor), cancellationToken);
        lastVersion = await MigrateDbAsync<ExamDbContext>(migrationsCs, "__ef_migrations_exam", o => new ExamDbContext(o, clock, actor), cancellationToken);
        lastVersion = await MigrateDbAsync<LearningDbContext>(migrationsCs, "__ef_migrations_learning", o => new LearningDbContext(o, clock, actor), cancellationToken);
        lastVersion = await MigrateDbAsync<FinanceDbContext>(migrationsCs, "__ef_migrations_finance", o => new FinanceDbContext(o, clock, actor), cancellationToken);
        lastVersion = await MigrateDbAsync<PayrollDbContext>(migrationsCs, "__ef_migrations_payroll", o => new PayrollDbContext(o, clock, actor), cancellationToken);
        lastVersion = await MigrateDbAsync<CampusDbContext>(migrationsCs, "__ef_migrations_campus", o => new CampusDbContext(o, clock, actor), cancellationToken);
        lastVersion = await MigrateDbAsync<CommunicationsDbContext>(migrationsCs, "__ef_migrations_communications", o => new CommunicationsDbContext(o, clock, actor), cancellationToken);
        lastVersion = await MigrateDbAsync<AutomationDbContext>(migrationsCs, "__ef_migrations_automation", o => new AutomationDbContext(o, clock, actor), cancellationToken);
        return $"all12:{lastVersion}".Length <= 64 ? $"all12:{lastVersion}" : $"all12:{lastVersion}"[..64];
    }

    private static async Task<string> MigrateDbAsync<TDb>(
        string cs,
        string historyTable,
        Func<DbContextOptions<TDb>, TDb> factory,
        CancellationToken cancellationToken) where TDb : DbContext
    {
        var migrationBuilder = new NpgsqlConnectionStringBuilder(cs)
        {
            Pooling = false,
            Timeout = 30
        };
        var options = new DbContextOptionsBuilder<TDb>()
            .UseNpgsql(migrationBuilder.ConnectionString, n => n.MigrationsHistoryTable(historyTable, "public"))
            .UseSnakeCaseNamingConvention()
            .Options;

        await using var db = factory(options);
        await db.Database.MigrateAsync(cancellationToken);
        var applied = await db.Database.GetAppliedMigrationsAsync(cancellationToken);
        return applied.LastOrDefault() ?? "none";
    }

    private static async Task<TenantDatabaseVerificationResult> InspectDatabaseSecurityAsync(
        string databaseName,
        string runtimeConnectionString,
        CancellationToken cancellationToken)
    {
        var inspectBuilder = new NpgsqlConnectionStringBuilder(runtimeConnectionString)
        {
            Pooling = false,
            Timeout = 30
        };

        try
        {
            await using var conn = new NpgsqlConnection(inspectBuilder.ConnectionString);
            await conn.OpenAsync(cancellationToken);

            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT
                    current_user,
                    (SELECT rolbypassrls OR rolsuper FROM pg_roles WHERE rolname = current_user) AS bypass_rls,
                    (SELECT count(*)::int FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
                     WHERE n.nspname = 'public' AND c.relkind = 'r' AND c.relrowsecurity AND c.relforcerowsecurity) AS rls_count,
                    (SELECT count(*)::int FROM information_schema.columns col
                     JOIN pg_class c ON c.relname = col.table_name
                     JOIN pg_namespace n ON n.oid = c.relnamespace AND n.nspname = col.table_schema
                     WHERE col.table_schema = 'public' AND col.column_name = 'tenant_id'
                       AND c.relkind = 'r' AND (NOT c.relrowsecurity OR NOT c.relforcerowsecurity)) AS unprotected_count;
                """;

            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new TenantDatabaseVerificationResult(databaseName, false, null, false, 0, 0, "EMPTY_RESULT", "Database inspection returned no rows.");
            }

            return new TenantDatabaseVerificationResult(
                DatabaseName: databaseName,
                Connected: true,
                CurrentRole: reader.GetString(0),
                RoleIsBypassRls: reader.GetBoolean(1),
                RlsProtectedTableCount: reader.GetInt32(2),
                UnprotectedTenantTableCount: reader.GetInt32(3),
                ErrorCode: null,
                Detail: null);
        }
        catch (Exception ex)
        {
            return new TenantDatabaseVerificationResult(databaseName, false, null, false, 0, 0, "CONNECTION_FAILED", ex.GetType().Name);
        }
    }

    private static TenantDatabaseRouteInfo ToInfo(TenantDatabaseRoute r) => new(
        Id: r.Id,
        TenantId: r.TenantId,
        DatabaseName: r.DatabaseName,
        HostSummary: r.HostSummary,
        IsolationMode: r.IsolationMode,
        ProvisioningMode: r.ProvisioningMode,
        Status: r.Status,
        SchemaVersion: r.SchemaVersion,
        LastVerifiedAtUtc: r.LastVerifiedAtUtc,
        LastErrorCode: r.LastErrorCode,
        CreatedAtUtc: r.CreatedAtUtc,
        UpdatedAtUtc: r.UpdatedAtUtc);

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
}
