using EduCore.BuildingBlocks.Abstractions.MultiTenancy;
using EduCore.BuildingBlocks.Abstractions.Security;
using EduCore.BuildingBlocks.Application.Results;
using EduCore.Modules.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Modules.Platform.Services;

public sealed class PlatformTenantDatabasesAppService(
    IAuthorizationPolicyContext authz,
    ITenantDatabaseProvisioner provisioner,
    PlatformDbContext platformDb,
    IAuditEventRecorder audit)
{
    private (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) Authorize(string permissionCode)
    {
        var session = authz.CurrentSession;
        if (session is null)
        {
            return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Sign in through the Platform Admin portal."));
        }

        if (session.MfaSetupRequired)
        {
            return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA required", "Enroll TOTP MFA before managing tenant databases."));
        }

        if (!session.IsPlatformMode)
        {
            return (null, ServiceOutcome.Fail(403, "PLATFORM_SCOPE_REQUIRED", "Platform scope required", "This endpoint requires a Platform Admin session."));
        }

        if (!authz.HasPermission(permissionCode))
        {
            return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'."));
        }

        return (session, null);
    }

    private ServiceOutcome? EnsureDedicatedAllowed() =>
        provisioner.DedicatedDatabasesAllowed
            ? null
            : ServiceOutcome.Fail(
                403,
                "DEDICATED_DATABASE_DOCKER_ONLY",
                "Docker mode required",
                "Dedicated per-tenant databases are only allowed when running in Docker mode. Without Docker, all tenants run inside the single configured PostgreSQL database URI with FORCE ROW LEVEL SECURITY.");

    public async Task<ServiceOutcome> GetAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var (_, err) = Authorize(PermissionCodes.PlatformTenantsRead);
        if (err is not null) { return err; }

        var route = await provisioner.GetRouteAsync(tenantId, cancellationToken);
        return ServiceOutcome.Ok(new
        {
            tenantId,
            dedicatedDatabasesAllowed = provisioner.DedicatedDatabasesAllowed,
            isolationMode = route is not null ? TenantDatabaseIsolationModes.Dedicated : TenantDatabaseIsolationModes.Shared,
            database = route
        });
    }

    public async Task<ServiceOutcome> AutoProvisionAsync(Guid tenantId, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = Authorize(PermissionCodes.PlatformDatabasesManage);
        if (err is not null || session is null) { return err!; }

        var modeErr = EnsureDedicatedAllowed();
        if (modeErr is not null) { return modeErr; }

        EduCore.Modules.Platform.Domain.Tenant? tenant;
        await using (var tx = await platformDb.Database.BeginTransactionAsync(cancellationToken))
        {
            tenant = await platformDb.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken);
        }

        if (tenant is null)
        {
            return ServiceOutcome.Fail(404, "TENANT_NOT_FOUND", "Not found", "Tenant not found.");
        }

        var route = await provisioner.AutoProvisionTenantDatabaseAsync(tenant.Id, tenant.Slug, cancellationToken);
        await audit.RecordAsync(tenantId, null, session.UserId, "platform-admin",
            "platform.tenant_database_provisioned", "tenant_database_route", route.Id.ToString("D"),
            "succeeded", route.DatabaseName, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Created($"/api/v1/platform/tenants/{tenantId}/database", new
        {
            tenantId,
            dedicatedDatabasesAllowed = true,
            isolationMode = TenantDatabaseIsolationModes.Dedicated,
            database = route
        });
    }

    public async Task<ServiceOutcome> RegisterManualAsync(
        Guid tenantId,
        ManualTenantDatabaseRequest request,
        string correlationId,
        CancellationToken cancellationToken)
    {
        var (session, err) = Authorize(PermissionCodes.PlatformDatabasesManage);
        if (err is not null || session is null) { return err!; }

        var modeErr = EnsureDedicatedAllowed();
        if (modeErr is not null) { return modeErr; }

        bool exists;
        await using (var tx = await platformDb.Database.BeginTransactionAsync(cancellationToken))
        {
            exists = await platformDb.Tenants.AsNoTracking().AnyAsync(t => t.Id == tenantId, cancellationToken);
        }

        if (!exists)
        {
            return ServiceOutcome.Fail(404, "TENANT_NOT_FOUND", "Not found", "Tenant not found.");
        }

        var info = await provisioner.RegisterManualTenantDatabaseAsync(tenantId, request, cancellationToken);
        await audit.RecordAsync(tenantId, null, session.UserId, "platform-admin",
            "platform.tenant_database_registered", "tenant_database_route", info.Id.ToString("D"),
            "succeeded", info.DatabaseName, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new
        {
            tenantId,
            dedicatedDatabasesAllowed = true,
            isolationMode = TenantDatabaseIsolationModes.Dedicated,
            database = info
        });
    }

    public async Task<ServiceOutcome> MigrateAsync(Guid tenantId, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = Authorize(PermissionCodes.PlatformDatabasesManage);
        if (err is not null || session is null) { return err!; }

        var modeErr = EnsureDedicatedAllowed();
        if (modeErr is not null) { return modeErr; }

        var info = await provisioner.MigrateTenantDatabaseAsync(tenantId, cancellationToken);
        await audit.RecordAsync(tenantId, null, session.UserId, "platform-admin",
            "platform.tenant_database_migrated", "tenant_database_route", info.Id.ToString("D"),
            "succeeded", info.DatabaseName, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(info);
    }

    public async Task<ServiceOutcome> VerifyAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var (_, err) = Authorize(PermissionCodes.PlatformTenantsRead);
        if (err is not null) { return err; }

        var result = await provisioner.VerifyTenantDatabaseAsync(tenantId, cancellationToken);
        return ServiceOutcome.Ok(new { tenantId, result });
    }
}
