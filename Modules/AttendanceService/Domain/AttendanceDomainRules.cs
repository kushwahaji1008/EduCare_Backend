using System.Security.Cryptography;
using System.Text;
using EduCare.Modules.Attendance.Contracts;

namespace EduCare.Modules.Attendance.Domain;

public static class AttendanceDomainRules
{
    public const string SessionDraft = "draft";
    public const string SessionSubmitted = "submitted";
    public const string SessionLocked = "locked";

    public static string NormalizeScopeType(AttendanceSessionType type, string? explicitScopeType, Guid? sectionId, Guid? batchId)
    {
        if (!string.IsNullOrWhiteSpace(explicitScopeType))
        {
            return explicitScopeType.Trim().ToLowerInvariant() switch
            {
                "section" => "section",
                "batch" => "batch",
                "event" => "event",
                _ => sectionId.HasValue ? "section" : batchId.HasValue ? "batch" : "event"
            };
        }

        if (sectionId.HasValue) { return "section"; }
        if (batchId.HasValue || type == AttendanceSessionType.Batch) { return "batch"; }
        return "event";
    }

    public static bool CanDirectlyEditSession(string status, bool isLocked) =>
        !isLocked && !string.Equals(status, SessionLocked, StringComparison.OrdinalIgnoreCase);

    public static bool CanDecideCorrection(string currentDecisionStatus, Guid requestedByUserId, Guid approverUserId) =>
        string.Equals(currentDecisionStatus, "Pending", StringComparison.OrdinalIgnoreCase)
        && requestedByUserId != approverUserId;

    public static string HashApiKey(string rawKey) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(rawKey.Trim())));

    public static bool ConstantTimeHashEquals(string expectedHashHex, string suppliedRawKey)
    {
        if (string.IsNullOrWhiteSpace(expectedHashHex) || string.IsNullOrWhiteSpace(suppliedRawKey))
        {
            return false;
        }

        byte[] a = Encoding.ASCII.GetBytes(expectedHashHex.Trim().ToLowerInvariant());
        byte[] b = Encoding.ASCII.GetBytes(HashApiKey(suppliedRawKey));
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
    }

    public static long ComputeDedupeBucket(DateTimeOffset punchTimestampUtc, int bucketSeconds = 300) =>
        punchTimestampUtc.ToUnixTimeSeconds() / Math.Max(1, bucketSeconds);

    public static string BuildSummaryCacheKey(Guid tenantId, Guid studentId, Guid? academicSessionId) =>
        $"attendance:summary:{tenantId:D}:{studentId:D}:{(academicSessionId.HasValue ? academicSessionId.Value.ToString("D") : "all")}";

    public static string BuildDeviceDedupeKey(Guid deviceId, string externalUserId, long bucket) =>
        $"attendance:device:dedupe:{deviceId:D}:{externalUserId.Trim().ToLowerInvariant()}:{bucket}";

    public static AttendanceStatus ResolveEmployeeCheckInStatus(int lateMinutes, bool isOnLeave)
    {
        if (isOnLeave) { return AttendanceStatus.Leave; }
        return lateMinutes > 0 ? AttendanceStatus.Late : AttendanceStatus.Present;
    }

    public static decimal ComputeStaffPresentEquivalent(IReadOnlyCollection<AttendanceStatus> statuses)
    {
        decimal total = 0m;
        foreach (var s in statuses)
        {
            total += s switch
            {
                AttendanceStatus.Present or AttendanceStatus.Late or AttendanceStatus.Leave or AttendanceStatus.Excused => 1.0m,
                AttendanceStatus.HalfDay => 0.5m,
                _ => 0m
            };
        }
        return total;
    }
}
