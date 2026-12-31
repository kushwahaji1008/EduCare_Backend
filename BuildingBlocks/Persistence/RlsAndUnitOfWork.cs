using EduCare.BuildingBlocks.Domain.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace EduCare.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// Generates consistent PostgreSQL Row-Level Security (RLS) migration SQL (SEC-TEN-002).
/// Uses `NULLIF(current_setting('app.tenant_id', true), '')::uuid` instead of bare casting
/// so that an empty string left by a reset transaction variable evaluates cleanly to NULL
/// (failing closed with 0 rows / policy violation) rather than throwing a UUID parse error.
/// </summary>
public static class RlsMigrationSql
{
    public const string TenantExpression = "NULLIF(current_setting('app.tenant_id', true), '')::uuid";

    public static string EnableForceTenantRls(string tableName, string schema = "public")
    {
        ValidateIdentifier(tableName, nameof(tableName));
        ValidateIdentifier(schema, nameof(schema));

        string qualified = $"{schema}.{tableName}";
        string policyName = $"{tableName}_tenant_isolation";

        return $"""
            ALTER TABLE {qualified} ENABLE ROW LEVEL SECURITY;
            ALTER TABLE {qualified} FORCE ROW LEVEL SECURITY;
            DROP POLICY IF EXISTS {policyName} ON {qualified};
            CREATE POLICY {policyName} ON {qualified}
                AS RESTRICTIVE
                FOR ALL
                USING (tenant_id = {TenantExpression})
                WITH CHECK (tenant_id = {TenantExpression});
            CREATE POLICY {policyName}_permissive ON {qualified}
                AS PERMISSIVE
                FOR ALL
                USING (tenant_id = {TenantExpression})
                WITH CHECK (tenant_id = {TenantExpression});
            """;
    }

    public static string EnableForceTenantRlsWithNullableTenant(string tableName, string schema = "public")
    {
        ValidateIdentifier(tableName, nameof(tableName));
        ValidateIdentifier(schema, nameof(schema));

        string qualified = $"{schema}.{tableName}";
        string policyName = $"{tableName}_tenant_or_platform_scope";

        return $"""
            ALTER TABLE {qualified} ENABLE ROW LEVEL SECURITY;
            ALTER TABLE {qualified} FORCE ROW LEVEL SECURITY;
            DROP POLICY IF EXISTS {policyName} ON {qualified};
            CREATE POLICY {policyName} ON {qualified}
                FOR ALL
                USING (
                    (tenant_id IS NOT NULL AND tenant_id = {TenantExpression})
                    OR (tenant_id IS NULL AND current_setting('app.platform_scope', true) = 'true')
                )
                WITH CHECK (
                    (tenant_id IS NOT NULL AND tenant_id = {TenantExpression})
                    OR (tenant_id IS NULL AND current_setting('app.platform_scope', true) = 'true')
                );
            """;
    }

    public static string EnableForceTenantRlsForTenantsRoot(string tableName = "tenants", string schema = "public")
    {
        ValidateIdentifier(tableName, nameof(tableName));
        ValidateIdentifier(schema, nameof(schema));

        string qualified = $"{schema}.{tableName}";
        string policyName = $"{tableName}_self_or_platform";

        return $"""
            ALTER TABLE {qualified} ENABLE ROW LEVEL SECURITY;
            ALTER TABLE {qualified} FORCE ROW LEVEL SECURITY;
            DROP POLICY IF EXISTS {policyName} ON {qualified};
            CREATE POLICY {policyName} ON {qualified}
                FOR ALL
                USING (
                    id = {TenantExpression}
                    OR current_setting('app.platform_scope', true) = 'true'
                )
                WITH CHECK (
                    id = {TenantExpression}
                    OR current_setting('app.platform_scope', true) = 'true'
                );
            """;
    }

    public static string EnableForceMembershipRls(string tableName = "user_tenant_memberships", string schema = "public")
    {
        ValidateIdentifier(tableName, nameof(tableName));
        ValidateIdentifier(schema, nameof(schema));

        string qualified = $"{schema}.{tableName}";
        string policyName = $"{tableName}_tenant_or_self";

        return $"""
            ALTER TABLE {qualified} ENABLE ROW LEVEL SECURITY;
            ALTER TABLE {qualified} FORCE ROW LEVEL SECURITY;
            DROP POLICY IF EXISTS {policyName} ON {qualified};
            CREATE POLICY {policyName} ON {qualified}
                FOR ALL
                USING (
                    tenant_id = {TenantExpression}
                    OR user_id = NULLIF(current_setting('app.user_id', true), '')::uuid
                    OR current_setting('app.platform_scope', true) = 'true'
                )
                WITH CHECK (
                    tenant_id = {TenantExpression}
                    OR current_setting('app.platform_scope', true) = 'true'
                );
            """;
    }

