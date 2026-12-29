using EduCore.BuildingBlocks.Application.Outbox;
using EduCore.BuildingBlocks.Domain.Abstractions;
using Microsoft.Extensions.Logging;

namespace EduCore.HostComposition.DomainIntegrationEventHandlers;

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
