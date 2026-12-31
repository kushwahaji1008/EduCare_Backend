using System.Text.Json;
using EduCare.BuildingBlocks.Application.Outbox;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.Modules.Communications.Domain;
using EduCare.Modules.Communications.Persistence;
using EduCare.Modules.Crm.Contracts;
using EduCare.Modules.Finance.Domain;
using EduCare.Modules.Finance.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EduCare.HostComposition.DomainIntegrationEventHandlers;

public sealed class ExamPublishedOutboxHandler(ILogger<ExamPublishedOutboxHandler> logger) : IOutboxMessageHandler
{
    public string EventType => "learning.exam.published";

    public Task HandleAsync(OutboxEnvelope envelope, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Processed integration event {EventType} for Tenant {TenantId} Correlation {CorrelationId}",
            envelope.EventType, envelope.TenantId, envelope.CorrelationId);
        return Task.CompletedTask;
    }
}

public sealed class PaymentPostedOutboxHandler(ILogger<PaymentPostedOutboxHandler> logger) : IOutboxMessageHandler
{
    public string EventType => "finance.payment.posted";

    public Task HandleAsync(OutboxEnvelope envelope, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Processed integration event {EventType} for Tenant {TenantId} Correlation {CorrelationId}",
            envelope.EventType, envelope.TenantId, envelope.CorrelationId);
        return Task.CompletedTask;
    }
}

public sealed class NoticePublishedOutboxHandler(ILogger<NoticePublishedOutboxHandler> logger) : IOutboxMessageHandler
{
    public string EventType => "comms.notice.published";

    public Task HandleAsync(OutboxEnvelope envelope, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Processed integration event {EventType} for Tenant {TenantId} Correlation {CorrelationId}",
            envelope.EventType, envelope.TenantId, envelope.CorrelationId);
        return Task.CompletedTask;
    }
}

public sealed class WorkflowQueuedOutboxHandler(ILogger<WorkflowQueuedOutboxHandler> logger, IClock clock) : IOutboxMessageHandler
{
    public string EventType => "automation.workflow.queued";

    public Task HandleAsync(OutboxEnvelope envelope, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Queued workflow execution dispatched at {UtcNow} for Tenant {TenantId} Correlation {CorrelationId}",
            clock.UtcNow, envelope.TenantId, envelope.CorrelationId);
        return Task.CompletedTask;
    }
}

/// <summary>
/// Idempotent Outbox consumer for admissions.enrolled.v1 (AdmissionEnrolledIntegrationEvent).
/// - FinanceService: generates an initial draft fee invoice if a matching active FeeStructure exists.
/// - NotificationService: records an in-app welcome confirmation notification for the enrolling team.
/// </summary>
public sealed class AdmissionEnrolledOutboxHandler(
    FinanceDbContext financeDb,
    CommunicationsDbContext commsDb,
    ScopedTenantContext tenantContext,
    IClock clock,
    ILogger<AdmissionEnrolledOutboxHandler> logger) : IOutboxMessageHandler
{
    public string EventType => CrmModuleInfo.EnrolledEventType;

    public async Task HandleAsync(OutboxEnvelope envelope, CancellationToken cancellationToken = default)
    {
        var evt = JsonSerializer.Deserialize<AdmissionEnrolledIntegrationEvent>(envelope.PayloadJson);
        if (evt is null)
        {
            logger.LogWarning("Invalid {EventType} payload for Correlation {CorrelationId}", envelope.EventType, envelope.CorrelationId);
            return;
        }

        tenantContext.SetVerifiedTenant(evt.TenantId, evt.BranchId);

        // 1. FinanceService: idempotently create an admission invoice if an active matching FeeStructure exists.
        string invoiceNumber = $"ADM-FEE-{evt.AdmissionNumber}";
        await using (var ftx = await financeDb.Database.BeginTransactionAsync(cancellationToken))
        {
            bool exists = await financeDb.FeeInvoices.AsNoTracking()
                .AnyAsync(i => i.TenantId == evt.TenantId && i.InvoiceNumber == invoiceNumber, cancellationToken);
            if (!exists)
            {
                var matchingStructure = await financeDb.FeeStructures.AsNoTracking()
                    .Include(s => s.Items)
                    .Where(s => s.TenantId == evt.TenantId && s.IsActive
                        && ((evt.TargetClassName != null && EF.Functions.ILike(s.Name, $"%{evt.TargetClassName}%"))
                            || (evt.TargetCourseName != null && EF.Functions.ILike(s.Name, $"%{evt.TargetCourseName}%"))))
                    .OrderBy(s => s.Name)
                    .FirstOrDefaultAsync(cancellationToken);

                if (matchingStructure is not null && matchingStructure.Items.Count > 0)
                {
                    DateOnly today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
                    var inv = new FeeInvoice
                    {
                        TenantId = evt.TenantId,
                        BranchId = evt.BranchId,
                        StudentId = evt.StudentId,
                        InvoiceNumber = invoiceNumber,
                        Currency = matchingStructure.Currency,
                        IssueDate = today,
                        DueDate = today.AddDays(15),
                        CreatedAtUtc = clock.UtcNow
                    };
                    foreach (var item in matchingStructure.Items)
                    {
                        inv.Items.Add(new FeeInvoiceItem
                        {
                            TenantId = evt.TenantId,
                            FeeInvoiceId = inv.Id,
                            Description = item.Label,
                            Amount = item.Amount
                        });
                    }

                    financeDb.FeeInvoices.Add(inv);
                    await financeDb.SaveChangesAsync(cancellationToken);
                    await ftx.CommitAsync(cancellationToken);
                    logger.LogInformation("Assigned fee invoice {InvoiceNumber} from structure {StructureCode} for Student {StudentId}",
                        invoiceNumber, matchingStructure.Code, evt.StudentId);
                }
            }
        }

        // 2. NotificationService: idempotently record an in-app admission confirmation alert.
        await using (var ctx = await commsDb.Database.BeginTransactionAsync(cancellationToken))
        {
            string title = $"Admission confirmed: {evt.StudentName}";
            string body = $"Enrolled as {evt.AdmissionNumber} for session {evt.AcademicSessionName} (Application {evt.ApplicationNumber}).";
            bool dup = await commsDb.InAppNotifications.AsNoTracking()
                .AnyAsync(n => n.TenantId == evt.TenantId && n.RecipientUserId == evt.ActorUserId && n.Title == title && n.Body == body, cancellationToken);
            if (!dup)
            {
                commsDb.InAppNotifications.Add(new InAppNotification
                {
                    TenantId = evt.TenantId,
                    RecipientUserId = evt.ActorUserId,
                    Category = "Admissions",
                    Title = title,
                    Body = body,
                    IsRead = false,
                    CreatedAtUtc = clock.UtcNow
                });
                await commsDb.SaveChangesAsync(cancellationToken);
                await ctx.CommitAsync(cancellationToken);
            }
        }
    }
}
