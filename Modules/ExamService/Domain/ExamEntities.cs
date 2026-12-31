using System.Globalization;
using EduCare.BuildingBlocks.Domain.Exceptions;
using EduCare.Modules.Exam.Contracts;

namespace EduCare.Modules.Exam.Domain;

public sealed class GradingScale
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public ICollection<GradeBand> Bands { get; init; } = [];
}

public sealed class GradeBand
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid GradingScaleId { get; set; }
    public string GradeLetter { get; set; } = string.Empty;
    public decimal MinPercentage { get; set; }
    public decimal MaxPercentage { get; set; }
    public decimal GradePoint { get; set; }
    public bool IsPass { get; set; } = true;
}

public sealed class TestSeries
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Guid? TargetCourseOrBatchId { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class Exam
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid? AcademicSessionId { get; set; }
    public string? ScopeType { get; set; } // section, batch
    public Guid? ScopeId { get; set; }
    public Guid? TestSeriesId { get; set; }
    public Guid? GradingScaleId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ExamType { get; set; } = "Term";
    public ExamMode Mode { get; set; } = ExamMode.Offline;
    public string AcademicSessionName { get; set; } = string.Empty;
    public ExamStatus Status { get; set; } = ExamStatus.Draft;
    public Guid CreatedByUserId { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public DateTimeOffset? PublishedAtUtc { get; set; }
    public ICollection<ExamSubject> Subjects { get; init; } = [];
    public ICollection<ExamRosterEntry> Roster { get; init; } = [];
}

public sealed class ExamSubject
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid ExamId { get; set; }
    public Guid SubjectId { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public decimal MaxMarks { get; set; } = 100m;
    public decimal PassMarks { get; set; } = 33m;
    public decimal PositiveMarksPerCorrect { get; set; } = 4m;
    public decimal NegativeMarksPerWrong { get; set; } = 1m;
    public DateTimeOffset? ScheduledStartUtc { get; set; }
    public int DurationMinutes { get; set; } = 60;
    public string? AnswerKeyJson { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public ICollection<ExamMark> Marks { get; init; } = [];
}

public sealed class ExamRosterEntry
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid ExamId { get; set; }
    public Guid StudentId { get; set; }
    public string RollNumber { get; set; } = string.Empty;
}

public sealed class ExamMark
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid ExamId { get; set; }
    public Guid ExamSubjectId { get; set; }
    public Guid StudentId { get; set; }
    public decimal? MarksObtained { get; set; }
    public bool IsAbsent { get; set; }
    public string Source { get; set; } = "manual"; // manual, csv_import, omr, reevaluation
    public string? Remarks { get; set; }
    public Guid EnteredByUserId { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class ExamResultSummary
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid ExamId { get; set; }
    public Guid StudentId { get; set; }
    public decimal TotalObtained { get; set; }
    public decimal TotalMax { get; set; }
    public decimal Percentage { get; set; }
    public string OverallGrade { get; set; } = string.Empty;
    public decimal GradePoint { get; set; }
    public bool IsPass { get; set; }
    public bool IsAbsent { get; set; }
    public int Rank { get; set; }
    public decimal Percentile { get; set; }
    public string? ReportCardObjectKey { get; set; }
    public DateTimeOffset ComputedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
}

public sealed class OmrImportBatch
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid ExamId { get; set; }
    public Guid ExamSubjectId { get; set; }
    public string? SourceObjectKey { get; set; }
    public string FileName { get; set; } = string.Empty;
    public OmrBatchStatus Status { get; set; } = OmrBatchStatus.Previewed;
    public int TotalSheets { get; set; }
    public int ValidSheets { get; set; }
    public int UnmatchedCount { get; set; }
    public int ConflictCount { get; set; }
    public string? ErrorSummaryJson { get; set; }
    public Guid ImportedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
}

public sealed class ResultReevaluationRequest
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid? ExamId { get; set; }
    public Guid ExamMarkId { get; set; }
    public Guid StudentId { get; set; }
    public decimal PreviousMarks { get; set; }
    public decimal? RevisedMarks { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? DecisionNotes { get; set; }
    public ReevaluationStatus Status { get; set; } = ReevaluationStatus.Pending;
    public Guid RequestedByUserId { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
}

public sealed class QuestionBankItem
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid? SubjectId { get; set; }
    public string SubjectCode { get; set; } = string.Empty;
    public string Topic { get; set; } = string.Empty;
    public string TagsCsv { get; set; } = string.Empty;
    public QuestionDifficulty Difficulty { get; set; } = QuestionDifficulty.Medium;
    public string QuestionType { get; set; } = "mcq_single";
    public string Prompt { get; set; } = string.Empty;
    public string? OptionsJson { get; set; }
    public string? CorrectAnswerJson { get; set; }
    public string CorrectAnswerHash { get; set; } = string.Empty;
    public string? AttachmentObjectKey { get; set; }
    public decimal DefaultMarks { get; set; } = 1m;
    public decimal NegativeMarks { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
}

public sealed class TestBlueprint
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string SubjectCode { get; set; } = string.Empty;
    public int TotalQuestions { get; set; }
    public decimal TotalMarks { get; set; }
    public string RulesJson { get; set; } = "[]";
}

public sealed class OnlineTestAttempt
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid ExamId { get; set; }
    public Guid StudentId { get; set; }
    public string Status { get; set; } = "InProgress";
    public string AnswersJson { get; set; } = "{}";
    public decimal? ComputedScore { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
}

