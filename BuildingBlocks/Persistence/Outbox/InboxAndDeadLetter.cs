using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EduCore.BuildingBlocks.Infrastructure.Persistence.Outbox;

/// <summary>
/// Durable idempotent Inbox record preventing duplicate processing of integration events (SRS §14).
/// </summary>
public sealed class InboxMessage
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid? TenantId { get; init; }
    public string MessageKey { get; init; } = string.Empty;
    public string ConsumerName { get; init; } = string.Empty;
    public string EventType { get; init; } = string.Empty;
    public DateTimeOffset ProcessedAtUtc { get; init; }
}

/// <summary>
/// Permanently failed integration/background message retained for operator inspection and replay.
/// </summary>
public sealed class DeadLetterMessage
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid? TenantId { get; init; }
    public Guid OriginalOutboxMessageId { get; init; }
    public string EventType { get; init; } = string.Empty;
    public string PayloadJson { get; init; } = "{}";
    public string CorrelationId { get; init; } = string.Empty;
    public int AttemptCount { get; init; }
    public string LastError { get; init; } = string.Empty;
    public DateTimeOffset DeadLetteredAtUtc { get; init; }
    public bool IsReplayed { get; set; }
}

public sealed class InboxMessageConfiguration : IEntityTypeConfiguration<InboxMessage>
{
    public void Configure(EntityTypeBuilder<InboxMessage> builder)
    {
        builder.ToTable("inbox_messages");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.MessageKey).HasMaxLength(160).IsRequired();
        builder.Property(x => x.ConsumerName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.EventType).HasMaxLength(200).IsRequired();
        builder.HasIndex(x => new { x.ConsumerName, x.MessageKey }).IsUnique().HasDatabaseName("ux_inbox_consumer_message");
    }
}

public sealed class DeadLetterMessageConfiguration : IEntityTypeConfiguration<DeadLetterMessage>
{
    public void Configure(EntityTypeBuilder<DeadLetterMessage> builder)
    {
        builder.ToTable("dead_letter_messages");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EventType).HasMaxLength(200).IsRequired();
        builder.Property(x => x.PayloadJson).HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.CorrelationId).HasMaxLength(128).IsRequired();
        builder.Property(x => x.LastError).HasMaxLength(2000).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.DeadLetteredAtUtc }).HasDatabaseName("ix_dead_letter_tenant_time");
    }
}
