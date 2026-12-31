using EduCare.Modules.Learning.Contracts;

namespace EduCare.Modules.Learning.Domain;

public static class LearningDomainRules
{
    public static readonly string[] AllowedLessonTypes = ["note", "file", "video_link", "mixed", "text"];

    public static readonly HashSet<string> AllowedVideoHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "youtube.com",
        "www.youtube.com",
        "m.youtube.com",
        "youtu.be",
        "vimeo.com",
        "www.vimeo.com",
        "player.vimeo.com"
    };

    public static (bool IsValid, string? SafeEmbedUrl, string? Error) ValidateVideoUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return (true, null, null);
        }

        string trimmed = url.Trim();
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            return (false, null, "Video URL must be a valid absolute HTTPS URL.");
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return (false, null, "Only HTTPS video URLs from approved providers are allowed.");
        }

        if (!AllowedVideoHosts.Contains(uri.Host))
        {
            return (false, null, $"Video host '{uri.Host}' is not in the approved provider allowlist (YouTube, Vimeo).");
        }

        // Convert to safe embed URL where applicable
        string embed = trimmed;
        if (uri.Host.Equals("youtu.be", StringComparison.OrdinalIgnoreCase))
        {
            string id = uri.AbsolutePath.Trim('/');
            if (!string.IsNullOrWhiteSpace(id)) { embed = $"https://www.youtube.com/embed/{id}"; }
        }
        else if (uri.Host.Contains("youtube.com", StringComparison.OrdinalIgnoreCase) && uri.AbsolutePath.Equals("/watch", StringComparison.OrdinalIgnoreCase))
        {
            var query = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
            var vParam = query.FirstOrDefault(p => p.StartsWith("v=", StringComparison.OrdinalIgnoreCase));
            if (vParam is not null) { embed = $"https://www.youtube.com/embed/{vParam[2..]}"; }
        }
        else if (uri.Host.EndsWith("vimeo.com", StringComparison.OrdinalIgnoreCase) && !uri.Host.StartsWith("player.", StringComparison.OrdinalIgnoreCase))
        {
            string id = uri.AbsolutePath.Trim('/');
            if (id.All(char.IsDigit) && id.Length > 0) { embed = $"https://player.vimeo.com/video/{id}"; }
        }

        return (true, embed, null);
    }

    public static bool CanStudentAccessCourse(CourseStatus status, bool isPublished) =>
        isPublished || status == CourseStatus.Published;

    public static decimal ComputeCourseCompletionPercentage(int completedPublishedLessons, int totalPublishedLessons)
    {
        if (totalPublishedLessons <= 0) { return 0m; }
        int clamped = Math.Clamp(completedPublishedLessons, 0, totalPublishedLessons);
        return decimal.Round(((decimal)clamped / totalPublishedLessons) * 100m, 2, MidpointRounding.ToEven);
    }

    public static (bool Allowed, bool IsLate, string? ErrorCode, string? Message) EvaluateSubmissionWindow(
        AssignmentStatus status,
        DateTimeOffset dueAtUtc,
        bool allowLateSubmission,
        DateTimeOffset nowUtc)
    {
        if (status != AssignmentStatus.Published)
        {
            return (false, false, "INVALID_ASSIGNMENT_STATE", "Only published assignments accept student submissions.");
        }

        if (nowUtc > dueAtUtc)
        {
            if (!allowLateSubmission)
            {
                return (false, true, "LATE_SUBMISSION_BLOCKED", "The assignment deadline has passed and late submissions are disabled.");
            }
            return (true, true, null, null);
        }

        return (true, false, null, null);
    }

    public static bool CanResubmit(string currentStatus) =>
        !string.Equals(currentStatus, "Graded", StringComparison.OrdinalIgnoreCase);

    public static bool IsValidGrade(decimal marksAwarded, decimal maxMarks) =>
        marksAwarded >= 0m && marksAwarded <= maxMarks;

    public static bool CanTransitionDoubt(DoubtStatus from, DoubtStatus to)
    {
        if (from == to) { return true; }
        return (from, to) switch
        {
            (DoubtStatus.Open, DoubtStatus.Answered) => true,
            (DoubtStatus.Open, DoubtStatus.Resolved) => true,
            (DoubtStatus.Open, DoubtStatus.Closed) => true,
            (DoubtStatus.Answered, DoubtStatus.Open) => true,
            (DoubtStatus.Answered, DoubtStatus.Resolved) => true,
            (DoubtStatus.Answered, DoubtStatus.Closed) => true,
            (DoubtStatus.Resolved, DoubtStatus.Closed) => true,
            (DoubtStatus.Resolved, DoubtStatus.Open) => true,
            _ => false
        };
    }

    public static string BuildCourseCacheKey(Guid tenantId, Guid courseId) =>
        $"lms:course:{tenantId:D}:{courseId:D}";

    public static string BuildProgressCacheKey(Guid tenantId, Guid studentId, Guid courseId) =>
        $"lms:progress:{tenantId:D}:{studentId:D}:{courseId:D}";
}
