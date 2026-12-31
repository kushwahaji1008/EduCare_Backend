using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Ports;
using EduCare.BuildingBlocks.Application.Storage;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.Modules.Analytics.Domain;
using EduCare.Modules.Automation.Contracts;
using EduCare.Modules.Automation.Persistence;
using EduCare.Modules.Communications.Domain;
using EduCare.Modules.Communications.Persistence;
using EduCare.Modules.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EduCare.HostComposition.Workers;

/// <summary>
/// RLS-safe asynchronous export &amp; scheduled report worker inside EduCare.Worker.
/// Generates CSV (formula-injection safe), OpenXML XLSX, and watermarked PDF exports,
/// uploads them via IObjectStorageService, and notifies the requester via NotificationService.
/// </summary>
public sealed class AnalyticsOperationsWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<AnalyticsOperationsWorker> logger) : BackgroundService
{
    private static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(25);
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { await Task.Delay(InitialDelay, stoppingToken); }
        catch (OperationCanceledException) { return; }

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
                logger.LogError(ex, "AnalyticsOperationsWorker cycle failed.");
            }

            try { await Task.Delay(PollInterval, stoppingToken); }
            catch (OperationCanceledException) { return; }
        }
    }

    private async Task RunCycleAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var platformDb = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var tenantCtx = scope.ServiceProvider.GetRequiredService<ScopedTenantContext>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();

        tenantCtx.SetPlatformScope();
        List<Guid> tenantIds;
        await using (var ptx = await platformDb.Database.BeginTransactionAsync(ct))
        {
            tenantIds = await platformDb.Tenants.AsNoTracking().Select(t => t.Id).ToListAsync(ct);
        }

        foreach (Guid tenantId in tenantIds)
        {
            await using var tScope = scopeFactory.CreateAsyncScope();
            tScope.ServiceProvider.GetRequiredService<ScopedTenantContext>().SetVerifiedTenant(tenantId);
            await ProcessQueuedExportsAsync(tScope.ServiceProvider, tenantId, clock.UtcNow, ct);
        }
    }

    private async Task ProcessQueuedExportsAsync(IServiceProvider sp, Guid tenantId, DateTimeOffset now, CancellationToken ct)
    {
        var db = sp.GetRequiredService<AutomationDbContext>();
        var readPort = sp.GetRequiredService<IAnalyticsReadPort>();
        var commsDb = sp.GetRequiredService<CommunicationsDbContext>();
        var objectStorage = sp.GetService<IObjectStorageService>();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var jobs = await db.ReportExportJobs
            .Where(j => j.Status == ExportJobStatus.Queued)
            .OrderBy(j => j.CreatedAtUtc)
            .Take(5)
            .ToListAsync(ct);
        if (jobs.Count == 0) { return; }

        foreach (var job in jobs)
        {
            try
            {
                var filters = JsonSerializer.Deserialize<Dictionary<string, string>>(string.IsNullOrWhiteSpace(job.FiltersJson) ? "{}" : job.FiltersJson);
                var spec = AnalyticsIntelligenceRules.FindReport(job.ReportType);
                var data = await readPort.RunReportAsync(tenantId, null, job.ReportType, filters, spec?.Columns, null, null, null, 1, AnalyticsIntelligenceRules.MaxExportRows, ct);

                (byte[] bytes, string ext, string contentType) = job.Format.ToLowerInvariant() switch
                {
                    "xlsx" => (AnalyticsIntelligenceRules.BuildXlsxBytes(data.Columns, data.Rows, job.ReportType), ".xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"),
                    "pdf" => (AnalyticsIntelligenceRules.BuildPdfBytes($"EduCare Report — {job.ReportType}", data.Columns, data.Rows, job.WatermarkText), ".pdf", "application/pdf"),
                    _ => (AnalyticsIntelligenceRules.BuildCsvBytes(data.Columns, data.Rows, job.WatermarkText), ".csv", "text/csv")
                };

                if (objectStorage is not null)
                {
                    using var ms = new MemoryStream(bytes);
                    var stored = await objectStorage.PutPrivateObjectAsync(tenantId, "analytics-exports", ext, ms, contentType, ct);
                    job.OutputObjectKey = stored.ObjectKey;
                }
                else
                {
                    job.OutputObjectKey = $"pending-storage:{job.Id:D}{ext}";
                }

                job.RowCount = data.Rows.Count;
                job.Status = ExportJobStatus.Completed;
                job.CompletedAtUtc = now;
                job.ErrorMessage = null;

                await using var ntx = await commsDb.Database.BeginTransactionAsync(ct);
                commsDb.InAppNotifications.Add(new InAppNotification
                {
                    TenantId = tenantId,
                    RecipientUserId = job.RequestedByUserId,
                    Category = "System",
                    Title = $"Report Ready: {job.ReportType} ({job.Format.ToUpperInvariant()})",
                    Body = $"Your export completed with {job.RowCount} row(s). Open Export Center to download securely.",
                    ActionUrl = "/analytics",
                    Priority = "Normal",
                    CreatedAtUtc = now
                });
                await commsDb.SaveChangesAsync(ct);
                await ntx.CommitAsync(ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                job.Status = ExportJobStatus.Failed;
                job.ErrorMessage = ex.Message.Length > 950 ? ex.Message[..950] : ex.Message;
                logger.LogWarning(ex, "Export job {JobId} failed for tenant {TenantId}.", job.Id, tenantId);
            }
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
