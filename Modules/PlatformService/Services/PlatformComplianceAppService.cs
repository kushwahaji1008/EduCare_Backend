using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EduCore.BuildingBlocks.Abstractions.Security;
using EduCore.BuildingBlocks.Application.Results;
using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.Modules.Platform.Persistence;
using EduCore.Modules.System.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace EduCore.Modules.Platform.Services;

/// <summary>
/// Strictly read-only security &amp; compliance readiness evidence service (DPDP / CERT-In 180-day
/// log readiness, RLS coverage, immutable-ledger grant checks, and SHA-256 hashed evidence export).
/// </summary>
public sealed class PlatformComplianceAppService(
    PlatformDbContext db,
    FoundationDbContext foundationDb,
    IAuthorizationPolicyContext authz,
    IAuditEventRecorder audit,
    IClock clock)
{
    private (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) Authorize(params string[] anyOfPermissions)
    {
        var session = authz.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA required", "Enroll TOTP MFA before continuing.")); }
        if (!session.IsPlatformMode) { return (null, ServiceOutcome.Fail(403, "PLATFORM_SCOPE_REQUIRED", "Platform scope required", "This endpoint requires a Platform Admin session.")); }
        if (!anyOfPermissions.Any(authz.HasPermission))
        {
            return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission ({string.Join(" or ", anyOfPermissions)})."));
        }

        return (session, null);
    }

    private async Task<object> BuildEvidencePayloadAsync(CancellationToken cancellationToken)
    {
        await using var fTx = await foundationDb.Database.BeginTransactionAsync(cancellationToken);
        long auditCount = await foundationDb.AuditLogs.AsNoTracking().LongCountAsync(cancellationToken);
        DateTimeOffset? oldestAudit = await foundationDb.AuditLogs.AsNoTracking().MinAsync(a => (DateTimeOffset?)a.OccurredAtUtc, cancellationToken);
        DateTimeOffset? newestAudit = await foundationDb.AuditLogs.AsNoTracking().MaxAsync(a => (DateTimeOffset?)a.OccurredAtUtc, cancellationToken);

        var conn = foundationDb.Database.GetDbConnection();
        if (conn.State != global::System.Data.ConnectionState.Open) { await conn.OpenAsync(cancellationToken); }
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = fTx.GetDbTransaction();
        cmd.CommandText = """
            SELECT
                current_user,
                COALESCE((SELECT rolbypassrls FROM pg_roles WHERE rolname = current_user), false),
                (SELECT count(*)::int FROM information_schema.columns c
                    JOIN information_schema.tables t ON t.table_schema = c.table_schema AND t.table_name = c.table_name
                    JOIN pg_namespace pn ON pn.nspname = c.table_schema
                    JOIN pg_class pc ON pc.relnamespace = pn.oid AND pc.relname = c.table_name
                    WHERE c.table_schema = 'public' AND t.table_type = 'BASE TABLE' AND c.column_name = 'tenant_id'
                      AND pc.relrowsecurity AND pc.relforcerowsecurity),
                (SELECT count(*)::int FROM information_schema.columns c
                    JOIN information_schema.tables t ON t.table_schema = c.table_schema AND t.table_name = c.table_name
                    JOIN pg_namespace pn ON pn.nspname = c.table_schema
                    JOIN pg_class pc ON pc.relnamespace = pn.oid AND pc.relname = c.table_name
                    WHERE c.table_schema = 'public' AND t.table_type = 'BASE TABLE' AND c.column_name = 'tenant_id'
                      AND (NOT pc.relrowsecurity OR NOT pc.relforcerowsecurity));
            """;
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        await reader.ReadAsync(cancellationToken);
        string dbRole = reader.GetString(0);
        bool roleBypassRls = reader.GetBoolean(1);
        int rlsProtectedTables = reader.GetInt32(2);
        int unprotectedTenantTables = reader.GetInt32(3);
        await reader.DisposeAsync();

        await using var pTx = await db.Database.BeginTransactionAsync(cancellationToken);
        DateTimeOffset now = clock.UtcNow;
        int activeGrants = await db.PlatformSupportAccessGrants.AsNoTracking().CountAsync(g => g.Status == "Approved" && g.ExpiresAtUtc > now, cancellationToken);
        int revokedGrants = await db.PlatformSupportAccessGrants.AsNoTracking().CountAsync(g => g.Status == "Revoked", cancellationToken);
        int totalTenants = await db.Tenants.AsNoTracking().CountAsync(cancellationToken);
        int pendingExports = await db.DataExportJobs.AsNoTracking().CountAsync(j => j.Status == "Queued", cancellationToken);

        return new
        {
            generatedAtUtc = now,
            certInRetentionTargetDays = 180,
            auditLogCount = auditCount,
            oldestAuditAtUtc = oldestAudit,
            newestAuditAtUtc = newestAudit,
            observedRetentionDays = oldestAudit.HasValue ? Math.Round((now - oldestAudit.Value).TotalDays, 2) : 0,
            databaseRole = dbRole,
            roleBypassRls,
            rlsProtectedTableCount = rlsProtectedTables,
            unprotectedTenantTableCount = unprotectedTenantTables,
            rlsCompliant = !roleBypassRls && unprotectedTenantTables == 0,
            activeSupportAccessGrants = activeGrants,
            revokedSupportAccessGrants = revokedGrants,
            totalTenants,
            pendingDataExportJobs = pendingExports
        };
    }

    public async Task<ServiceOutcome> GetReadinessAsync(CancellationToken cancellationToken)
    {
        var (_, err) = Authorize(PermissionCodes.PlatformSecurityRead, PermissionCodes.PlatformAuditExport);
        if (err is not null) { return err; }

        return ServiceOutcome.Ok(await BuildEvidencePayloadAsync(cancellationToken));
    }

    public async Task<ServiceOutcome> ExportEvidenceAsync(string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = Authorize(PermissionCodes.PlatformAuditExport);
        if (err is not null || session is null) { return err!; }

        var payload = await BuildEvidencePayloadAsync(cancellationToken);
        string canonicalJson = JsonSerializer.Serialize(payload);
        string sha256Hex = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonicalJson)));

        await audit.RecordAsync(null, null, session.UserId, "platform-admin",
            "platform.compliance_evidence_exported", "compliance_report", correlationId,
            "succeeded", sha256Hex, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new
        {
            algorithm = "SHA-256",
            integrityHashHex = sha256Hex,
            exportedByUserId = session.UserId,
            correlationId,
            evidence = payload
        });
    }
}
