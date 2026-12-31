using System.Text.Json;
using System.Text.RegularExpressions;
using EduCare.Modules.Crm.Contracts;

namespace EduCare.Modules.Crm.Domain;

/// <summary>
/// Pure domain rules for AdmissionsService: phone normalization, lead/application state
/// transition validation, explainable lead scoring, and smart assignment helpers.
/// Zero infrastructure dependencies.
/// </summary>
public static partial class AdmissionDomainRules
{
    [GeneratedRegex(@"[^\d+]", RegexOptions.Compiled)]
    private static partial Regex NonDialCharsRegex();

    [GeneratedRegex(@"\D", RegexOptions.Compiled)]
    private static partial Regex NonDigitRegex();

    public static readonly string[] DefaultLostReasons =
    [
        "Fee too high",
        "Chose competitor",
        "Location / transport issue",
        "Timing mismatch",
        "Not reachable",
        "Postponed to next session",
        "Not eligible",
        "Other"
    ];

    public static readonly string[] DefaultFollowUpOutcomes =
    [
        "Interested",
        "Call back requested",
        "Demo requested",
        "Application requested",
        "Fee discussion needed",
        "No answer / Busy",
        "Not interested"
    ];

    public static readonly string[] DocumentCategories =
    [
        "identity_proof",
        "transfer_certificate",
        "photograph",
        "marksheet",
        "birth_certificate",
        "address_proof",
        "other"
    ];

    /// <summary>
    /// Normalizes phone numbers into a deterministic comparable key inside a tenant.
    /// Keeps digits only; strips leading India country code '91' / '0' for 10-digit mobile numbers
    /// while preserving full international numbers (>10 digits).
    /// </summary>
    public static string NormalizePhone(string? rawPhone)
    {
        if (string.IsNullOrWhiteSpace(rawPhone))
        {
            return string.Empty;
        }

        string trimmed = NonDialCharsRegex().Replace(rawPhone.Trim(), string.Empty);
        string digits = NonDigitRegex().Replace(trimmed, string.Empty);
        if (digits.Length == 12 && digits.StartsWith("91", StringComparison.Ordinal))
        {
            return digits[2..];
        }

        if (digits.Length == 11 && digits.StartsWith('0'))
        {
            return digits[1..];
        }

        return digits;
    }

    public static bool IsValidLeadTransition(LeadStatus from, LeadStatus to)
    {
        if (from == to)
        {
            return true;
        }

        if (from == LeadStatus.Converted)
        {
            return false; // Terminal once enrolled.
        }

        if (from is LeadStatus.Lost or LeadStatus.Withdrawn)
        {
            // Allow reopening a Lost/Withdrawn lead strictly back to New/Contacted.
            return to is LeadStatus.New or LeadStatus.Contacted;
        }

        return to switch
        {
            LeadStatus.New => false,
            LeadStatus.Contacted => from is LeadStatus.New or LeadStatus.FollowUpScheduled or LeadStatus.DemoScheduled,
            LeadStatus.FollowUpScheduled => from is LeadStatus.New or LeadStatus.Contacted or LeadStatus.DemoScheduled or LeadStatus.DemoAttended or LeadStatus.Qualified,
            LeadStatus.DemoScheduled => from is LeadStatus.New or LeadStatus.Contacted or LeadStatus.FollowUpScheduled or LeadStatus.Qualified or LeadStatus.DemoAttended,
            LeadStatus.DemoAttended => from is LeadStatus.DemoScheduled or LeadStatus.Contacted or LeadStatus.FollowUpScheduled,
            LeadStatus.Qualified => from is LeadStatus.Contacted or LeadStatus.FollowUpScheduled or LeadStatus.DemoScheduled or LeadStatus.DemoAttended,
            LeadStatus.Applied => from is LeadStatus.New or LeadStatus.Contacted or LeadStatus.FollowUpScheduled or LeadStatus.DemoScheduled or LeadStatus.DemoAttended or LeadStatus.Qualified,
            LeadStatus.Converted => from == LeadStatus.Applied,
            LeadStatus.Lost => true,
            LeadStatus.Withdrawn => true,
            _ => false
        };
    }

