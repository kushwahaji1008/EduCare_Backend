using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Storage;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.BuildingBlocks.Infrastructure.Storage;
using EduCare.Modules.Platform.Persistence;
using EduCare.Modules.Storage.Domain;
using EduCare.Modules.Storage.Persistence;
using EduCare.Modules.Storage.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EduCare.HostComposition.Workers;

/// <summary>
/// Per-tenant RLS-safe background pipeline for StorageService:
/// - Malware scanning (ClamAV INSTREAM) + quarantine -> vault promotion + infected isolation
/// - Exponential-backoff retries (max 3 attempts)
/// - Periodic storage usage reconciliation against authoritative PostgreSQL rows
/// - Physical cleanup of soft-deleted objects past retention_until_utc
/// </summary>
public sealed class StoragePipelineWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<StoragePipelineWorker> logger) : BackgroundService
{
    private static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan ScanInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ReconcileInterval = TimeSpan.FromMinutes(15);
    private DateTimeOffset _lastReconcileUtc = DateTimeOffset.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { await Task.Delay(InitialDelay, stoppingToken); }
        catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunScanCycleAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "StoragePipelineWorker cycle failed.");
            }

            try { await Task.Delay(ScanInterval, stoppingToken); }
            catch (OperationCanceledException) { return; }
        }
    }

    private async Task RunScanCycleAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var platformDb = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var storageDb = scope.ServiceProvider.GetRequiredService<StorageDbContext>();
        var quotaService = scope.ServiceProvider.GetRequiredService<StorageQuotaService>();
        var objectStorage = scope.ServiceProvider.GetRequiredService<IObjectStorageService>();
        var scanner = scope.ServiceProvider.GetRequiredService<IMalwareScanner>();
        var tenantCtx = scope.ServiceProvider.GetRequiredService<ScopedTenantContext>();
        var audit = scope.ServiceProvider.GetRequiredService<IAuditEventRecorder>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();

        DateTimeOffset now = clock.UtcNow;
        bool shouldReconcile = now - _lastReconcileUtc >= ReconcileInterval;
        if (shouldReconcile) { _lastReconcileUtc = now; }

        tenantCtx.SetPlatformScope();
        List<Guid> tenantIds;
        await using (var tx = await platformDb.Database.BeginTransactionAsync(ct))
        {
            tenantIds = await platformDb.Tenants.AsNoTracking().Select(t => t.Id).ToListAsync(ct);
        }

        foreach (Guid tenantId in tenantIds)
        {
            ct.ThrowIfCancellationRequested();
            tenantCtx.SetVerifiedTenant(tenantId);

            await ProcessTenantScansAsync(storageDb, objectStorage, scanner, audit, tenantId, now, ct);

            if (shouldReconcile)
            {
                try
                {
                    await quotaService.ReconcileTenantAsync(tenantId, ct);
                    await CleanupExpiredDeletedObjectsAsync(storageDb, objectStorage, tenantId, now, ct);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Storage reconciliation/cleanup failed for tenant {TenantId}.", tenantId);
                }
            }
        }
    }

    private async Task ProcessTenantScansAsync(
        StorageDbContext db,
        IObjectStorageService objectStorage,
        IMalwareScanner scanner,
        IAuditEventRecorder audit,
        Guid tenantId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (objectStorage is not S3ObjectStorageService s3)
        {
            return;
        }

        List<StoredFile> pending;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT set_config('app.tenant_id', {tenantId.ToString("D")}, true);", ct);

            pending = await db.StoredFiles
                .Where(f => f.TenantId == tenantId
                    && !f.IsDeleted
                    && ((f.ScanStatus == FileScanStatuses.PendingScan)
                        || (f.ScanStatus == FileScanStatuses.ScanFailed
                            && f.ScanRetryCount < StorageValidationRules.MaxScanRetries
                            && (f.NextScanAttemptAtUtc == null || f.NextScanAttemptAtUtc <= now))))
                .OrderBy(f => f.CreatedAtUtc)
                .Take(10)
                .ToListAsync(ct);

            if (pending.Count == 0) { return; }

            foreach (var f in pending)
            {
                f.ScanStatus = FileScanStatuses.Scanning;
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        foreach (var file in pending)
        {
            ct.ThrowIfCancellationRequested();
            string corrId = Guid.NewGuid().ToString("N");
            try
            {
                var (stream, _, _) = await s3.GetObjectStreamAsync(tenantId, file.StorageKey, ct);
                MalwareScanResult result;
                await using (stream)
                {
                    result = await scanner.ScanAsync(stream, file.OriginalFileName, ct);
                }

                await using var tx = await db.Database.BeginTransactionAsync(ct);
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT set_config('app.tenant_id', {tenantId.ToString("D")}, true);", ct);

                var tracked = await db.StoredFiles.FirstOrDefaultAsync(f => f.TenantId == tenantId && f.Id == file.Id, ct);
                if (tracked is null) { continue; }

                tracked.ScanEngine = result.EngineName;
                tracked.ScannedAtUtc = result.ScannedAtUtc;

                if (result.Status == MalwareScanStatus.Clean)
                {
                    string vaultKey = StorageValidationRules.BuildVaultKey(tenantId, tracked.Id, tracked.CreatedAtUtc);
                    if (tracked.StorageKey.StartsWith("quarantine/", StringComparison.Ordinal))
                    {
                        await s3.PromoteQuarantineToVaultAsync(tenantId, tracked.StorageKey, vaultKey, ct);
                        tracked.StorageKey = vaultKey;
                    }

                    tracked.ScanStatus = FileScanStatuses.Clean;
                    tracked.ScanDetails = "Verified clean.";
                    tracked.NextScanAttemptAtUtc = null;
                    await db.SaveChangesAsync(ct);
                    await tx.CommitAsync(ct);
                }
                else if (result.Status == MalwareScanStatus.Infected)
                {
                    try { await s3.DeleteObjectAsync(tenantId, tracked.StorageKey, ct); }
                    catch (Exception delEx) { logger.LogWarning(delEx, "Failed deleting infected object for file {FileId}.", tracked.Id); }

                    tracked.ScanStatus = FileScanStatuses.Infected;
                    tracked.ScanDetails = "Blocked by malware scan (signature redacted for tenant view).";
                    tracked.NextScanAttemptAtUtc = null;
                    await db.SaveChangesAsync(ct);
                    await tx.CommitAsync(ct);

                    await audit.RecordAsync(tenantId, tracked.BranchId, null, "system-worker",
                        "storage.malware_detected", "stored_file", tracked.Id.ToString("D"),
                        "denied", "infected_quarantine_purged", corrId, null, cancellationToken: ct);
                }
                else
                {
                    MarkScanFailed(tracked, result.EngineName, "Malware scanner unavailable or returned inconclusive status.", now);
                    await db.SaveChangesAsync(ct);
                    await tx.CommitAsync(ct);

                    await audit.RecordAsync(tenantId, tracked.BranchId, null, "system-worker",
                        "storage.malware_scan_failed", "stored_file", tracked.Id.ToString("D"),
                        "failed", $"retry={tracked.ScanRetryCount}/{StorageValidationRules.MaxScanRetries}", corrId, null, cancellationToken: ct);
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Scan failed for file {FileId} in tenant {TenantId}.", file.Id, tenantId);
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT set_config('app.tenant_id', {tenantId.ToString("D")}, true);", ct);
                var tracked = await db.StoredFiles.FirstOrDefaultAsync(f => f.TenantId == tenantId && f.Id == file.Id, ct);
                if (tracked is not null)
                {
                    MarkScanFailed(tracked, "clamav", "Scanner connectivity error; retry scheduled.", now);
                    await db.SaveChangesAsync(ct);
                    await tx.CommitAsync(ct);
                }
            }
        }
    }

    private static void MarkScanFailed(StoredFile file, string engine, string safeMessage, DateTimeOffset now)
    {
        file.ScanRetryCount++;
        file.ScanEngine = engine;
        file.ScanStatus = FileScanStatuses.ScanFailed;
        file.ScanDetails = safeMessage;
        file.ScannedAtUtc = now;

        if (file.ScanRetryCount < StorageValidationRules.MaxScanRetries)
        {
            double backoffMinutes = Math.Pow(2, file.ScanRetryCount); // 2m, 4m
            file.NextScanAttemptAtUtc = now.AddMinutes(backoffMinutes);
        }
        else
        {
            file.NextScanAttemptAtUtc = null; // Exhausted — awaits manual admin retry
        }
    }

    private async Task CleanupExpiredDeletedObjectsAsync(
        StorageDbContext db,
        IObjectStorageService objectStorage,
        Guid tenantId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT set_config('app.tenant_id', {tenantId.ToString("D")}, true);", ct);

        var candidates = await db.StoredFiles.AsNoTracking()
            .Where(f => f.TenantId == tenantId
                && f.IsDeleted
                && (f.RetentionUntilUtc == null || f.RetentionUntilUtc <= now)
                && f.DeletedAtUtc != null
                && f.DeletedAtUtc <= now.AddDays(-7))
            .OrderBy(f => f.DeletedAtUtc)
            .Take(20)
            .Select(f => new { f.Id, f.StorageKey })
            .ToListAsync(ct);

        foreach (var item in candidates)
        {
            try
            {
                await objectStorage.DeleteObjectAsync(tenantId, item.StorageKey, ct);
            }
            catch (Exception ex)
            {
                logger.LogDebug(ex, "Skipping physical cleanup of object for file {FileId}.", item.Id);
            }
        }
    }
}
