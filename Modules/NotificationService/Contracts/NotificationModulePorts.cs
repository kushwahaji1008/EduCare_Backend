namespace EduCore.Modules.Notification.Contracts;

public sealed record PortalReadOutcome(
    int StatusCode,
    string? ErrorCode,
    string? Title,
    string? Detail,
    object? Payload);

/// <summary>
/// Port fulfilled by HostComposition/Adapters/CrossModuleAdapters.cs so NotificationService
/// serves Parent, Student, and Teacher portals without referencing sibling module projects.
/// </summary>
public interface IPortalDataPort
{
    Task<PortalReadOutcome> GetParentChildSummaryAsync(
        Guid tenantId,
        Guid? activeBranchId,
        Guid userId,
        Guid studentId,
        string correlationId,
        CancellationToken ct = default);

    Task<PortalReadOutcome> GetStudentSelfPortalAsync(
        Guid userId,
        object noticesPayload,
        CancellationToken ct = default);

    Task<PortalReadOutcome> GetTeacherSelfPortalAsync(
        Guid userId,
        CancellationToken ct = default);
}
