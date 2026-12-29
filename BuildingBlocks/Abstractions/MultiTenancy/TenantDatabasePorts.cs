namespace EduCore.BuildingBlocks.Abstractions.MultiTenancy;

/// <summary>
/// Per-tenant database isolation model:
/// - Non-Docker hosting (e.g. MonsterASP.NET): single shared PostgreSQL URI with FORCE ROW LEVEL SECURITY.
/// - Docker hosting: SaaS-level managers may opt any individual tenant into 1 dedicated PostgreSQL
///   database containing all 12 business module table schemas (plus FORCE ROW LEVEL SECURITY defense-in-depth).
/// </summary>
public static class TenantDatabaseConstants
{
    public const string PrimaryRouteKey = "Primary";
}

public static class TenantDatabaseIsolationModes
{
    public const string Shared = "Shared";
    public const string Dedicated = "Dedicated";
}

public static class TenantDatabaseProvisioningModes
{
    public const string AutoProvisioned = "AutoProvisioned";
    public const string ManualUri = "ManualUri";
}

public static class TenantDatabaseStatuses
{
    public const string Pending = "Pending";
    public const string Provisioning = "Provisioning";
    public const string Active = "Active";
    public const string Failed = "Failed";
    public const string Disabled = "Disabled";
}

public sealed record TenantDatabaseRouteInfo(
    Guid Id,
    Guid TenantId,
    string DatabaseName,
    string HostSummary,
    string IsolationMode,
    string ProvisioningMode,
    string Status,
    string? SchemaVersion,
    DateTimeOffset? LastVerifiedAtUtc,
    string? LastErrorCode,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record ManualTenantDatabaseRequest(
    string ConnectionUriOrString,
    string? MigrationsUriOrString = null,
    bool RunMigrations = true);

public sealed record TenantDatabaseVerificationResult(
    string DatabaseName,
    bool Connected,
    string? CurrentRole,
    bool RoleIsBypassRls,
    int RlsProtectedTableCount,
    int UnprotectedTenantTableCount,
    string? ErrorCode,
    string? Detail);

/// <summary>
/// Resolves the physical PostgreSQL connection string for the active tenant.
/// In non-Docker mode (single DB URI), always returns the primary PostgreSQL database.
/// In Docker mode, routes dedicated tenants to their single isolated DB and fails closed
/// if that route is disabled or failed (never falls back to the shared DB).
/// </summary>
public interface ITenantDatabaseRouter
{
    string ResolveTenantConnectionString();
    void InvalidateTenant(Guid tenantId);
}

public interface ITenantDatabaseProvisioner
{
    bool DedicatedDatabasesAllowed { get; }

    Task<TenantDatabaseRouteInfo?> GetRouteAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default);

    Task<TenantDatabaseRouteInfo> AutoProvisionTenantDatabaseAsync(
        Guid tenantId,
        string tenantSlug,
        CancellationToken cancellationToken = default);

    Task<TenantDatabaseRouteInfo> RegisterManualTenantDatabaseAsync(
        Guid tenantId,
        ManualTenantDatabaseRequest request,
        CancellationToken cancellationToken = default);

    Task<TenantDatabaseRouteInfo> MigrateTenantDatabaseAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default);

    Task<TenantDatabaseVerificationResult> VerifyTenantDatabaseAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default);

    Task RunFleetMigrationsAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Thrown when a tenant's dedicated database route is unavailable, disabled, or failed.
/// Prevents silent fallback to a shared database.
/// </summary>
public sealed class TenantDatabaseUnavailableException(string errorCode, string message)
    : Exception(message)
{
    public string ErrorCode { get; } = errorCode;
}
