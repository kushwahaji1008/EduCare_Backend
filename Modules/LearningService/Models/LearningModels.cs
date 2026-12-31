using EduCare.Modules.Learning.Contracts;
using FluentValidation;

namespace EduCare.Modules.Learning.Models;

public sealed record CreateLmsCourseRequest(
    string Code,
    string Title,
    string? Description = null,
    string? TargetProgram = null,
    Guid? BranchId = null,
    Guid? AcademicSessionId = null,
    Guid? SubjectId = null,
    string? ScopeType = null,
    Guid? ScopeId = null,
    string? CoverImageObjectKey = null);

public sealed record UpdateLmsCourseRequest(
    string Title,
    string? Description,
    string? TargetProgram,
    CourseStatus Status,
    bool IsPublished,
    string? CoverImageObjectKey = null);

public sealed record CreateModuleRequest(string Title, int SortOrder = 1, bool IsPublished = true);
public sealed record UpdateModuleRequest(string Title, int SortOrder, bool IsPublished);

public sealed record CreateLessonRequest(
    string Title,
    string ContentType,
    string? ContentBody = null,
    string? ApprovedVideoUrl = null,
    string? MaterialObjectKey = null,
    int SortOrder = 1,
    int? DurationMinutes = null,
    bool IsPublished = true,
    Guid? LmsModuleId = null);

public sealed record UpdateLessonRequest(
    string Title,
    string ContentType,
    string? ContentBody,
    string? ApprovedVideoUrl,
    string? MaterialObjectKey,
    int SortOrder,
    int? DurationMinutes,
    bool IsPublished);

public sealed record CompleteLessonRequest(Guid StudentId);

public sealed record CreateAssignmentRequest(
    Guid BranchId,
    Guid? LmsCourseId,
    string Title,
    string Instructions,
    decimal MaxMarks,
    DateTimeOffset DueAtUtc,
    Guid? SubjectId = null,
    string? ScopeType = null,
    Guid? ScopeId = null,
    string? AttachmentObjectKey = null,
    bool AllowLateSubmission = true,
    AssignmentStatus Status = AssignmentStatus.Published);

public sealed record SubmitAssignmentRequest(Guid StudentId, string? TextResponse, string? AttachmentObjectKey = null);
public sealed record GradeSubmissionRequest(decimal MarksAwarded, string? Feedback = null);

public sealed record CreateDoubtRequest(
    Guid StudentId,
    string SubjectTopic,
    string QuestionText,
    string? Title = null,
    Guid? SubjectId = null,
    Guid? LmsLessonId = null);

public sealed record AddDoubtMessageRequest(string MessageText, string? AttachmentObjectKey = null);
public sealed record UpdateDoubtStatusRequest(DoubtStatus Status);
public sealed record AnswerDoubtRequest(string MentorAnswer);

public sealed record CreateCoachingBatchRequest(Guid BranchId, Guid? AcademicBatchId, string BatchCode, string BatchName, int MaxCapacity);
public sealed record BookTrialClassRequest(Guid? LeadId, string ProspectName, DateTimeOffset ScheduledAtUtc);
public sealed record TransferBatchRequest(Guid StudentId, Guid FromBatchProfileId, Guid ToBatchProfileId, string Reason);
public sealed record CreateSchoolHouseRequest(string Name, string ColorHex);
public sealed record CreateSchoolActivityRequest(Guid? SchoolHouseId, string Title, string Category, DateOnly ScheduledDate);
public sealed record CreateDiaryEntryRequest(Guid BranchId, string TargetClassSection, DateOnly EntryDate, string Summary);
public sealed record BookPtmRequest(Guid TeacherUserId, Guid StudentId, Guid GuardianUserId, DateTimeOffset SlotStartUtc, int DurationMinutes);
public sealed record IssueCertificateRequest(Guid StudentId, string CertificateType);
public sealed record RecordPromotionRequest(Guid StudentId, string FromSessionClass, string ToSessionClass, string Outcome);

public sealed class CreateCourseValidator : AbstractValidator<CreateLmsCourseRequest>
{
    public CreateCourseValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(2000);
    }
}

public sealed class CreateAssignmentValidator : AbstractValidator<CreateAssignmentRequest>
{
    public CreateAssignmentValidator()
    {
        RuleFor(x => x.BranchId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Instructions).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.MaxMarks).GreaterThan(0);
    }
}
