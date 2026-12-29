namespace EduCore.Modules.Exam.Contracts;

public enum ExamStatus { Draft = 1, InReview = 2, Approved = 3, Published = 4 }
public enum QuestionDifficulty { Easy = 1, Medium = 2, Hard = 3 }
public enum ReevaluationStatus { Pending = 1, Approved = 2, Rejected = 3 }

public sealed record OmrAnswerSheetResult(
    string SheetReference, Guid StudentId, decimal RawScore,
    int CorrectCount, int IncorrectCount, int UnansweredCount, string ProviderReference);

public interface IOmrSheetProcessor
{
    string ProviderName { get; }
    Task<OmrAnswerSheetResult> ProcessSheetAsync(Guid examId, Guid studentId, string sheetObjectKey, string answerKeyJson, CancellationToken ct = default);
}

public static class ExamModuleInfo { public const string Name = "ExamService"; }