public sealed record GradeResult(decimal Percentage, string GradeLetter, decimal GradePoint, bool IsPass);
public sealed record RankEntry(Guid StudentId, decimal Score, int Rank, decimal Percentile);
public sealed record CsvMarkRow(Guid StudentId, decimal MarksObtained, bool IsAbsent);

public static class GradingEngine
{
    public static void ValidateScale(IReadOnlyCollection<GradeBand> bands)
    {
        if (bands.Count == 0) { throw new DomainException("EMPTY_GRADING_SCALE", "A grading scale must define at least one grade band."); }
        var ordered = bands.OrderBy(b => b.MinPercentage).ToList();
        for (int i = 0; i < ordered.Count; i++)
        {
            if (ordered[i].MinPercentage < 0m || ordered[i].MaxPercentage > 100m || ordered[i].MinPercentage > ordered[i].MaxPercentage)
            { throw new DomainException("INVALID_GRADE_BAND", $"Grade band '{ordered[i].GradeLetter}' must stay within 0..100 with min <= max."); }
            if (i > 0 && ordered[i].MinPercentage <= ordered[i - 1].MaxPercentage)
            { throw new DomainException("OVERLAPPING_GRADE_BANDS", $"Grade band '{ordered[i].GradeLetter}' overlaps with '{ordered[i - 1].GradeLetter}'."); }
        }
    }

    public static GradeResult Evaluate(decimal marksObtained, decimal maxMarks, IReadOnlyCollection<GradeBand> bands)
    {
        if (maxMarks <= 0m) { throw new DomainException("INVALID_MAX_MARKS", "Max marks must be greater than zero."); }
        decimal pct = decimal.Round(Math.Clamp((marksObtained / maxMarks) * 100m, 0m, 100m), 2, MidpointRounding.ToEven);
        var match = bands.OrderByDescending(b => b.MinPercentage).FirstOrDefault(b => pct >= b.MinPercentage && pct <= b.MaxPercentage);
        return match is null ? new GradeResult(pct, pct >= 33m ? "P" : "F", 0m, pct >= 33m) : new GradeResult(pct, match.GradeLetter, match.GradePoint, match.IsPass);
    }
}

public static class RankPercentileCalculator
{
    /// <summary>Deterministic standard competition ranking (1, 1, 3...) + inclusive percentile.</summary>
    public static IReadOnlyList<RankEntry> Compute(IReadOnlyCollection<(Guid StudentId, decimal Score)> scores)
    {
        if (scores.Count == 0) { return []; }
        var sorted = scores.OrderByDescending(s => s.Score).ThenBy(s => s.StudentId).ToList();
        int total = sorted.Count;
        var results = new List<RankEntry>(total);
        int currentRank = 1;
        for (int i = 0; i < total; i++)
        {
            if (i > 0 && sorted[i].Score < sorted[i - 1].Score) { currentRank = i + 1; }
            int countAtOrBelow = sorted.Count(s => s.Score <= sorted[i].Score);
            results.Add(new RankEntry(sorted[i].StudentId, sorted[i].Score, currentRank, decimal.Round(((decimal)countAtOrBelow / total) * 100m, 2, MidpointRounding.ToEven)));
        }
        return results;
    }
}

public static class OfflineMarksCsvParser
{
    public const int MaxRows = 2000;
    public static IReadOnlyList<CsvMarkRow> Parse(string csvContent, decimal maxMarks)
    {
        if (maxMarks <= 0m) { throw new DomainException("INVALID_MAX_MARKS", "Max marks must be greater than zero."); }
        string[] lines = csvContent.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length < 2) { throw new DomainException("EMPTY_CSV", "CSV must include a header row and at least one data row."); }
        if (lines.Length - 1 > MaxRows) { throw new DomainException("CSV_TOO_LARGE", $"Offline marks CSV exceeds maximum of {MaxRows} rows."); }
        if (!lines[0].ToLowerInvariant().Replace(" ", string.Empty, StringComparison.Ordinal).StartsWith("studentid,marks,absent", StringComparison.Ordinal))
        { throw new DomainException("INVALID_CSV_HEADER", "CSV header must be: studentId,marks,absent"); }
        var rows = new List<CsvMarkRow>(lines.Length - 1);
        var seen = new HashSet<Guid>();
        for (int i = 1; i < lines.Length; i++)
        {
            string[] cols = lines[i].Split(',');
            if (cols.Length < 3) { throw new DomainException("INVALID_CSV_ROW", $"Row {i + 1} must contain 3 columns."); }
            if (!Guid.TryParse(cols[0].Trim(), out Guid sid)) { throw new DomainException("INVALID_STUDENT_ID", $"Row {i + 1} invalid GUID."); }
            if (!seen.Add(sid)) { throw new DomainException("DUPLICATE_CSV_STUDENT", $"Row {i + 1} duplicates studentId."); }
            bool absent = cols[2].Trim().Equals("true", StringComparison.OrdinalIgnoreCase) || cols[2].Trim().Equals("1", StringComparison.Ordinal);
            if (absent) { rows.Add(new CsvMarkRow(sid, 0m, true)); continue; }
            if (!decimal.TryParse(cols[1].Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal marks) || marks < 0m || marks > maxMarks)
            { throw new DomainException("MARKS_OUT_OF_RANGE", $"Row {i + 1} marks out of range."); }
            rows.Add(new CsvMarkRow(sid, decimal.Round(marks, 4), false));
        }
        return rows;
    }
}
