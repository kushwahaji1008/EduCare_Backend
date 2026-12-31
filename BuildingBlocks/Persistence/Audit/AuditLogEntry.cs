using EduCare.BuildingBlocks.Application.Audit;
using EduCare.BuildingBlocks.Domain.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EduCare.BuildingBlocks.Infrastructure.Persistence.Audit;

/// <summary>
/// Append-only audit log entry (SEC-AUD-001, SRS §14).
/// UPDATE/DELETE/TRUNCATE privileges are explicitly revoked from educare_app at DB level.
/// </summary>
public sealed class AuditLogEntry
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid? TenantId { get; init; }
    public Guid? BranchId { get; init; }
    public Guid? ActorUserId { get; init; }
    public string ActorType { get; init; } = "system";
    public string Action { get; init; } = string.Empty;
    public string ResourceType { get; init; } = string.Empty;
    public string ResourceId { get; init; } = string.Empty;
    public string Outcome { get; init; } = string.Empty;
    public string? Reason { get; init; }
    public string CorrelationId { get; init; } = string.Empty;
    public string? IpAddressHash { get; init; }
    public string? MetadataJson { get; init; }
    public DateTimeOffset OccurredAtUtc { get; init; }
}

public sealed class AuditLogEntryConfiguration : IEntityTypeConfiguration<AuditLogEntry>
{
    public void Configure(EntityTypeBuilder<AuditLogEntry> builder)
    {
        builder.ToTable("audit_logs");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ActorType).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Action).HasMaxLength(160).IsRequired();
        builder.Property(x => x.ResourceType).HasMaxLength(120).IsRequired();
        builder.Property(x => x.ResourceId).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Outcome).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(1000);
        builder.Property(x => x.CorrelationId).HasMaxLength(128).IsRequired();
        builder.Property(x => x.IpAddressHash).HasMaxLength(128);
        builder.Property(x => x.MetadataJson).HasColumnType("jsonb");

        builder.HasIndex(x => new { x.TenantId, x.OccurredAtUtc })
            .HasDatabaseName("ix_audit_logs_tenant_occurred");

        builder.HasIndex(x => new { x.TenantId, x.ResourceType, x.ResourceId })
            .HasDatabaseName("ix_audit_logs_tenant_resource");

        builder.HasIndex(x => x.CorrelationId)
            .HasDatabaseName("ix_audit_logs_correlation");
    }
}

public sealed class EfAuditWriter<TDbContext>(TDbContext dbContext, IClock clock) : IAuditWriter
    where TDbContext : DbContext
{
    public void Record(AuditRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        var entry = new AuditLogEntry
        {
            TenantId = record.TenantId,
            BranchId = record.BranchId,
            ActorUserId = record.ActorUserId,
            ActorType = record.ActorType,
            Action = record.Action,
            ResourceType = record.ResourceType,
            ResourceId = record.ResourceId,
            Outcome = record.Outcome,
            Reason = record.Reason,
            CorrelationId = record.CorrelationId,
            IpAddressHash = record.IpAddressHash,
            MetadataJson = record.MetadataJson,
            OccurredAtUtc = clock.UtcNow
        };

        dbContext.Set<AuditLogEntry>().Add(entry);
    }
}
