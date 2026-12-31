namespace EduCare.Modules.Students.Contracts;

public enum StudentStatus
{
    Active = 1,
    Promoted = 2,
    Transferred = 3,
    Withdrawn = 4,
    Alumni = 5,
    Inactive = 6
}

public enum GuardianRelationshipType
{
    Father = 1,
    Mother = 2,
    LegalGuardian = 3,
    Grandparent = 4,
    Other = 5
}

public sealed record EnrollApprovedApplicantRequest(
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
    GuardianRelationshipType PrimaryGuardianRelationship,
    string PrimaryGuardianPhone,
    string? PrimaryGuardianEmail,
    Guid? PrimaryGuardianLinkedUserId,
    Guid ActorUserId);

public sealed record EnrolledStudentResult(
    Guid StudentId,
    string AdmissionNumber,
    Guid GuardianId,
    Guid EnrollmentId);

public interface IStudentEnrollmentService
{
    Task<EnrolledStudentResult> EnrollFromAdmissionAsync(
        EnrollApprovedApplicantRequest request,
        CancellationToken cancellationToken = default);
}

public interface IGuardianAccessChecker
{
    Task<bool> CanUserAccessStudentAsync(
        Guid tenantId,
        Guid userId,
        Guid studentId,
        CancellationToken cancellationToken = default);
}

public static class StudentsModuleInfo
{
    public const string Name = "Students";
    public const string TargetRelease = "R2";
}
