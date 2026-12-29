using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.BuildingBlocks.Domain.Exceptions;
using EduCore.Modules.Exam.Contracts;
using EduCore.Modules.Exam.Domain;
using EduCore.Modules.Exam.Persistence;

namespace EduCore.Modules.Exam.Models;

public sealed record GradeBandInput(string GradeLetter, decimal MinPercentage, decimal MaxPercentage, decimal GradePoint, bool IsPass);

public sealed record CreateGradingScaleRequest(string Code, string Name, bool IsDefault, IReadOnlyList<GradeBandInput> Bands);

public sealed record CreateTestSeriesRequest(string Code, string Name, Guid? TargetCourseOrBatchId);

public sealed record ExamSubjectInput(Guid SubjectId, string SubjectName, decimal MaxMarks, decimal PassMarks, DateTimeOffset? ScheduledStartUtc, int DurationMinutes);

public sealed record CreateExamRequest(Guid BranchId, Guid? TestSeriesId, Guid? GradingScaleId, string Code, string Title, string ExamType, string AcademicSessionName, IReadOnlyList<ExamSubjectInput> Subjects);

public sealed record RosterEntryInput(Guid StudentId, string RollNumber);

public sealed record AddExamRosterRequest(IReadOnlyList<RosterEntryInput> Entries);

public sealed record ExamMarkInput(Guid StudentId, decimal? MarksObtained, bool IsAbsent, string? Remarks);

public sealed record RecordExamMarksRequest(IReadOnlyList<ExamMarkInput> Marks);

public sealed record ImportMarksCsvRequest(string CsvContent);

public sealed record ProcessOmrSheetRequest(Guid StudentId, string SheetObjectKey, string AnswerKeyJson);

public sealed record RequestReevaluationRequest(Guid ExamMarkId, string Reason);

public sealed record DecideReevaluationRequest(bool Approve, decimal? RevisedMarks);

public sealed record CreateQuestionRequest(string SubjectCode, string Topic, string TagsCsv, QuestionDifficulty Difficulty, string QuestionType, string Prompt, string? OptionsJson, string CorrectAnswer, decimal DefaultMarks, decimal NegativeMarks);

public sealed record CreateBlueprintRequest(string Name, string SubjectCode, int TotalQuestions, decimal TotalMarks, string RulesJson);

public sealed record SubmitOnlineAttemptRequest(string AnswersJson);
