using System.Text.Json.Serialization;
using EduCare.Modules.Crm.Contracts;

namespace EduCare.Modules.Crm.Domain;

public sealed class LeadSource
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class Lead
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? SourceId { get; set; }
    public string InquiryNumber { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string? GuardianName { get; set; }
    public string Phone { get; set; } = string.Empty;
    public string NormalizedPhone { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? TargetProgram { get; set; }
    public string CaptureChannel { get; set; } = "manual"; // public_form, manual, import, integration
    public string? CampaignName { get; set; }
    public string? CampaignReference { get; set; }
    public string? PreferredContactMethod { get; set; } = "phone"; // phone, whatsapp, email, visit
    public LeadStatus Status { get; set; } = LeadStatus.New;
    public LeadPriority Priority { get; set; } = LeadPriority.Medium;
    public Guid? AssignedCounsellorUserId { get; set; }
    public string? LostReason { get; set; }
    public int LeadScore { get; set; }
    public string LeadScoreBand { get; set; } = "Cold"; // Hot, Warm, Cold
    public string ScoreBreakdownJson { get; set; } = "[]";
    public DateTimeOffset? NextFollowUpAtUtc { get; set; }
    public DateTimeOffset? LastContactedAtUtc { get; set; }
    public string? Notes { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public Guid? UpdatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    public LeadSource? Source { get; set; }
    public ICollection<FollowUp> FollowUps { get; init; } = [];
    public ICollection<DemoSession> DemoSessions { get; init; } = [];
    public ICollection<LeadAssignmentHistory> AssignmentHistory { get; init; } = [];
}

public sealed class FollowUp
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid LeadId { get; set; }
    public Guid? ActorUserId { get; set; }
    public string Channel { get; set; } = "call"; // call, visit, whatsapp, sms, email, appointment
    public string Summary { get; set; } = string.Empty;
    public string? Outcome { get; set; }
    public string Status { get; set; } = "Completed"; // Scheduled, Completed, Missed, Rescheduled
    public DateTimeOffset? ScheduledNextAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public Guid? RescheduledFromId { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }

    [JsonIgnore]
    public Lead? Lead { get; set; }
}

public sealed class LeadAssignmentHistory
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid LeadId { get; set; }
    public Guid? PreviousCounsellorUserId { get; set; }
    public Guid? NewCounsellorUserId { get; set; }
    public Guid AssignedByUserId { get; set; }
    public string Strategy { get; set; } = "Manual"; // Manual, RoundRobin, LowestActiveLoad, BranchBased
    public string? Reason { get; set; }
    public DateTimeOffset AssignedAtUtc { get; set; }

    [JsonIgnore]
    public Lead? Lead { get; set; }
}

public sealed class DemoSession
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid LeadId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? BatchId { get; set; }
    public Guid? TeacherEmployeeId { get; set; }
    public string? RoomId { get; set; }
    public string Topic { get; set; } = string.Empty;
    public string? FacultyName { get; set; }
    public DateTimeOffset ScheduledAtUtc { get; set; }
    public DateTimeOffset? EndsAtUtc { get; set; }
    public string Status { get; set; } = "Scheduled"; // Scheduled, Attended, NoShow, Rescheduled, Cancelled
    public string? Feedback { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    [JsonIgnore]
    public Lead? Lead { get; set; }
}

public sealed class AdmissionChecklistTemplate
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? ProgramCode { get; set; }
    public bool IsRequired { get; set; } = true;
    public int SortOrder { get; set; }
}

