namespace EduCare.BuildingBlocks.Application.Audit;

public sealed record AuditRecord(
    Guid? TenantId,
    Guid? BranchId,
    Guid? ActorUserId,
    string ActorType,
    string Action,
    string ResourceType,
    string ResourceId,
    string Outcome,
    string? Reason,
    string CorrelationId,
    string? IpAddressHash,
    string? MetadataJson = null);

public interface IAuditWriter
{
    void Record(AuditRecord record);
}
