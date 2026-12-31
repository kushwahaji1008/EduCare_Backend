using System.Text;
using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Storage;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.Modules.Platform.Contracts;
using EduCare.Modules.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EduCare.HostComposition.Workers;

/// <summary>
/// Periodic background worker enforcing tenant lifecycle hygiene per-tenant under FORCE RLS:
/// 1. Transitions expired grace-period subscriptions/tenants to Suspended and invalidates Redis.
/// 2. Purges expired tenant_feature_overrides and invalidates Redis.
/// 3. Marks expired Approved support-access grants as Expired.
/// 4. Executes queued governed tenant data export jobs via real IObjectStorageService (no fakes).
/// </summary>
public sealed class PlatformLifecycleWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<PlatformLifecycleWorker> logger) : BackgroundService
{
    private static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(InitialDelay, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunCycleAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "PlatformLifecycleWorker cycle failed.");
            }

            try
            {
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task RunCycleAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var tenantCtx = scope.ServiceProvider.GetRequiredService<ScopedTenantContext>();
        var entitlements = scope.ServiceProvider.GetRequiredService<IEntitlementResolver>();
        var audit = scope.ServiceProvider.GetRequiredService<IAuditEventRecorder>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();
        var storage = scope.ServiceProvider.GetService<IObjectStorageService>();
        DateTimeOffset now = clock.UtcNow;

        List<(Guid Id, TenantStatus Status)> tenants;
        tenantCtx.SetPlatformScope();
        await using (var listTx = await db.Database.BeginTransactionAsync(ct))
        {
            var raw = await db.Tenants.AsNoTracking()
                .Where(t => t.Status != TenantStatus.Closed)
                .Select(t => new { t.Id, t.Status })
                .ToListAsync(ct);
            tenants = raw.Select(x => (x.Id, x.Status)).ToList();
        }

        foreach (var (tenantId, _) in tenants)
        {
            ct.ThrowIfCancellationRequested();
            tenantCtx.SetVerifiedTenant(tenantId);
            bool invalidateCache = false;
            bool suspendedNow = false;

            await using (var tx = await db.Database.BeginTransactionAsync(ct))
            {
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT set_config('app.tenant_id', {tenantId.ToString("D")}, true), set_config('app.platform_scope', 'false', true);", ct);

                // 1. Grace-period expiry -> Suspended
                var expiredGrace = await db.TenantSubscriptions
                    .Where(s => s.TenantId == tenantId
                        && s.Status == SubscriptionStatus.GracePeriod
                        && s.GracePeriodEndsAtUtc != null
                        && s.GracePeriodEndsAtUtc <= now)
                    .ToListAsync(ct);

                if (expiredGrace.Count > 0)
                {
                    foreach (var sub in expiredGrace)
                    {
                        sub.Status = SubscriptionStatus.Suspended;
                        sub.UpdatedAtUtc = now;
                    }

                    var tenant = await db.Tenants.FirstOrDefaultAsync(t => t.Id == tenantId, ct);
                    if (tenant is not null && tenant.Status == TenantStatus.GracePeriod)
                    {
                        tenant.Status = TenantStatus.Suspended;
                        tenant.UpdatedAtUtc = now;
                        suspendedNow = true;
                    }

                    invalidateCache = true;
                }

                // 2. Expired feature overrides cleanup
                var expiredOverrides = await db.TenantFeatureOverrides
                    .Where(o => o.TenantId == tenantId && o.ExpiresAtUtc != null && o.ExpiresAtUtc <= now)
                    .ToListAsync(ct);
                if (expiredOverrides.Count > 0)
                {
                    db.TenantFeatureOverrides.RemoveRange(expiredOverrides);
                    invalidateCache = true;
                }

                // 3. Expired Approved support-access grants
                var expiredGrants = await db.PlatformSupportAccessGrants
                    .Where(g => g.TenantId == tenantId && g.Status == "Approved" && g.ExpiresAtUtc != null && g.ExpiresAtUtc <= now)
                    .ToListAsync(ct);
                foreach (var grant in expiredGrants)
                {
                    grant.Status = "Expired";
                }

                // 4. Queued governed tenant export jobs
                var queuedExports = await db.DataExportJobs
                    .Where(j => j.TenantId == tenantId && j.Status == "Queued")
                    .OrderBy(j => j.RequestedAtUtc)
                    .Take(5)
                    .ToListAsync(ct);

                if (queuedExports.Count > 0 && storage is not null)
                {
                    var tenantSnap = await db.Tenants.AsNoTracking().Include(t => t.Settings)
                        .FirstOrDefaultAsync(t => t.Id == tenantId, ct);
                    var branchesSnap = await db.Branches.AsNoTracking().Where(b => b.TenantId == tenantId).ToListAsync(ct);
                    var holidaysSnap = await db.InstitutionHolidays.AsNoTracking().Where(h => h.TenantId == tenantId).ToListAsync(ct);
                    var domainsSnap = await db.TenantDomains.AsNoTracking()
                        .Where(d => d.TenantId == tenantId)
                        .Select(d => new { d.Id, d.Hostname, d.Status, d.IsPrimary, d.VerifiedAtUtc })
                        .ToListAsync(ct);
                    var usageSnap = await db.TenantUsages.AsNoTracking().Where(u => u.TenantId == tenantId).ToListAsync(ct);

                    string payloadJson = JsonSerializer.Serialize(new
                    {
                        exportedAtUtc = now,
                        tenant = tenantSnap is null ? null : new
                        {
                            tenantSnap.Id,
                            tenantSnap.Slug,
                            tenantSnap.Name,
                            institutionType = tenantSnap.InstitutionType.ToString(),
                            status = tenantSnap.Status.ToString(),
                            tenantSnap.DefaultTimezone,
                            tenantSnap.DefaultCurrency,
                            tenantSnap.Locale,
                            settings = tenantSnap.Settings
                        },
                        branches = branchesSnap,
                        holidays = holidaysSnap,
                        domains = domainsSnap,
                        usage = usageSnap
                    });

                    foreach (var job in queuedExports)
                    {
                        try
                        {
                            await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(payloadJson));
                            var stored = await storage.PutPrivateObjectAsync(
                                tenantId, "tenant-exports", ".json", stream, "application/json", ct);
                            job.Status = "Completed";
                            job.StorageObjectKey = stored.ObjectKey;
                            job.CompletedAtUtc = clock.UtcNow;
                            job.ErrorMessage = null;
                        }
                        catch (Exception ex)
                        {
                            job.Status = "Failed";
                            job.ErrorMessage = ex.Message.Length > 950 ? ex.Message[..950] : ex.Message;
                            job.CompletedAtUtc = clock.UtcNow;
                            logger.LogWarning(ex, "Tenant export job {JobId} failed for tenant {TenantId}.", job.Id, tenantId);
                        }
                    }
                }

                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }

            if (invalidateCache)
            {
                await entitlements.InvalidateTenantAsync(tenantId, ct);
            }

            if (suspendedNow)
            {
                await audit.RecordAsync(
                    tenantId, null, null, "system-worker",
                    "platform.tenant_grace_expired_suspended", "tenant", tenantId.ToString("D"),
                    "succeeded", "Grace period elapsed", Guid.NewGuid().ToString("N"), null,
                    cancellationToken: ct);
                logger.LogInformation("Suspended tenant {TenantId} after grace period expiration.", tenantId);
            }
        }
    }
}
