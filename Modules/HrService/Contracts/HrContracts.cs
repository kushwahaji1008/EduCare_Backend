namespace EduCare.Modules.Hr.Contracts;

public enum EmployeeStatus
{
    Onboarding = 1,
    Active = 2,
    OnNotice = 3,
    Separated = 4,
    OnProbation = 5,
    Suspended = 6
}

public enum EmploymentType
{
    FullTime = 1,
    PartTime = 2,
    Contract = 3,
    VisitingFaculty = 4
}

public enum LeaveStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
    Cancelled = 4
}

public sealed record TeacherDirectoryItem(Guid EmployeeId, Guid? LinkedUserId, string EmployeeCode, string FullName, string? Specializations);

public interface IEmployeeAvailabilityService
{
    Task<IReadOnlyList<TeacherDirectoryItem>> ListActiveTeachersAsync(Guid tenantId, Guid? branchId, CancellationToken ct = default);
    Task<IReadOnlySet<Guid>> GetEmployeeIdsOnApprovedLeaveAsync(Guid tenantId, DateOnly date, CancellationToken ct = default);
    Task<bool> EmployeeBelongsToTenantAsync(Guid tenantId, Guid employeeId, CancellationToken ct = default);
}

public static class HrModuleInfo
{
    public const string Name = "Hr";
    public const string TargetRelease = "R3";
}
