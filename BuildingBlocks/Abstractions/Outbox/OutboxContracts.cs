namespace EduCare.BuildingBlocks.Application.Outbox;

public sealed record OutboxEnvelope(
    Guid EventId,
    Guid? TenantId,
    Guid? BranchId,
    string EventType,
    string PayloadJson,
    string CorrelationId,
    string? TraceParent,
    DateTimeOffset OccurredAtUtc,
    string? ActorId = null);

public interface IOutboxWriter
{
    void Enqueue(OutboxEnvelope envelope);
}

public interface IOutboxMessageHandler
{
    string EventType { get; }

    Task HandleAsync(OutboxEnvelope envelope, CancellationToken cancellationToken);
}
