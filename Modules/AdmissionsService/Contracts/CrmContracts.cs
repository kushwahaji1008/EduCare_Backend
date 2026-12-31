namespace EduCare.Modules.Crm.Contracts;

public enum LeadStatus
{
    New = 1,
    Contacted = 2,
    DemoScheduled = 3,
    Qualified = 4,
    Applied = 5,
    Converted = 6,
    Lost = 7,
    FollowUpScheduled = 8,
    DemoAttended = 9,
    Withdrawn = 10
}

public enum LeadPriority
{
    Low = 1,
    Medium = 2,
    High = 3,
    Urgent = 4
}

public enum AdmissionStatus
{
    Draft = 1,
    Submitted = 2,
    UnderReview = 3,
    Waitlisted = 4,
    Approved = 5,
    Rejected = 6,
    Withdrawn = 7,
    Enrolled = 8,
    DocumentsSubmitted = 9,
    DocumentsVerified = 10,
    DocsRequested = 11
}

public enum AssignmentStrategy
{
    Manual = 1,
    RoundRobin = 2,
    LowestActiveLoad = 3,
    BranchBased = 4
}

public sealed record AdmissionEnrolledIntegrationEvent(
    Guid TenantId,
    Guid BranchId,
    Guid ApplicationId,
    string ApplicationNumber,
    Guid StudentId,
    string AdmissionNumber,
    Guid GuardianId,
    Guid EnrollmentId,
    string AcademicSessionName,
    string? TargetClassName,
    string? TargetBatchName,
    string? TargetCourseName,
    string StudentName,
    string? PrimaryGuardianEmail,
    string PrimaryGuardianPhone,
    Guid ActorUserId,
    DateTimeOffset OccurredAtUtc);

public static class CrmModuleInfo
{
    public const string Name = "AdmissionsService";
    public const string EntitlementKey = "service.admissions";
    public const string EnrolledEventType = "admissions.enrolled.v1";
}
