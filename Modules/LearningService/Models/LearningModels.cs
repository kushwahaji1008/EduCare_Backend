using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.BuildingBlocks.Domain.Exceptions;
using EduCore.Modules.Learning.Contracts;
using EduCore.Modules.Learning.Domain;
using EduCore.Modules.Learning.Persistence;
using Npgsql;

namespace EduCore.Modules.Learning.Models;

public sealed record CreateLmsCourseRequest(string Code, string Title, string? Description, string? TargetProgram);

public sealed record CreateModuleRequest(string Title, int SortOrder);

public sealed record CreateLessonRequest(string Title, string ContentType, string? ContentBody, string? ApprovedVideoUrl, string? MaterialObjectKey, int SortOrder, int? DurationMinutes);

public sealed record CompleteLessonRequest(Guid StudentId);

public sealed record CreateAssignmentRequest(Guid BranchId, Guid? LmsCourseId, string Title, string Instructions, decimal MaxMarks, DateTimeOffset DueAtUtc);

public sealed record SubmitAssignmentRequest(Guid StudentId, string? TextResponse, string? AttachmentObjectKey);

public sealed record GradeSubmissionRequest(decimal MarksAwarded, string? Feedback);

public sealed record CreateDoubtRequest(Guid StudentId, string SubjectTopic, string QuestionText);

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
