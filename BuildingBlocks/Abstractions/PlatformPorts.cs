namespace EduCore.BuildingBlocks.Abstractions.Ports;

public sealed record TeacherDirectoryPortItem(
    Guid EmployeeId,
    Guid? LinkedUserId,
    string EmployeeCode,
    string FullName,
    string? Specializations);

public sealed record TenantBranchPortDto(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    bool IsPrimary,
    bool IsActive,
    string TimezoneId);

public sealed record TenantSummaryPortDto(
    Guid Id,
    string Slug,
    string Name,
    int InstitutionType,
    int Status,
    string DefaultTimezone,
    string DefaultCurrency,
    IReadOnlyList<TenantBranchPortDto> Branches);

public sealed record RegisteredTenantPortResult(
    Guid TenantId,
    string Slug,
    string Name,
    Guid PrimaryBranchId,
    string PrimaryBranchName,
    string DefaultTimezone,
    string PlanCode);

public sealed record InvitationAcceptancePortInfo(
    Guid InvitationId,
    Guid TenantId,
    Guid? BranchId,
    string Email,
    string RoleCode);

public sealed record EnrollApplicantPortRequest(
    Guid TenantId,
    Guid BranchId,
    Guid AdmissionId,
    string AdmissionNumber,
    string FirstName,
    string LastName,
    DateOnly? DateOfBirth,
    string? Gender,
    string? StudentEmail,
    string? StudentPhone,
    string AcademicSessionName,
    string? ClassName,
    string? SectionName,
    string? CourseName,
    string? BatchName,
    string PrimaryGuardianName,
    int PrimaryGuardianRelationship,
    string PrimaryGuardianPhone,
    string? PrimaryGuardianEmail,
    Guid? PrimaryGuardianLinkedUserId,
    Guid ActorUserId);

public sealed record EnrolledStudentPortResult(
    Guid StudentId,
    string AdmissionNumber,
    Guid GuardianId,
    Guid EnrollmentId);

/// <summary>Cross-module port exposing Platform provisioning/lookup without module-to-module references.</summary>
public interface IPlatformTenantPort
{
    Task<RegisteredTenantPortResult> ProvisionTenantAsync(
        string institutionName,
        string slug,
        int institutionType,
        string contactEmail,
        string primaryBranchName,
        string timezoneId,
        string currency,
        string planCode,
        Guid ownerUserId,
        CancellationToken ct = default);

    Task<TenantSummaryPortDto?> ResolveTenantBySlugAsync(string slug, CancellationToken ct = default);
    Task<IReadOnlyDictionary<Guid, TenantSummaryPortDto>> GetTenantSummariesAsync(IReadOnlyCollection<Guid> tenantIds, CancellationToken ct = default);
    Task<bool> BranchBelongsToTenantAsync(Guid tenantId, Guid branchId, CancellationToken ct = default);
    Task<InvitationAcceptancePortInfo?> ValidateInvitationTokenAsync(string rawToken, CancellationToken ct = default);
    Task MarkInvitationAcceptedAsync(Guid invitationId, Guid tenantId, CancellationToken ct = default);
    Task MarkTenantEmailVerifiedAsync(Guid tenantId, CancellationToken ct = default);
    Task<string> AllocateAdmissionNumberAsync(Guid tenantId, CancellationToken ct = default);
}

/// <summary>Cross-module port exposing HR teacher availability &amp; leave status.</summary>
public interface IEmployeeAvailabilityPort
{
    Task<IReadOnlyList<TeacherDirectoryPortItem>> ListActiveTeachersAsync(Guid tenantId, Guid? branchId, CancellationToken ct = default);
    Task<IReadOnlySet<Guid>> GetEmployeeIdsOnApprovedLeaveAsync(Guid tenantId, DateOnly date, CancellationToken ct = default);
    Task<bool> EmployeeBelongsToTenantAsync(Guid tenantId, Guid employeeId, CancellationToken ct = default);
    Task<Guid?> FindLinkedEmployeeIdAsync(Guid tenantId, Guid userId, CancellationToken ct = default);
}

/// <summary>Cross-module port verifying teacher-class/batch assignments (ACC-004).</summary>
public interface ITeacherAssignmentPort
{
    Task<bool> IsTeacherAssignedToGroupAsync(Guid tenantId, Guid teacherEmployeeId, Guid? sectionId, Guid? batchId, Guid? subjectId, CancellationToken ct = default);
    Task<bool> IsUserAssignedAsTeacherAsync(Guid tenantId, Guid userId, Guid? sectionId, Guid? batchId, CancellationToken ct = default);
}

/// <summary>Cross-module port enrolling admitted students &amp; verifying guardian relationships (ACC-003, ACC-005).</summary>
public interface IStudentEnrollmentPort
{
    Task<EnrolledStudentPortResult> EnrollFromAdmissionAsync(EnrollApplicantPortRequest request, CancellationToken ct = default);
    Task<bool> CanUserAccessStudentAsync(Guid tenantId, Guid userId, Guid studentId, CancellationToken ct = default);
    Task<bool> CanUserAccessStudentAspectAsync(Guid tenantId, Guid userId, Guid studentId, string aspect, CancellationToken ct = default);
    Task<Guid?> FindLinkedStudentIdAsync(Guid tenantId, Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<Guid>> ListLinkedChildIdsAsync(Guid tenantId, Guid userId, CancellationToken ct = default);
}