    public static bool IsValidAdmissionTransition(AdmissionStatus from, AdmissionStatus to)
    {
        if (from == to)
        {
            return true;
        }

        if (from is AdmissionStatus.Enrolled or AdmissionStatus.Rejected)
        {
            // Rejected applications may only be reopened back to UnderReview or Withdrawn explicitly? No, terminal except Enrolled is strictly immutable.
            return from == AdmissionStatus.Rejected && to == AdmissionStatus.UnderReview;
        }

        if (from == AdmissionStatus.Withdrawn)
        {
            return false; // Withdrawn cannot be approved or enrolled.
        }

        return (from, to) switch
        {
            (AdmissionStatus.Draft, AdmissionStatus.Submitted) => true,
            (AdmissionStatus.Draft, AdmissionStatus.Withdrawn) => true,
            (AdmissionStatus.Submitted, AdmissionStatus.UnderReview) => true,
            (AdmissionStatus.Submitted, AdmissionStatus.DocumentsSubmitted) => true,
            (AdmissionStatus.Submitted, AdmissionStatus.DocumentsVerified) => true,
            (AdmissionStatus.Submitted, AdmissionStatus.DocsRequested) => true,
            (AdmissionStatus.Submitted, AdmissionStatus.Waitlisted) => true,
            (AdmissionStatus.Submitted, AdmissionStatus.Approved) => true,
            (AdmissionStatus.Submitted, AdmissionStatus.Rejected) => true,
            (AdmissionStatus.Submitted, AdmissionStatus.Withdrawn) => true,
            (AdmissionStatus.DocumentsSubmitted, AdmissionStatus.DocumentsVerified) => true,
            (AdmissionStatus.DocumentsSubmitted, AdmissionStatus.DocsRequested) => true,
            (AdmissionStatus.DocumentsSubmitted, AdmissionStatus.UnderReview) => true,
            (AdmissionStatus.DocumentsSubmitted, AdmissionStatus.Withdrawn) => true,
            (AdmissionStatus.DocumentsVerified, AdmissionStatus.UnderReview) => true,
            (AdmissionStatus.DocumentsVerified, AdmissionStatus.Approved) => true,
            (AdmissionStatus.DocumentsVerified, AdmissionStatus.Waitlisted) => true,
            (AdmissionStatus.DocumentsVerified, AdmissionStatus.Rejected) => true,
            (AdmissionStatus.DocumentsVerified, AdmissionStatus.Withdrawn) => true,
            (AdmissionStatus.DocsRequested, AdmissionStatus.DocumentsSubmitted) => true,
            (AdmissionStatus.DocsRequested, AdmissionStatus.Submitted) => true,
            (AdmissionStatus.DocsRequested, AdmissionStatus.UnderReview) => true,
            (AdmissionStatus.DocsRequested, AdmissionStatus.Withdrawn) => true,
            (AdmissionStatus.UnderReview, AdmissionStatus.DocumentsVerified) => true,
            (AdmissionStatus.UnderReview, AdmissionStatus.DocsRequested) => true,
            (AdmissionStatus.UnderReview, AdmissionStatus.Waitlisted) => true,
            (AdmissionStatus.UnderReview, AdmissionStatus.Approved) => true,
            (AdmissionStatus.UnderReview, AdmissionStatus.Rejected) => true,
            (AdmissionStatus.UnderReview, AdmissionStatus.Withdrawn) => true,
            (AdmissionStatus.Waitlisted, AdmissionStatus.UnderReview) => true,
            (AdmissionStatus.Waitlisted, AdmissionStatus.Approved) => true,
            (AdmissionStatus.Waitlisted, AdmissionStatus.Rejected) => true,
            (AdmissionStatus.Waitlisted, AdmissionStatus.Withdrawn) => true,
            (AdmissionStatus.Approved, AdmissionStatus.Enrolled) => true,
            (AdmissionStatus.Approved, AdmissionStatus.Withdrawn) => true,
            _ => false
        };
    }

    public static bool HasTimeOverlap(DateTimeOffset startA, DateTimeOffset endA, DateTimeOffset startB, DateTimeOffset endB)
        => startA < endB && startB < endA;

