using EduCare.BuildingBlocks.Domain.Exceptions;
using EduCare.Modules.Learning.Contracts;

namespace EduCare.Modules.Learning.Domain;

public sealed class LmsCourse
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? AcademicSessionId { get; set; }
    public Guid? SubjectId { get; set; }
    public string? ScopeType { get; set; } // section, batch
    public Guid? ScopeId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? TargetProgram { get; set; }
    public string? CoverImageObjectKey { get; set; }
    public CourseStatus Status { get; set; } = CourseStatus.Draft;
    public bool IsPublished { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public ICollection<LmsModule> Modules { get; init; } = [];
}

public sealed class LmsModule
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid LmsCourseId { get; set; }
    public string Title { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsPublished { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public ICollection<LmsLesson> Lessons { get; init; } = [];
}

public sealed class LmsLesson
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid LmsModuleId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string ContentType { get; set; } = "note"; // note, file, video_link, mixed
    public string? ContentBody { get; set; }
    public string? ApprovedVideoUrl { get; set; }
    public string? MaterialObjectKey { get; set; }
    public int SortOrder { get; set; }
    public int? DurationMinutes { get; set; }
    public bool IsPublished { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
}

public sealed class LessonCompletion
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid LmsLessonId { get; set; }
    public Guid StudentId { get; set; }
    public DateTimeOffset CompletedAtUtc { get; set; }
}

public sealed class Assignment
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid? LmsCourseId { get; set; }
    public Guid? SubjectId { get; set; }
    public string? ScopeType { get; set; }
    public Guid? ScopeId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Instructions { get; set; } = string.Empty;
    public string? AttachmentObjectKey { get; set; }
    public decimal MaxMarks { get; set; } = 100m;
    public DateTimeOffset DueAtUtc { get; set; }
    public bool AllowLateSubmission { get; set; } = true;
    public AssignmentStatus Status { get; set; } = AssignmentStatus.Published;
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public ICollection<AssignmentSubmission> Submissions { get; init; } = [];
}

public sealed class AssignmentSubmission
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid AssignmentId { get; set; }
    public Guid StudentId { get; set; }
    public string? TextResponse { get; set; }
    public string? AttachmentObjectKey { get; set; }
    public string Status { get; set; } = "Submitted"; // Submitted, Late, Graded
    public bool IsLate { get; set; }
    public int VersionNumber { get; set; } = 1;
    public string? PreviousSubmissionJson { get; set; }
    public decimal? MarksAwarded { get; set; }
    public string? Feedback { get; set; }
    public DateTimeOffset SubmittedAtUtc { get; set; }
    public DateTimeOffset? GradedAtUtc { get; set; }
    public Guid? GradedByUserId { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
}

public sealed class DoubtTicket
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid StudentId { get; set; }
    public Guid? SubjectId { get; set; }
    public Guid? LmsLessonId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string SubjectTopic { get; set; } = string.Empty;
    public string QuestionText { get; set; } = string.Empty;
    public string? MentorAnswer { get; set; }
    public Guid? AssignedMentorUserId { get; set; }
    public DoubtStatus Status { get; set; } = DoubtStatus.Open;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? AnsweredAtUtc { get; set; }
    public DateTimeOffset? ResolvedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public ICollection<DoubtMessage> Messages { get; init; } = [];
}

public sealed class DoubtMessage
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid DoubtTicketId { get; set; }
    public Guid SenderUserId { get; set; }
    public string SenderRole { get; set; } = string.Empty;
    public string MessageText { get; set; } = string.Empty;
    public string? AttachmentObjectKey { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
}

public sealed class CoachingBatchProfile { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public Guid BranchId { get; set; } public Guid? AcademicBatchId { get; set; } public string BatchCode { get; set; } = string.Empty; public string BatchName { get; set; } = string.Empty; public int MaxCapacity { get; set; } = 30; public int EnrolledCount { get; set; } }
public sealed class TrialClassBooking { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public Guid CoachingBatchProfileId { get; set; } public Guid? LeadId { get; set; } public string ProspectName { get; set; } = string.Empty; public DateTimeOffset ScheduledAtUtc { get; set; } public string Status { get; set; } = "Booked"; }
public sealed class BatchTransferRecord { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public Guid StudentId { get; set; } public Guid FromBatchProfileId { get; set; } public Guid ToBatchProfileId { get; set; } public string Reason { get; set; } = string.Empty; public Guid ApprovedByUserId { get; set; } public DateTimeOffset TransferredAtUtc { get; set; } }
public sealed class SchoolHouse { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public string Name { get; set; } = string.Empty; public string ColorHex { get; set; } = "#2563EB"; public int Points { get; set; } }
public sealed class SchoolActivity { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public Guid? SchoolHouseId { get; set; } public string Title { get; set; } = string.Empty; public string Category { get; set; } = "Club"; public DateOnly ScheduledDate { get; set; } }
public sealed class SchoolDiaryEntry { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public Guid BranchId { get; set; } public string TargetClassSection { get; set; } = string.Empty; public DateOnly EntryDate { get; set; } public string Summary { get; set; } = string.Empty; public Guid AuthorUserId { get; set; } public DateTimeOffset CreatedAtUtc { get; set; } }
public sealed class PtmBooking { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public Guid TeacherUserId { get; set; } public Guid StudentId { get; set; } public Guid GuardianUserId { get; set; } public DateTimeOffset SlotStartUtc { get; set; } public int DurationMinutes { get; set; } = 15; public string Status { get; set; } = "Booked"; public string? Notes { get; set; } }
public sealed class StudentCertificate { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public Guid StudentId { get; set; } public string CertificateType { get; set; } = "Bonafide"; public string CertificateNumber { get; set; } = string.Empty; public Guid IssuedByUserId { get; set; } public DateTimeOffset IssuedAtUtc { get; set; } }
public sealed class StudentPromotionRecord { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public Guid StudentId { get; set; } public string FromSessionClass { get; set; } = string.Empty; public string ToSessionClass { get; set; } = string.Empty; public string Outcome { get; set; } = "Promoted"; public Guid DecidedByUserId { get; set; } public DateTimeOffset DecidedAtUtc { get; set; } }

public static class ApprovedVideoUrlValidator
{
    public static void EnsureSafeHttpsUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException("INVALID_VIDEO_URL", "Approved video links must be absolute HTTPS URLs.");
        }
    }
}
