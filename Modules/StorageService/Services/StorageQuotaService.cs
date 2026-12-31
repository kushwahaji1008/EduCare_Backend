using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Application.Caching;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.Modules.Storage.Domain;
using EduCare.Modules.Storage.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Storage.Services;

public sealed record StorageUsageSnapshot(
    Guid TenantId,
    long UsedBytes,
    long? LimitBytes,
    int FileCount,
    long? RemainingBytes,
    double? PercentUsed);

/// <summary>
/// Concurrency-safe tenant storage quota &amp; metering service backed by PostgreSQL
/// (authoritative source of truth) and Redis cache ('tenant:{tenantId}:storage_used_bytes', 15 min TTL).
/// Limits resolve dynamically from PlatformService's IEntitlementResolver (service.core).
/// </summary>
public sealed class StorageQuotaService(
    StorageDbContext db,
    IEntitlementResolver entitlementResolver,
    IClock clock,
    IServiceProvider serviceProvider)
{
    private static readonly TimeSpan UsageCacheTtl = TimeSpan.FromMinutes(15);
    private static string UsageCacheKey(Guid tenantId) => $"tenant:{tenantId:D}:storage_used_bytes";

    public async Task<long?> GetLimitBytesAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var resolved = await entitlementResolver.ResolveAsync(tenantId, cancellationToken);
        if (resolved.UsageLimits.TryGetValue("storage_mb", out long limitMb) && limitMb > 0)
        {
            return limitMb * 1024L * 1024L;
        }

        if (resolved.Features.TryGetValue(EntitlementKeys.Core, out var core) && core.LimitValue is > 0 and var coreLimitMb)
        {
            // service.core stores student quota when set; fall back cleanly to unlimited unless storage_mb is configured.
            _ = coreLimitMb;
        }

        return null;
    }

    public async Task<StorageUsageSnapshot> GetUsageSnapshotAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        long? limitBytes = await GetLimitBytesAsync(tenantId, cancellationToken);
        var cache = serviceProvider.GetService<IDistributedCacheService>();
        long usedBytes;
        int fileCount;

        if (cache is not null)
        {
            var cached = await cache.GetAsync<long?>(UsageCacheKey(tenantId), cancellationToken);
            if (cached.HasValue)
            {
                await using var cntTx = await db.Database.BeginTransactionAsync(cancellationToken);
                var rowCount = await db.TenantStorageUsages.AsNoTracking()
                    .Where(u => u.TenantId == tenantId)
                    .Select(u => u.FileCount)
                    .FirstOrDefaultAsync(cancellationToken);
                usedBytes = Math.Max(0L, cached.Value);
                fileCount = Math.Max(0, rowCount);
                return BuildSnapshot(tenantId, usedBytes, limitBytes, fileCount);
            }
        }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var row = await db.TenantStorageUsages.AsNoTracking()
            .FirstOrDefaultAsync(u => u.TenantId == tenantId, cancellationToken);
        usedBytes = Math.Max(0L, row?.UsedBytes ?? 0L);
        fileCount = Math.Max(0, row?.FileCount ?? 0);

        if (cache is not null)
        {
            await cache.SetAsync(UsageCacheKey(tenantId), usedBytes, UsageCacheTtl, cancellationToken);
        }

        return BuildSnapshot(tenantId, usedBytes, limitBytes, fileCount);
    }

    /// <summary>
    /// Atomically reserves quota in PostgreSQL before writing the object to storage.
    /// Returns false if reserving deltaBytes would exceed the resolved plan limit.
    /// </summary>
    public async Task<bool> TryReserveAsync(Guid tenantId, long deltaBytes, CancellationToken cancellationToken)
    {
        long? limitBytes = await GetLimitBytesAsync(tenantId, cancellationToken);
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT set_config('app.tenant_id', {tenantId.ToString("D")}, true);", cancellationToken);

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO public.tenant_storage_usage (tenant_id, used_bytes, file_count, updated_at_utc)
            VALUES ({tenantId}, 0, 0, {now})
            ON CONFLICT (tenant_id) DO NOTHING;
            """,
            cancellationToken);

        int affected;
        if (limitBytes.HasValue)
        {
            affected = await db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                UPDATE public.tenant_storage_usage
                   SET used_bytes = used_bytes + {deltaBytes},
                       file_count = file_count + 1,
                       updated_at_utc = {now}
                 WHERE tenant_id = {tenantId}
                   AND used_bytes + {deltaBytes} <= {limitBytes.Value};
                """,
                cancellationToken);
        }
        else
        {
            affected = await db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                UPDATE public.tenant_storage_usage
                   SET used_bytes = used_bytes + {deltaBytes},
                       file_count = file_count + 1,
                       updated_at_utc = {now}
                 WHERE tenant_id = {tenantId};
                """,
                cancellationToken);
        }

        if (affected == 0)
        {
            await tx.RollbackAsync(cancellationToken);
            return false;
        }

        await tx.CommitAsync(cancellationToken);
        await InvalidateCacheAsync(tenantId, cancellationToken);
        return true;
    }

    public async Task ReleaseAsync(Guid tenantId, long deltaBytes, CancellationToken cancellationToken)
    {
        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT set_config('app.tenant_id', {tenantId.ToString("D")}, true);", cancellationToken);

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            UPDATE public.tenant_storage_usage
               SET used_bytes = GREATEST(0, used_bytes - {deltaBytes}),
                   file_count = GREATEST(0, file_count - 1),
                   updated_at_utc = {now}
             WHERE tenant_id = {tenantId};
            """,
            cancellationToken);

        await tx.CommitAsync(cancellationToken);
        await InvalidateCacheAsync(tenantId, cancellationToken);
    }

    public async Task ReconcileTenantAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT set_config('app.tenant_id', {tenantId.ToString("D")}, true);", cancellationToken);

        var stats = await db.StoredFiles.AsNoTracking()
            .Where(f => f.TenantId == tenantId && !f.IsDeleted)
            .GroupBy(_ => 1)
            .Select(g => new { Bytes = g.Sum(x => x.SizeBytes), Count = g.Count() })
            .FirstOrDefaultAsync(cancellationToken);

        long used = Math.Max(0L, stats?.Bytes ?? 0L);
        int count = Math.Max(0, stats?.Count ?? 0);

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO public.tenant_storage_usage (tenant_id, used_bytes, file_count, updated_at_utc)
            VALUES ({tenantId}, {used}, {count}, {now})
            ON CONFLICT (tenant_id)
            DO UPDATE SET used_bytes = EXCLUDED.used_bytes,
                          file_count = EXCLUDED.file_count,
                          updated_at_utc = EXCLUDED.updated_at_utc;
            """,
            cancellationToken);

        await tx.CommitAsync(cancellationToken);
        await InvalidateCacheAsync(tenantId, cancellationToken);
    }

    public async Task InvalidateCacheAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var cache = serviceProvider.GetService<IDistributedCacheService>();
        if (cache is not null)
        {
            await cache.RemoveAsync(UsageCacheKey(tenantId), cancellationToken);
        }
    }

    private static StorageUsageSnapshot BuildSnapshot(Guid tenantId, long usedBytes, long? limitBytes, int fileCount)
    {
        long? remaining = limitBytes.HasValue ? Math.Max(0L, limitBytes.Value - usedBytes) : null;
        double? pct = limitBytes is > 0 ? Math.Round(usedBytes * 100.0 / limitBytes.Value, 1) : null;
        return new StorageUsageSnapshot(tenantId, usedBytes, limitBytes, fileCount, remaining, pct);
    }
}
