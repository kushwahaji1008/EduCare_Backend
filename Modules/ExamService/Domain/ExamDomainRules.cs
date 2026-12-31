using System.Globalization;
using System.Text.Json;
using EduCare.Modules.Exam.Contracts;

namespace EduCare.Modules.Exam.Domain;

public static class ExamDomainRules
{
    public static readonly string[] AllowedQuestionTypes = ["mcq_single", "mcq_multi", "numeric", "subjective"];
    public static readonly string[] AllowedMarksSources = ["manual", "csv_import", "omr", "reevaluation"];

    public static bool IsValidQuestionType(string? questionType) =>
        !string.IsNullOrWhiteSpace(questionType)
        && (AllowedQuestionTypes.Contains(questionType.Trim().ToLowerInvariant(), StringComparer.Ordinal)
            || questionType.Trim().Equals("MCQ", StringComparison.OrdinalIgnoreCase));

    public static bool CanTransition(ExamStatus from, ExamStatus to) => (from, to) switch
    {
        (ExamStatus.Draft, ExamStatus.Scheduled) => true,
        (ExamStatus.Scheduled, ExamStatus.InProgress) => true,
        (ExamStatus.InProgress, ExamStatus.MarksEntry) => true,
        (ExamStatus.MarksEntry, ExamStatus.InReview) => true,
        (ExamStatus.InReview, ExamStatus.MarksEntry) => true, // Return for correction
        (ExamStatus.InReview, ExamStatus.Approved) => true,
        (ExamStatus.Approved, ExamStatus.Published) => true,
        _ => false
    };

    public static bool CanEditMarksDirectly(ExamStatus status) =>
        status is ExamStatus.Draft or ExamStatus.Scheduled or ExamStatus.InProgress or ExamStatus.MarksEntry or ExamStatus.InReview;

    public static bool CanDecideReevaluation(ReevaluationStatus status, Guid requestedByUserId, Guid reviewerUserId) =>
        status is ReevaluationStatus.Pending or ReevaluationStatus.UnderReview
        && requestedByUserId != reviewerUserId;

    public static bool IsMarkWithinRange(decimal? marks, bool isAbsent, decimal maxMarks)
    {
        if (isAbsent) { return true; }
        return marks.HasValue && marks.Value >= 0m && marks.Value <= maxMarks;
    }

    public static (int Correct, int Incorrect, int Unanswered, decimal Positive, decimal Negative, decimal Final) ScoreOmrResponses(
        IReadOnlyDictionary<string, string> studentResponses,
        IReadOnlyDictionary<string, string> answerKey,
        decimal positivePerCorrect,
        decimal negativePerWrong,
        decimal maxMarks)
    {
        int correct = 0, incorrect = 0, unanswered = 0;

        foreach (var (questionNo, expectedRaw) in answerKey)
        {
            if (!studentResponses.TryGetValue(questionNo, out var givenRaw) || string.IsNullOrWhiteSpace(givenRaw))
            {
                unanswered++;
                continue;
            }

            string expected = NormalizeAnswer(expectedRaw);
            string given = NormalizeAnswer(givenRaw);
            if (string.Equals(expected, given, StringComparison.OrdinalIgnoreCase))
            {
                correct++;
            }
            else
            {
                incorrect++;
            }
        }

        decimal pos = decimal.Round(correct * Math.Max(0m, positivePerCorrect), 4, MidpointRounding.ToEven);
        decimal neg = decimal.Round(incorrect * Math.Max(0m, negativePerWrong), 4, MidpointRounding.ToEven);
        decimal finalScore = decimal.Round(Math.Clamp(pos - neg, 0m, maxMarks), 4, MidpointRounding.ToEven);
        return (correct, incorrect, unanswered, pos, neg, finalScore);
    }

    public static string NormalizeAnswer(string value)
    {
        string trimmed = value.Trim();
        if (trimmed.Contains(',', StringComparison.Ordinal))
        {
            var tokens = trimmed.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(t => t.ToUpperInvariant())
                .OrderBy(t => t, StringComparer.Ordinal);
            return string.Join(",", tokens);
        }

        if (decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal num))
        {
            return num.ToString("0.####", CultureInfo.InvariantCulture);
        }

