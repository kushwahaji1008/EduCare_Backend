using EduCore.BuildingBlocks.Application.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EduCore.BuildingBlocks.Infrastructure.Persistence.Outbox;

public enum OutboxMessageStatus
{
    Pending = 0,
    Processing = 1,
    Processed = 2,
    DeadLetter = 3
}

public sealed class OutboxMessage
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid? TenantId { get; init; }
    public Guid? BranchId { get; init; }
    public string EventType { get; init; } = string.Empty;
    public string PayloadJson { get; init; } = "{}";
    public string CorrelationId { get; init; } = string.Empty;
    public string? TraceParent { get; init; }
    public string? ActorId { get; init; }
    public DateTimeOffset OccurredAtUtc { get; init; }
    public DateTimeOffset NextAttemptAtUtc { get; set; }
    public DateTimeOffset? ProcessedAtUtc { get; set; }
    public OutboxMessageStatus Status { get; set; } = OutboxMessageStatus.Pending;
    public int AttemptCount { get; set; }
    public string? LastError { get; set; }

    public OutboxEnvelope ToEnvelope() =>
        new(Id, TenantId, BranchId, EventType, PayloadJson, CorrelationId, TraceParent, OccurredAtUtc, ActorId);
}

public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("outbox_messages");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.EventType).HasMaxLength(200).IsRequired();
        builder.Property(x => x.PayloadJson).HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.CorrelationId).HasMaxLength(128).IsRequired();
        builder.Property(x => x.TraceParent).HasMaxLength(128);
        builder.Property(x => x.ActorId).HasMaxLength(128);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.LastError).HasMaxLength(2000);

        builder.HasIndex(x => new { x.Status, x.NextAttemptAtUtc })
            .HasDatabaseName("ix_outbox_messages_dispatch_queue");

        builder.HasIndex(x => new { x.TenantId, x.OccurredAtUtc })
            .HasDatabaseName("ix_outbox_messages_tenant_occurred");
    }
}

public sealed class EfOutboxWriter<TDbContext>(TDbContext dbContext) : IOutboxWriter
    where TDbContext : DbContext
{
    public void Enqueue(OutboxEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        if (string.IsNullOrWhiteSpace(envelope.EventType))
        {
            throw new ArgumentException("Outbox EventType cannot be empty.", nameof(envelope));
        }

        if (string.IsNullOrWhiteSpace(envelope.CorrelationId))
        {
            throw new ArgumentException("Outbox CorrelationId cannot be empty.", nameof(envelope));
        }

        var message = new OutboxMessage
        {
            Id = envelope.EventId == Guid.Empty ? Guid.CreateVersion7() : envelope.EventId,
            TenantId = envelope.TenantId,
            BranchId = envelope.BranchId,
            EventType = envelope.EventType.Trim(),
            PayloadJson = string.IsNullOrWhiteSpace(envelope.PayloadJson) ? "{}" : envelope.PayloadJson,
            CorrelationId = envelope.CorrelationId.Trim(),
            TraceParent = envelope.TraceParent,
            ActorId = envelope.ActorId,
            OccurredAtUtc = envelope.OccurredAtUtc.ToUniversalTime(),
            NextAttemptAtUtc = envelope.OccurredAtUtc.ToUniversalTime(),
            Status = OutboxMessageStatus.Pending
        };

        dbContext.Set<OutboxMessage>().Add(message);
    }
}
