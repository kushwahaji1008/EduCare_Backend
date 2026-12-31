using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Ports;
using EduCare.BuildingBlocks.Application.Messaging;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.Modules.Communications.Contracts;
using EduCare.Modules.Communications.Domain;
using EduCare.Modules.Communications.Persistence;
using EduCare.Modules.Notification.Services;
using EduCare.Modules.Notification.SignalR;
using EduCare.Modules.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EduCare.HostComposition.Workers;

/// <summary>
/// Consolidated RLS-safe background processor for NotificationService running inside EduCare.Worker:
/// - ScheduledAnnouncementWorker: promotes due scheduled announcements to sent + fan-out
/// - NotificationDispatchWorker + FailedNotificationRetryWorker: max 3 attempts w/ exponential backoff + dead-lettering
/// - MessageCreditReconciliationWorker: periodically syncs Redis credit keys from PostgreSQL ledger
/// - DeadLetterMonitoringWorker: logs warning metrics for unresolved dead-letter entries
/// Never logs unmasked phone numbers, emails, secrets, or sensitive payloads.
/// </summary>
public sealed class NotificationOperationsWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<NotificationOperationsWorker> logger) : BackgroundService
{
    private static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan ReconcileInterval = TimeSpan.FromMinutes(10);
    private DateTimeOffset _lastReconcileUtc = DateTimeOffset.MinValue;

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
                logger.LogError(ex, "NotificationOperationsWorker cycle encountered an error.");
            }

            try { await Task.Delay(TickInterval, stoppingToken); }
            catch (OperationCanceledException) { return; }
        }
    }

    private async Task RunCycleAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var platformDb = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var tenantCtx = scope.ServiceProvider.GetRequiredService<ScopedTenantContext>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();

        DateTimeOffset now = clock.UtcNow;
        bool reconcileCredits = now - _lastReconcileUtc >= ReconcileInterval;
        if (reconcileCredits) { _lastReconcileUtc = now; }

        tenantCtx.SetPlatformScope();
        List<Guid> tenantIds;
        await using (var ptx = await platformDb.Database.BeginTransactionAsync(ct))
        {
            tenantIds = await platformDb.Tenants.AsNoTracking().Select(t => t.Id).ToListAsync(ct);
        }

        foreach (Guid tenantId in tenantIds)
        {
            await using var tScope = scopeFactory.CreateAsyncScope();
            var tCtx = tScope.ServiceProvider.GetRequiredService<ScopedTenantContext>();
            tCtx.SetVerifiedTenant(tenantId);

            await ProcessScheduledAnnouncementsAsync(tScope.ServiceProvider, tenantId, now, ct);
            await ProcessDispatchQueueAsync(tScope.ServiceProvider, tenantId, now, ct);
            if (reconcileCredits)
            {
                var credits = tScope.ServiceProvider.GetRequiredService<MessageCreditService>();
                var db = tScope.ServiceProvider.GetRequiredService<CommunicationsDbContext>();
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                await credits.ReconcileTenantAsync(tenantId, ct);
                int unresolved = await db.NotificationDeadLetters.AsNoTracking().CountAsync(d => d.ResolvedAtUtc == null, ct);
                if (unresolved > 0)
                {
                    logger.LogWarning("Tenant {TenantId} has {Count} unresolved notification dead-letter job(s).", tenantId, unresolved);
                }
            }
        }
    }

    private static async Task ProcessScheduledAnnouncementsAsync(IServiceProvider sp, Guid tenantId, DateTimeOffset now, CancellationToken ct)
    {
        var db = sp.GetRequiredService<CommunicationsDbContext>();
        var enterprise = sp.GetRequiredService<NotificationEnterpriseService>();
        var recipientPort = sp.GetRequiredService<IRecipientDirectoryPort>();
        var realtime = sp.GetRequiredService<NotificationRealtimePublisher>();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var due = await db.Announcements
            .Where(a => a.Status == "scheduled" && a.ScheduledAtUtc <= now)
            .OrderBy(a => a.ScheduledAtUtc)
            .Take(10)
            .ToListAsync(ct);
        if (due.Count == 0) { return; }

        foreach (var ann in due)
        {
            var channels = (JsonSerializer.Deserialize<List<string>>(ann.ChannelsJson) ?? ["InApp"])
                .Select(c => Enum.TryParse<NotificationChannel>(c, true, out var parsed) ? parsed : NotificationChannel.InApp)
                .Distinct()
                .ToList();
            var scopeIds = string.IsNullOrWhiteSpace(ann.TargetScopeIdsJson)
                ? []
                : JsonSerializer.Deserialize<List<string>>(ann.TargetScopeIdsJson) ?? [];
            var recipients = await recipientPort.ResolveAudienceAsync(tenantId, ann.BranchId, ann.TargetScopeType, scopeIds, ct);

            await enterprise.EnqueueAnnouncementFanOutAsync(tenantId, ann, channels, recipients, ann.CreatedByUserId, ct);
            ann.Status = "sent";
            ann.SentAtUtc = now;
            ann.EstimatedRecipients = recipients.Count;
            ann.UpdatedAtUtc = now;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        foreach (var ann in due)
        {
            await realtime.AnnouncementPublishedAsync(tenantId, ann.BranchId, new { ann.Id, ann.Title, ann.Category, ann.Priority, ann.SentAtUtc }, ct);
        }
    }

    private async Task ProcessDispatchQueueAsync(IServiceProvider sp, Guid tenantId, DateTimeOffset now, CancellationToken ct)
    {
        var db = sp.GetRequiredService<CommunicationsDbContext>();
        var credits = sp.GetRequiredService<MessageCreditService>();
        var emailSender = sp.GetRequiredService<IEmailSender>();
        var smsSender = sp.GetRequiredService<ISmsSender>();
        var waSender = sp.GetRequiredService<IWhatsAppSender>();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var jobs = await db.NotificationDispatchJobs
            .Where(j => (j.Status == "queued" || j.Status == "failed") && j.NextAttemptAtUtc <= now && j.AttemptCount < NotificationDomainRules.MaxAutoDispatchAttempts)
            .OrderBy(j => j.NextAttemptAtUtc)
            .Take(25)
            .ToListAsync(ct);
        if (jobs.Count == 0) { return; }

        foreach (var job in jobs)
        {
            if (!Enum.TryParse<NotificationChannel>(job.Channel, true, out var channel)) { continue; }
            int cost = NotificationDomainRules.ComputeCreditCost(channel);
            string refId = job.CreditReferenceId ?? $"job:{job.Id:N}";

            if (cost > 0)
            {
                var reserve = await credits.ReserveAsync(tenantId, channel, cost, refId, $"Dispatch {job.EventKey}", null, ct);
                if (!reserve.Succeeded)
                {
                    job.Status = "dead_letter";
                    job.LastError = "INSUFFICIENT_MESSAGE_CREDITS";
                    job.UpdatedAtUtc = now;
                    db.NotificationDeadLetters.Add(new NotificationDeadLetter
                    {
                        TenantId = tenantId, JobId = job.Id, EventKey = job.EventKey, Channel = job.Channel,
                        RecipientUserId = job.RecipientUserId, DestinationMasked = job.DestinationMasked,
                        AttemptCount = job.AttemptCount, ErrorSummary = "INSUFFICIENT_MESSAGE_CREDITS", CreatedAtUtc = now
                    });
                    continue;
                }
            }

            try
            {
                MessageDispatchResult res = channel switch
                {
                    NotificationChannel.Email => await emailSender.SendAsync(new EmailMessage(job.DestinationAddress, job.Subject, job.Body, job.Body, tenantId, job.Id.ToString("D")), ct),
                    NotificationChannel.Sms => await smsSender.SendAsync(new SmsMessage(job.DestinationAddress, job.Body, tenantId, job.Id.ToString("D"), job.ProviderTemplateId), ct),
                    NotificationChannel.WhatsApp => await waSender.SendAsync(new WhatsAppMessage(job.DestinationAddress, job.ProviderTemplateId ?? "general_notice", job.Locale, [job.Body], tenantId, job.Id.ToString("D")), ct),
                    _ => throw new InvalidOperationException($"Unsupported dispatch channel {job.Channel}")
                };

                job.Status = "sent";
                job.AttemptCount++;
                job.UpdatedAtUtc = now;
                db.NotificationDeliveries.Add(new NotificationDelivery
                {
                    TenantId = tenantId, NotificationId = job.NotificationId, AnnouncementId = job.AnnouncementId,
                    RecipientUserId = job.RecipientUserId, Channel = channel, Category = job.Category,
                    RecipientAddress = job.DestinationMasked, DestinationMasked = job.DestinationMasked,
                    Locale = job.Locale, Status = DeliveryStatus.Sent, ProviderName = res.ProviderName,
                    ProviderReference = res.ProviderMessageId, AttemptCount = (short)job.AttemptCount,
                    SentAtUtc = res.DispatchedAtUtc, CreatedAtUtc = now, UpdatedAtUtc = now
                });
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                job.AttemptCount++;
                job.LastError = ex.Message.Length > 480 ? ex.Message[..480] : ex.Message;
                job.UpdatedAtUtc = now;

                TimeSpan? delay = NotificationDomainRules.ComputeRetryDelay(job.AttemptCount);
                if (delay.HasValue)
                {
                    job.Status = "failed";
                    job.NextAttemptAtUtc = now.Add(delay.Value);
                }
                else
                {
                    job.Status = "dead_letter";
                    if (cost > 0)
                    {
                        await credits.RefundAsync(tenantId, channel, cost, refId, "Refund after exhausted dispatch retries", ct);
                    }
                    db.NotificationDeliveries.Add(new NotificationDelivery
                    {
                        TenantId = tenantId, NotificationId = job.NotificationId, AnnouncementId = job.AnnouncementId,
                        RecipientUserId = job.RecipientUserId, Channel = channel, Category = job.Category,
                        RecipientAddress = job.DestinationMasked, DestinationMasked = job.DestinationMasked,
                        Locale = job.Locale, Status = DeliveryStatus.Failed, AttemptCount = (short)job.AttemptCount,
                        LastError = job.LastError, CreatedAtUtc = now, UpdatedAtUtc = now
                    });
                    db.NotificationDeadLetters.Add(new NotificationDeadLetter
                    {
                        TenantId = tenantId, JobId = job.Id, EventKey = job.EventKey, Channel = job.Channel,
                        RecipientUserId = job.RecipientUserId, DestinationMasked = job.DestinationMasked,
                        AttemptCount = job.AttemptCount, ErrorSummary = job.LastError ?? "Dispatch failed", CreatedAtUtc = now
                    });
                }
                logger.LogWarning("Notification job {JobId} ({Channel}) failed attempt {Attempt}/{Max}.", job.Id, job.Channel, job.AttemptCount, NotificationDomainRules.MaxAutoDispatchAttempts);
            }
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