    public static string EnableForceRolesRls(string tableName = "roles", string schema = "public")
    {
        ValidateIdentifier(tableName, nameof(tableName));
        ValidateIdentifier(schema, nameof(schema));

        string qualified = $"{schema}.{tableName}";
        string readPolicy = $"{tableName}_read_scope";
        string writePolicy = $"{tableName}_write_scope";

        return $"""
            ALTER TABLE {qualified} ENABLE ROW LEVEL SECURITY;
            ALTER TABLE {qualified} FORCE ROW LEVEL SECURITY;
            DROP POLICY IF EXISTS {readPolicy} ON {qualified};
            DROP POLICY IF EXISTS {writePolicy} ON {qualified};
            CREATE POLICY {readPolicy} ON {qualified}
                FOR SELECT
                USING (
                    tenant_id IS NULL
                    OR tenant_id = {TenantExpression}
                    OR current_setting('app.platform_scope', true) = 'true'
                );
            CREATE POLICY {writePolicy} ON {qualified}
                FOR ALL
                USING (
                    (tenant_id IS NOT NULL AND tenant_id = {TenantExpression})
                    OR current_setting('app.platform_scope', true) = 'true'
                )
                WITH CHECK (
                    (tenant_id IS NOT NULL AND tenant_id = {TenantExpression})
                    OR current_setting('app.platform_scope', true) = 'true'
                );
            """;
    }

    public static string DisableTenantRls(string tableName, string schema = "public")
    {
        ValidateIdentifier(tableName, nameof(tableName));
        ValidateIdentifier(schema, nameof(schema));

        string qualified = $"{schema}.{tableName}";
        string policyName = $"{tableName}_tenant_isolation";
        string nullablePolicy = $"{tableName}_tenant_or_platform_scope";
        string selfPolicy = $"{tableName}_self_or_platform";
        string memberPolicy = $"{tableName}_tenant_or_self";
        string readPolicy = $"{tableName}_read_scope";
        string writePolicy = $"{tableName}_write_scope";

        return $"""
            DROP POLICY IF EXISTS {policyName} ON {qualified};
            DROP POLICY IF EXISTS {policyName}_permissive ON {qualified};
            DROP POLICY IF EXISTS {nullablePolicy} ON {qualified};
            DROP POLICY IF EXISTS {selfPolicy} ON {qualified};
            DROP POLICY IF EXISTS {memberPolicy} ON {qualified};
            DROP POLICY IF EXISTS {readPolicy} ON {qualified};
            DROP POLICY IF EXISTS {writePolicy} ON {qualified};
            ALTER TABLE {qualified} NO FORCE ROW LEVEL SECURITY;
            ALTER TABLE {qualified} DISABLE ROW LEVEL SECURITY;
            """;
    }

    public static string EnforceAppendOnlyForAppRole(string tableName, string appRole = "educare_app", string schema = "public")
    {
        ValidateIdentifier(tableName, nameof(tableName));
        ValidateIdentifier(appRole, nameof(appRole));
        ValidateIdentifier(schema, nameof(schema));

        string qualified = $"{schema}.{tableName}";
        return $"""
            DO $$
            BEGIN
                IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = '{appRole}') THEN
                    REVOKE UPDATE, DELETE, TRUNCATE ON {qualified} FROM {appRole};
                    GRANT SELECT, INSERT ON {qualified} TO {appRole};
                END IF;
            END
            $$;
            """;
    }

    private static void ValidateIdentifier(string value, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value) || !value.All(ch => char.IsAsciiLetterOrDigit(ch) || ch == '_'))
        {
            throw new ArgumentException($"Invalid SQL identifier '{value}'.", paramName);
        }
    }
}

public static class TenantModelBuilderExtensions
{
    /// <summary>
    /// Registers a composite unique key `(tenant_id, id)` so dependent tables can enforce
    /// composite tenant-aware foreign keys preventing cross-tenant references (SEC-TEN-003).
    /// </summary>
    public static void ConfigureTenantCompositeKey<TEntity>(this ModelBuilder modelBuilder)
        where TEntity : class
    {
        modelBuilder.Entity<TEntity>()
            .HasAlternateKey("TenantId", "Id");
    }
}

public sealed class EduCareDbContextUnitOfWork<TDbContext>(
    TDbContext dbContext,
    ITenantContext tenantContext) : IUnitOfWork
    where TDbContext : DbContext
{
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);

    public async Task ExecuteInTenantTransactionAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken = default)
    {
        _ = tenantContext.RequireTenantId();

        var strategy = dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            await operation(cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
    }

    public async Task<TResult> ExecuteInTenantTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken = default)
    {
        _ = tenantContext.RequireTenantId();

        var strategy = dbContext.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            TResult result = await operation(cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        });
    }
}
