using EduCare.Modules.Exam.Contracts;
using FluentValidation;

namespace EduCare.Modules.Exam.Models;

public sealed record GradeBandInput(string GradeLetter, decimal MinPercentage, decimal MaxPercentage, decimal GradePoint, bool IsPass);
public sealed record CreateGradingScaleRequest(string Code, string Name, bool IsDefault, IReadOnlyList<GradeBandInput> Bands);
public sealed record UpdateGradingScaleRequest(string Name, bool IsDefault, bool IsActive, IReadOnlyList<GradeBandInput> Bands);

public sealed record CreateTestSeriesRequest(string Code, string Name, Guid? TargetCourseOrBatchId);

public sealed record ExamSubjectInput(
    Guid SubjectId,
    string SubjectName,
    decimal MaxMarks,
    decimal PassMarks,
    DateTimeOffset? ScheduledStartUtc = null,
    int DurationMinutes = 60,
    decimal PositiveMarksPerCorrect = 4m,
    decimal NegativeMarksPerWrong = 1m,
    string? AnswerKeyJson = null);

public sealed record CreateExamRequest(
    Guid BranchId,
    Guid? TestSeriesId,
    Guid? GradingScaleId,
    string Code,
    string Title,
    string ExamType,
    string AcademicSessionName,
    IReadOnlyList<ExamSubjectInput> Subjects,
    ExamMode Mode = ExamMode.Offline,
    Guid? AcademicSessionId = null,
    string? ScopeType = null,
    Guid? ScopeId = null);

public sealed record UpdateExamRequest(
    string Title,
    string ExamType,
    ExamMode Mode,
    Guid? GradingScaleId,
    string? ScopeType,
    Guid? ScopeId);

public sealed record RosterEntryInput(Guid StudentId, string RollNumber);
public sealed record AddExamRosterRequest(IReadOnlyList<RosterEntryInput> Entries);

public sealed record ExamMarkInput(Guid StudentId, decimal? MarksObtained, bool IsAbsent, string? Remarks = null);
public sealed record RecordExamMarksRequest(IReadOnlyList<ExamMarkInput> Marks, Guid? ExamSubjectId = null);
public sealed record ImportMarksCsvRequest(string CsvContent);
public sealed record ProcessOmrSheetRequest(Guid StudentId, string SheetObjectKey, string AnswerKeyJson);

public sealed record ImportOmrBatchRequest(
    Guid ExamSubjectId,
    string FileName,
    string Format, // csv or json
    string PayloadContent,
    string? AnswerKeyJson = null,
    bool OverwriteExisting = false,
    bool PreviewOnly = true);

public sealed record RequestReevaluationRequest(Guid ExamMarkId, string Reason);
public sealed record DecideReevaluationRequest(bool Approve, decimal? RevisedMarks, string? DecisionNotes = null);

public sealed record CreateQuestionRequest(
    string SubjectCode,
    string Topic,
    string TagsCsv,
    QuestionDifficulty Difficulty,
    string QuestionType,
    string Prompt,
    string? OptionsJson,
    string CorrectAnswer,
    decimal DefaultMarks,
    decimal NegativeMarks,
    Guid? SubjectId = null,
    string? AttachmentObjectKey = null);

public sealed record UpdateQuestionRequest(
    string Topic,
    string TagsCsv,
    QuestionDifficulty Difficulty,
    string Prompt,
    string? OptionsJson,
    string? CorrectAnswer,
    decimal DefaultMarks,
    decimal NegativeMarks,
    bool IsActive,
    string? AttachmentObjectKey = null);

public sealed record BulkImportQuestionsRequest(string SubjectCode, string CsvContent, bool PreviewOnly = true);
public sealed record CreateBlueprintRequest(string Name, string SubjectCode, int TotalQuestions, decimal TotalMarks, string RulesJson);
public sealed record SubmitOnlineAttemptRequest(string AnswersJson);

public sealed class CreateExamValidator : AbstractValidator<CreateExamRequest>
{
    public CreateExamValidator()
    {
        RuleFor(x => x.BranchId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.AcademicSessionName).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Subjects).NotEmpty();
    }
}

public sealed class CreateQuestionValidator : AbstractValidator<CreateQuestionRequest>
{
    public CreateQuestionValidator()
    {
        RuleFor(x => x.SubjectCode).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Topic).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Prompt).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.CorrectAnswer).NotEmpty();
        RuleFor(x => x.DefaultMarks).GreaterThan(0);
        RuleFor(x => x.NegativeMarks).GreaterThanOrEqualTo(0);
    }
}
