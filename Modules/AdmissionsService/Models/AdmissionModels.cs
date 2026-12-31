using EduCare.Modules.Crm.Contracts;

namespace EduCare.Modules.Crm.Models;

public sealed record PublicEnquiryRequest(
    string StudentName,
    string? GuardianName,
    string Phone,
    string? Email,
    string? TargetProgram,
    Guid? PreferredBranchId = null,
    string? Notes = null,
    string? Website = null); // Honeypot field (must be empty)

public sealed record CreateLeadRequest(
    string StudentName,
    string? GuardianName,
    string Phone,
    string? Email,
    string? TargetProgram,
    Guid? SourceId,
    Guid? BranchId,
    LeadPriority Priority,
    DateTimeOffset? NextFollowUpAtUtc,
    string? Notes,
    string? CampaignName = null,
    string? CampaignReference = null,
    string? PreferredContactMethod = "phone",
    bool AllowDuplicateActivity = false);

public sealed record UpdateLeadStatusRequest(
    LeadStatus? Status,
    LeadPriority? Priority,
    string? LostReason,
    Guid? AssignedCounsellorUserId,
    DateTimeOffset? NextFollowUpAtUtc,
    string? StudentName = null,
    string? GuardianName = null,
    string? Phone = null,
    string? Email = null,
    string? TargetProgram = null,
    Guid? BranchId = null,
    string? PreferredContactMethod = null,
    string? Notes = null);

public sealed record AssignLeadRequest(
    Guid? CounsellorUserId,
    AssignmentStrategy Strategy = AssignmentStrategy.Manual,
    string? Reason = null);

public sealed record BulkAssignLeadsRequest(
    IReadOnlyList<Guid> LeadIds,
    Guid? CounsellorUserId,
    AssignmentStrategy Strategy = AssignmentStrategy.Manual,
    string? Reason = null);

public sealed record CreateLeadSourceRequest(string Code, string Name);

public sealed record CreateFollowUpRequest(
    string Channel,
    string Summary,
    string? Outcome = null,
    DateTimeOffset? ScheduledNextAtUtc = null,
    string? Status = "Completed");

public sealed record CompleteFollowUpRequest(string Outcome, string? Summary = null, DateTimeOffset? NextFollowUpAtUtc = null);

public sealed record RescheduleFollowUpRequest(DateTimeOffset ScheduledNextAtUtc, string? Reason = null);

public sealed record ScheduleDemoRequest(
    string Topic,
    string? FacultyName,
    DateTimeOffset ScheduledAtUtc,
    DateTimeOffset? EndsAtUtc = null,
    Guid? BranchId = null,
    Guid? BatchId = null,
    Guid? TeacherEmployeeId = null,
    string? RoomId = null,
    string? Notes = null);

public sealed record UpdateDemoRequest(
    string? Topic,
    DateTimeOffset? ScheduledAtUtc,
    DateTimeOffset? EndsAtUtc,
    Guid? TeacherEmployeeId,
    string? FacultyName,
    string? RoomId,
    string? Status,
    string? Feedback);

public sealed record RecordDemoAttendanceRequest(string Status, string? Feedback = null);

public sealed record CreateChecklistItemRequest(string DocumentType, string DisplayName, bool IsRequired, int SortOrder, string? ProgramCode = null);

public sealed record CreateAdmissionRequest(
    Guid BranchId,
    Guid? LeadId,
    string ApplicantFirstName,
    string ApplicantLastName,
    DateOnly? DateOfBirth,
    string? Gender,
    string? ApplicantEmail,
    string? ApplicantPhone,
    string AcademicSessionName,
    string? TargetClassName,
    string? TargetSectionName,
    string? TargetCourseName,
    string? TargetBatchName,
    string PrimaryGuardianName,
    string PrimaryGuardianRelationship,
    string PrimaryGuardianPhone,
    string? PrimaryGuardianEmail,
    Guid? TargetSessionId = null,
    Guid? TargetClassOrBatchId = null,
    bool SaveAsDraft = false);

public sealed record UpdateAdmissionRequest(
    string? ApplicantFirstName,
    string? ApplicantLastName,
    DateOnly? DateOfBirth,
    string? Gender,
    string? ApplicantEmail,
    string? ApplicantPhone,
    string? AcademicSessionName,
    string? TargetClassName,
    string? TargetSectionName,
    string? TargetCourseName,
    string? TargetBatchName,
    string? PrimaryGuardianName,
    string? PrimaryGuardianRelationship,
    string? PrimaryGuardianPhone,
    string? PrimaryGuardianEmail,
    Guid? AssignedReviewerUserId = null);

public sealed record AdmissionDecisionRequest(AdmissionStatus ToStatus, string? Remarks, string? Reason = null, bool OverrideMissingDocuments = false);

public sealed record ReviewAdmissionRequest(string Action, string? Reason = null, string? Remarks = null, bool OverrideMissingDocuments = false);

public sealed record RejectDocumentRequest(string Reason, bool RequestReupload = true);

public sealed record EnrollAdmissionRequest(Guid? PrimaryGuardianLinkedUserId = null, string? IdempotencyKey = null);

public sealed record LogCommunicationRequest(string Channel, string? Subject, string Message, string Direction = "outbound");

public sealed record UpdateAdmissionCrmSettingsRequest(
    bool RequireVerifiedDocsBeforeApproval,
    bool AllowDuplicateActiveApplications,
    string DefaultAssignmentStrategy,
    int HotScoreThreshold,
    int WarmScoreThreshold,
    IReadOnlyList<string>? LostReasons,
    IReadOnlyList<string>? FollowUpOutcomes);

public sealed record ConfirmLeadImportRow(
    string StudentName,
    string? GuardianName,
    string Phone,
    string? Email,
    string? TargetProgram,
    string? Priority,
    string? Notes);

public sealed record ConfirmLeadImportRequest(IReadOnlyList<ConfirmLeadImportRow> Rows, Guid? BranchId = null, Guid? SourceId = null);