public sealed class AdmissionApplication
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid? LeadId { get; set; }
    public string ApplicationNumber { get; set; } = string.Empty;
    public AdmissionStatus Status { get; set; } = AdmissionStatus.Draft;
    public string ApplicantFirstName { get; set; } = string.Empty;
    public string ApplicantLastName { get; set; } = string.Empty;
    public DateOnly? DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public string? ApplicantEmail { get; set; }
    public string? ApplicantPhone { get; set; }
    public Guid? TargetSessionId { get; set; }
    public Guid? TargetClassOrBatchId { get; set; }
    public string AcademicSessionName { get; set; } = string.Empty;
    public string? TargetClassName { get; set; }
    public string? TargetSectionName { get; set; }
    public string? TargetCourseName { get; set; }
    public string? TargetBatchName { get; set; }
    public string PrimaryGuardianName { get; set; } = string.Empty;
    public string PrimaryGuardianRelationship { get; set; } = "Father";
    public string PrimaryGuardianPhone { get; set; } = string.Empty;
    public string? PrimaryGuardianEmail { get; set; }
    public Guid? AssignedReviewerUserId { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public Guid? EnrolledStudentId { get; set; }
    public string? AssignedAdmissionNumber { get; set; }
    public string? DecisionRemarks { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public Guid? UpdatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    public ICollection<AdmissionDocument> Documents { get; init; } = [];
    public ICollection<AdmissionReview> Reviews { get; init; } = [];
}

public sealed class AdmissionDocument
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid AdmissionId { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string StorageObjectKey { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string Sha256Checksum { get; set; } = string.Empty;
    public string ScanStatus { get; set; } = "PendingScan"; // PendingScan, Clean, Infected, ScanUnavailable
    public string VerificationStatus { get; set; } = "Pending"; // Pending, Verified, Rejected
    public string? RejectionReason { get; set; }
    public bool ReuploadRequested { get; set; }
    public Guid? ReplacedByDocumentId { get; set; }
    public Guid? VerifiedByUserId { get; set; }
    public DateTimeOffset? VerifiedAtUtc { get; set; }
    public Guid UploadedByUserId { get; set; }
    public DateTimeOffset UploadedAtUtc { get; set; }

    [JsonIgnore]
    public AdmissionApplication? Admission { get; set; }
}

public sealed class AdmissionReview
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid AdmissionId { get; set; }
    public Guid ReviewerUserId { get; set; }
    public AdmissionStatus FromStatus { get; set; }
    public AdmissionStatus ToStatus { get; set; }
    public string Action { get; set; } = "Decision"; // Approve, Waitlist, Reject, RequestDocs, Withdraw, Submit, Enroll
    public string? Reason { get; set; }
    public string? Remarks { get; set; }
    public DateTimeOffset ReviewedAtUtc { get; set; }

    [JsonIgnore]
    public AdmissionApplication? Admission { get; set; }
}

public sealed class AdmissionStatusHistory
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string EntityType { get; set; } = "lead"; // lead, application, demo, document
    public Guid EntityId { get; set; }
    public string PreviousStatus { get; set; } = string.Empty;
    public string NewStatus { get; set; } = string.Empty;
    public Guid? ChangedByUserId { get; set; }
    public string? Reason { get; set; }
    public DateTimeOffset ChangedAtUtc { get; set; }
}

public sealed class AdmissionCommunication
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid? LeadId { get; set; }
    public Guid? ApplicationId { get; set; }
    public string Channel { get; set; } = "email"; // phone, whatsapp, sms, email, in_app
    public string Direction { get; set; } = "outbound"; // inbound, outbound
    public string? Subject { get; set; }
    public string Message { get; set; } = string.Empty;
    public string DeliveryStatus { get; set; } = "Logged"; // Logged, Queued, Sent, Failed
    public string? ExternalReference { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public DateTimeOffset SentAtUtc { get; set; }
}

public sealed class AdmissionEnrollmentRecord
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid ApplicationId { get; set; }
    public Guid? StudentId { get; set; }
    public Guid? GuardianId { get; set; }
    public Guid? EnrollmentId { get; set; }
    public string? AdmissionNumber { get; set; }
    public string EnrollmentReference { get; set; } = string.Empty;
    public string? IdempotencyKey { get; set; }
    public string Status { get; set; } = "Pending"; // Pending, Completed, Failed
    public string? ErrorMessage { get; set; }
    public int AttemptCount { get; set; } = 1;
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class AdmissionCrmSettings
{
    public Guid TenantId { get; init; }
    public bool RequireVerifiedDocsBeforeApproval { get; set; } = true;
    public bool AllowDuplicateActiveApplications { get; set; }
    public string DefaultAssignmentStrategy { get; set; } = "Manual";
    public int HotScoreThreshold { get; set; } = 70;
    public int WarmScoreThreshold { get; set; } = 40;
    public string LostReasonsJson { get; set; } = "[]";
    public string FollowUpOutcomesJson { get; set; } = "[]";
    public string ScoringWeightsJson { get; set; } = "{}";
    public Guid? UpdatedByUserId { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class FileScanResult
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string StorageObjectKey { get; set; } = string.Empty;
    public string EngineName { get; set; } = string.Empty;
    public string Verdict { get; set; } = string.Empty;
    public string? SignatureName { get; set; }
    public DateTimeOffset ScannedAtUtc { get; set; }
}
