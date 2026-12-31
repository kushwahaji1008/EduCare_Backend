namespace EduCare.Modules.Exam.Contracts;

public enum ExamStatus
{
    Draft = 1,
    InReview = 2,
    Approved = 3,
    Published = 4,
    Scheduled = 5,
    InProgress = 6,
    MarksEntry = 7
}

public enum ExamMode
{
    Offline = 1,
    Online = 2,
    Omr = 3,
    Hybrid = 4
}

public enum QuestionDifficulty
{
    Easy = 1,
    Medium = 2,
    Hard = 3
}

public enum ReevaluationStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
    UnderReview = 4
}

public enum OmrBatchStatus
{
    Previewed = 1,
    Completed = 2,
    Failed = 3
}

public sealed record OmrAnswerSheetResult(
    string SheetReference, Guid StudentId, decimal RawScore,
    int CorrectCount, int IncorrectCount, int UnansweredCount, string ProviderReference);

public sealed record OmrEvaluationRow(
    string RollNumber,
    int CorrectCount,
    int IncorrectCount,
    int UnansweredCount,
    decimal PositiveScore,
    decimal NegativeDeduction,
    decimal FinalScore);

public interface IOmrSheetProcessor
{
    string ProviderName { get; }
    Task<OmrAnswerSheetResult> ProcessSheetAsync(Guid examId, Guid studentId, string sheetObjectKey, string answerKeyJson, CancellationToken ct = default);
}

public interface IOmrImportAdapter
{
    IReadOnlyList<OmrEvaluationRow> EvaluateStructuredPayload(
        string payloadContent,
        string format,
        string answerKeyJson,
        decimal positiveMarks,
        decimal negativeMarks,
        decimal maxMarks);
}

public static class ExamModuleInfo
{
    public const string Name = "ExamService";
}