    public sealed record ScoreBreakdownItem(string Factor, int Points, string Reason);
    public sealed record LeadScoreResult(int Score, string Band, IReadOnlyList<ScoreBreakdownItem> Factors, string BreakdownJson);

    public sealed record ScoringWeights(
        int ReferralSource = 20,
        int WalkInSource = 25,
        int WebsiteSource = 15,
        int HighPriorityBonus = 15,
        int ProgramSpecified = 10,
        int FollowUpPointEach = 5,
        int MaxFollowUpPoints = 20,
        int DemoAttendedBonus = 25,
        int ApplicationStartedBonus = 30,
        int StalePenaltyAfterDays = 7,
        int StalePenaltyPoints = -15,
        int HotThreshold = 70,
        int WarmThreshold = 40);

    public static LeadScoreResult ComputeLeadScore(
        string? sourceCode,
        LeadPriority priority,
        string? targetProgram,
        LeadStatus status,
        int completedFollowUps,
        bool attendedDemo,
        bool hasStartedApplication,
        DateTimeOffset? lastContactedAtUtc,
        DateTimeOffset utcNow,
        ScoringWeights? customWeights = null)
    {
        var w = customWeights ?? new ScoringWeights();
        var factors = new List<ScoreBreakdownItem>();
        int total = 0;

        string src = (sourceCode ?? string.Empty).Trim().ToUpperInvariant();
        if (src.Contains("WALK", StringComparison.Ordinal))
        {
            total += w.WalkInSource;
            factors.Add(new("Source", w.WalkInSource, "Walk-in enquiry shows strong intent"));
        }
        else if (src.Contains("REF", StringComparison.Ordinal))
        {
            total += w.ReferralSource;
            factors.Add(new("Source", w.ReferralSource, "Referral source"));
        }
        else
        {
            total += w.WebsiteSource;
            factors.Add(new("Source", w.WebsiteSource, "Standard inbound enquiry"));
        }

        if (priority is LeadPriority.High or LeadPriority.Urgent)
        {
            total += w.HighPriorityBonus;
            factors.Add(new("Priority", w.HighPriorityBonus, $"Priority marked {priority}"));
        }

        if (!string.IsNullOrWhiteSpace(targetProgram))
        {
            total += w.ProgramSpecified;
            factors.Add(new("Program", w.ProgramSpecified, "Specific course/class interest provided"));
        }

        int fuPts = Math.Min(w.MaxFollowUpPoints, Math.Max(0, completedFollowUps) * w.FollowUpPointEach);
        if (fuPts > 0)
        {
            total += fuPts;
            factors.Add(new("Engagement", fuPts, $"{completedFollowUps} follow-up(s) logged"));
        }

        if (attendedDemo || status == LeadStatus.DemoAttended)
        {
            total += w.DemoAttendedBonus;
            factors.Add(new("Demo", w.DemoAttendedBonus, "Attended demo/trial class"));
        }

        if (hasStartedApplication || status is LeadStatus.Applied or LeadStatus.Converted)
        {
            total += w.ApplicationStartedBonus;
            factors.Add(new("Application", w.ApplicationStartedBonus, "Application started"));
        }

        if (lastContactedAtUtc.HasValue && (utcNow - lastContactedAtUtc.Value).TotalDays >= w.StalePenaltyAfterDays
            && status is not (LeadStatus.Converted or LeadStatus.Lost or LeadStatus.Withdrawn))
        {
            total += w.StalePenaltyPoints;
            factors.Add(new("Recency", w.StalePenaltyPoints, $"No contact in {(int)(utcNow - lastContactedAtUtc.Value).TotalDays} day(s)"));
        }

        int clamped = Math.Clamp(total, 0, 100);
        string band = clamped >= w.HotThreshold ? "Hot" : clamped >= w.WarmThreshold ? "Warm" : "Cold";
        return new LeadScoreResult(clamped, band, factors, JsonSerializer.Serialize(factors));
    }

    public static string EscapeCsvCell(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        // Prevent spreadsheet formula injection (CWE-1236)
        string safe = value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r'
            ? "'" + value
            : value;

        if (safe.IndexOfAny([',', '"', '\n', '\r']) >= 0)
        {
            return "\"" + safe.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
        }

        return safe;
    }
}