        return trimmed.ToUpperInvariant();
    }

    public static Dictionary<string, string> ParseAnswerKeyJson(string answerKeyJson)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using var doc = JsonDocument.Parse(answerKeyJson);
        if (doc.RootElement.ValueKind != JsonValueKind.Object)
        {
            return result;
        }

        foreach (var prop in doc.RootElement.EnumerateObject())
        {
            result[prop.Name.Trim()] = prop.Value.ValueKind switch
            {
                JsonValueKind.Array => string.Join(",", prop.Value.EnumerateArray().Select(e => e.ToString())),
                JsonValueKind.String => prop.Value.GetString() ?? string.Empty,
                _ => prop.Value.ToString()
            };
        }

        return result;
    }

    public static string BuildResultCacheKey(Guid tenantId, Guid examId, Guid studentId) =>
        $"exam:result:{tenantId:D}:{examId:D}:{studentId:D}";

    public static string BuildAnalyticsCacheKey(Guid tenantId, Guid examId) =>
        $"exam:analytics:{tenantId:D}:{examId:D}";
}

/// <summary>
/// Parses CSV and JSON structured OMR scanner exports (never fakes image/OCR parsing).
/// CSV format: rollNumber,q1,q2,... or rollNumber,answersJson.
/// </summary>
public sealed class StructuredOmrImportAdapter : IOmrImportAdapter
{
    public IReadOnlyList<OmrEvaluationRow> EvaluateStructuredPayload(
        string payloadContent,
        string format,
        string answerKeyJson,
        decimal positiveMarks,
        decimal negativeMarks,
        decimal maxMarks)
    {
        var answerKey = ExamDomainRules.ParseAnswerKeyJson(answerKeyJson);
        if (answerKey.Count == 0)
        {
            throw new InvalidOperationException("Answer key JSON must contain at least one question entry.");
        }

        var rows = new List<OmrEvaluationRow>();
        if (string.Equals(format, "json", StringComparison.OrdinalIgnoreCase))
        {
            using var doc = JsonDocument.Parse(payloadContent);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidOperationException("JSON OMR payload must be an array of { rollNumber, responses } objects.");
            }

            foreach (var item in doc.RootElement.EnumerateArray())
            {
                string roll = item.GetProperty("rollNumber").GetString()?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(roll)) { continue; }
                var responses = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (item.TryGetProperty("responses", out var respObj) && respObj.ValueKind == JsonValueKind.Object)
                {
                    foreach (var p in respObj.EnumerateObject())
                    {
                        responses[p.Name.Trim()] = p.Value.ToString();
                    }
                }
                var scored = ExamDomainRules.ScoreOmrResponses(responses, answerKey, positiveMarks, negativeMarks, maxMarks);
                rows.Add(new OmrEvaluationRow(roll, scored.Correct, scored.Incorrect, scored.Unanswered, scored.Positive, scored.Negative, scored.Final));
            }
            return rows;
        }

        // CSV structured format: header = rollNumber,1,2,3,... (or Q1,Q2,...)
        string[] lines = payloadContent.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length < 2)
        {
            throw new InvalidOperationException("CSV OMR payload requires a header row and at least one sheet row.");
        }

        string[] headers = lines[0].Split(',').Select(h => h.Trim()).ToArray();
        if (headers.Length < 2 || !headers[0].Equals("rollNumber", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("CSV OMR header must start with 'rollNumber' followed by question identifiers.");
        }

        for (int i = 1; i < lines.Length; i++)
        {
            string[] cols = lines[i].Split(',');
            if (cols.Length < 2) { continue; }
            string roll = cols[0].Trim();
            if (string.IsNullOrWhiteSpace(roll)) { continue; }
            var responses = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int c = 1; c < headers.Length && c < cols.Length; c++)
            {
                responses[headers[c]] = cols[c].Trim();
            }

            var scored = ExamDomainRules.ScoreOmrResponses(responses, answerKey, positiveMarks, negativeMarks, maxMarks);
            rows.Add(new OmrEvaluationRow(roll, scored.Correct, scored.Incorrect, scored.Unanswered, scored.Positive, scored.Negative, scored.Final));
        }

        return rows;
    }
}
