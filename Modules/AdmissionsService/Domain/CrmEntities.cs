using System.Text.Json.Serialization;
using EduCore.Modules.Crm.Contracts;

namespace EduCore.Modules.Crm.Domain;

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
    public string? Email { get; set; }
    public string? TargetProgram { get; set; }
    public string CaptureChannel { get; set; } = "manual"; // public_form, manual, integration
    public LeadStatus Status { get; set; } = LeadStatus.New;
    public LeadPriority Priority { get; set; } = LeadPriority.Medium;
    public Guid? AssignedCounsellorUserId { get; set; }
    public string? LostReason { get; set; }
    public DateTimeOffset? NextFollowUpAtUtc { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    public LeadSource? Source { get; set; }
    public ICollection<FollowUp> FollowUps { get; init; } = [];
    public ICollection<DemoSession> DemoSessions { get; init; } = [];
}

public sealed class FollowUp
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid LeadId { get; set; }
    public Guid? ActorUserId { get; set; }
    public string Channel { get; set; } = "call"; // call, visit, whatsapp, email, appointment
    public string Summary { get; set; } = string.Empty;
    public string? Outcome { get; set; }
    public DateTimeOffset? ScheduledNextAtUtc { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }

    [JsonIgnore]
    public Lead? Lead { get; set; }
}

public sealed class DemoSession
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid LeadId { get; set; }
    public Guid? BranchId { get; set; }
    public string Topic { get; set; } = string.Empty;
    public string? FacultyName { get; set; }
    public DateTimeOffset ScheduledAtUtc { get; set; }
    public string Status { get; set; } = "Scheduled"; // Scheduled, Attended, NoShow, Cancelled
    public string? Feedback { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }

    [JsonIgnore]
    public Lead? Lead { get; set; }
}

public sealed class AdmissionChecklistTemplate
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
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
    public string AcademicSessionName { get; set; } = string.Empty;
    public string? TargetClassName { get; set; }
    public string? TargetSectionName { get; set; }
    public string? TargetCourseName { get; set; }
    public string? TargetBatchName { get; set; }
    public string PrimaryGuardianName { get; set; } = string.Empty;
    public string PrimaryGuardianRelationship { get; set; } = "Father";
    public string PrimaryGuardianPhone { get; set; } = string.Empty;
    public string? PrimaryGuardianEmail { get; set; }
    public Guid? EnrolledStudentId { get; set; }
    public string? AssignedAdmissionNumber { get; set; }
    public string? DecisionRemarks { get; set; }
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
    public string? Remarks { get; set; }
    public DateTimeOffset ReviewedAtUtc { get; set; }

    [JsonIgnore]
    public AdmissionApplication? Admission { get; set; }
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
