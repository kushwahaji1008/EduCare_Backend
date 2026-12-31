namespace EduCare.Modules.Academics.Contracts;

public enum AcademicStructureType
{
    School = 1,
    Coaching = 2
}

public enum AcademicSessionStatus
{
    Planned = 1,
    Active = 2,
    Closed = 3
}

public enum BatchStatus
{
    Planned = 1,
    Active = 2,
    Completed = 3,
    Archived = 4
}

public enum SubjectType
{
    Core = 1,
    Elective = 2,
    Lab = 3,
    Activity = 4
}

public enum AcademicScopeType
{
    Section = 1,
    Batch = 2
}

public enum SubstituteAssignmentStatus
{
    Assigned = 1,
    Cancelled = 2
}

public sealed record AcademicScopeDescriptor(
    AcademicScopeType ScopeType,
    Guid ScopeId,
    Guid TenantId,
    Guid BranchId,
    Guid AcademicSessionId,
    string ParentName,
    string ScopeName,
    int Capacity,
    bool IsActive);

public sealed record TeacherAllocationDescriptor(
    Guid AllocationId,
    Guid TeacherEmployeeId,
    Guid? TeacherUserId,
    Guid? BranchId,
    Guid? AcademicSessionId,
    Guid? SectionId,
    Guid? BatchId,
    Guid SubjectId,
    int WeeklyPeriods,
    bool IsClassTeacher);

public interface ITeacherAssignmentChecker
{
    Task<bool> IsTeacherAssignedToGroupAsync(
        Guid tenantId,
        Guid teacherEmployeeId,
        Guid? sectionId,
        Guid? batchId,
        Guid? subjectId,
        CancellationToken ct = default);

    Task<bool> IsUserAssignedAsTeacherAsync(
        Guid tenantId,
        Guid userId,
        Guid? sectionId,
        Guid? batchId,
        CancellationToken ct = default);

    Task<bool> IsTeacherEligibleForSubjectAsync(
        Guid tenantId,
        Guid teacherEmployeeId,
        Guid? sectionId,
        Guid? batchId,
        Guid subjectId,
        CancellationToken ct = default);

    Task<IReadOnlyList<TeacherAllocationDescriptor>> GetAllocatedTeachersAsync(
        Guid tenantId,
        Guid? sectionId,
        Guid? batchId,
        Guid? subjectId,
        CancellationToken ct = default);

    Task<bool> IsTeacherAvailableAtAsync(
        Guid tenantId,
        Guid teacherEmployeeId,
        DateOnly date,
        TimeOnly startTime,
        TimeOnly endTime,
        CancellationToken ct = default);
}

public interface IAcademicStructureLookup
{
    Task<bool> IsValidSessionAsync(Guid tenantId, Guid sessionId, CancellationToken ct = default);
    Task<AcademicScopeDescriptor?> GetScopeDescriptorAsync(Guid tenantId, AcademicScopeType scopeType, Guid scopeId, CancellationToken ct = default);
    Task<bool> ValidateEnrollmentContextAsync(Guid tenantId, Guid branchId, Guid? sessionId, Guid? sectionId, Guid? batchId, CancellationToken ct = default);
    Task<(bool Reserved, string? ErrorCode, string? Message)> TryReserveBatchSeatAsync(Guid tenantId, Guid batchId, CancellationToken ct = default);
    Task ReleaseBatchSeatAsync(Guid tenantId, Guid batchId, CancellationToken ct = default);
}

public static class AcademicsModuleInfo
{
    public const string Name = "Academics";
    public const string TargetRelease = "R3";
}
