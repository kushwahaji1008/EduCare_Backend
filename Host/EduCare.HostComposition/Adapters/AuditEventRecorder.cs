using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Audit;
using EduCare.BuildingBlocks.Application.Outbox;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.BuildingBlocks.Infrastructure.Persistence.Audit;
using EduCare.BuildingBlocks.Infrastructure.Persistence.Outbox;
using EduCare.Modules.System.Persistence;

namespace EduCare.HostComposition.Adapters;

/// <summary>
/// Persists immutable audit_logs and optional transactional outbox messages using the
/// verified active tenant/platform scope (SEC-AUD-001, FR-IAM-009).
/// </summary>
public sealed class AuditEventRecorder(
    FoundationDbContext foundationDb,
    ScopedTenantContext tenantContext,
    IClock clock) : IAuditEventRecorder
{
    public async Task RecordAsync(
        Guid? tenantId,
        Guid? branchId,
        Guid? actorUserId,
        string actorType,
        string action,
        string resourceType,
        string resourceId,
        string outcome,
        string? reason,
        string correlationId,
        string? ipAddressHash,
        string? metadataJson = null,
        string? outboxEventType = null,
        string? outboxPayloadJson = null,
        CancellationToken cancellationToken = default)
    {
        var prev = (tenantContext.IsResolved, tenantContext.IsPlatformScope, tenantContext.TenantId, tenantContext.BranchId);
        if (tenantId.HasValue)
        {
            tenantContext.SetVerifiedTenant(tenantId.Value, branchId);
        }
        else
        {
            tenantContext.SetPlatformScope();
        }

        try
        {
            await using var tx = await foundationDb.Database.BeginTransactionAsync(cancellationToken);

            new EfAuditWriter<FoundationDbContext>(foundationDb, clock).Record(new AuditRecord(
                TenantId: tenantId,
                BranchId: branchId,
                ActorUserId: actorUserId,
                ActorType: actorType,
                Action: action,
                ResourceType: resourceType,
                ResourceId: resourceId,
                Outcome: outcome,
                Reason: reason,
                CorrelationId: correlationId,
                IpAddressHash: ipAddressHash,
                MetadataJson: metadataJson));

            if (!string.IsNullOrWhiteSpace(outboxEventType))
            {
                new EfOutboxWriter<FoundationDbContext>(foundationDb).Enqueue(new OutboxEnvelope(
                    EventId: Guid.CreateVersion7(),
                    TenantId: tenantId,
                    BranchId: branchId,
                    EventType: outboxEventType,
                    PayloadJson: string.IsNullOrWhiteSpace(outboxPayloadJson) ? "{}" : outboxPayloadJson,
                    CorrelationId: correlationId,
                    TraceParent: null,
                    OccurredAtUtc: clock.UtcNow,
                    ActorId: actorUserId?.ToString("D") ?? actorType));
            }

            await foundationDb.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        finally
        {
            if (!prev.IsResolved)
            {
                tenantContext.Clear();
            }
            else if (prev.IsPlatformScope)
            {
                tenantContext.SetPlatformScope();
            }
            else if (prev.TenantId.HasValue)
            {
                tenantContext.SetVerifiedTenant(prev.TenantId.Value, prev.BranchId);
            }
            else
            {
                tenantContext.Clear();
            }
        }
    }
}
