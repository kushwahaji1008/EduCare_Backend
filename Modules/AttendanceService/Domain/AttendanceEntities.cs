using System.Text.Json.Serialization;
using EduCare.Modules.Attendance.Contracts;

namespace EduCare.Modules.Attendance.Domain;

public sealed class AttendancePolicy
{
    public Guid TenantId { get; init; }
    public decimal ShortageThresholdPercent { get; set; } = 75.00m;
    public int CorrectionWindowDays { get; set; } = 7;
    public decimal LatePresentWeight { get; set; } = 1.00m;
    public decimal HalfDayPresentWeight { get; set; } = 0.50m;
    public bool CountExcusedAsPresent { get; set; } = true;
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class AttendanceSession
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid? AcademicSessionId { get; set; }
    public AttendanceSessionType SessionType { get; set; } = AttendanceSessionType.Daily;
    public DateOnly SessionDate { get; set; }
    public string ScopeType { get; set; } = "section"; // section, batch, event
    public Guid? ScopeId { get; set; }
    public Guid? SectionId { get; set; }
    public Guid? BatchId { get; set; }
    public Guid? PeriodId { get; set; }
    public Guid? TimetableEntryId { get; set; }
    public string? EventName { get; set; }
    public Guid CreatedByUserId { get; set; }
    public string Status { get; set; } = "draft"; // draft, submitted, locked
    public bool IsLocked { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;

    public ICollection<StudentAttendance> Entries { get; init; } = [];
}

public sealed class StudentAttendance
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid AttendanceSessionId { get; set; }
    public Guid StudentId { get; set; }
    public AttendanceStatus Status { get; set; } = AttendanceStatus.Present;
    public string? Remarks { get; set; }
    public Guid MarkedByUserId { get; set; }
    public string Source { get; set; } = "manual"; // manual, qr, rfid, biometric, correction
    public DateTimeOffset MarkedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }

    [JsonIgnore]
    public AttendanceSession? Session { get; set; }
}

public sealed class AttendanceCorrection
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid StudentAttendanceId { get; set; }
    public Guid? StudentId { get; set; }
    public Guid RequestedByUserId { get; set; }
    public AttendanceStatus BeforeStatus { get; set; }
    public AttendanceStatus AfterStatus { get; set; }
    public string? BeforeRemarks { get; set; }
    public string? AfterRemarks { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending"; // Pending, Approved, Rejected
    public Guid? ApproverUserId { get; set; }
    public string? ApproverRemarks { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }

    [JsonIgnore]
    public StudentAttendance? StudentAttendance { get; set; }
}

public sealed class EmployeeAttendance
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid EmployeeId { get; set; }
    public DateOnly WorkDate { get; set; }
    public DateTimeOffset? CheckedInAtUtc { get; set; }
    public DateTimeOffset? CheckedOutAtUtc { get; set; }
    public int LateMinutes { get; set; }
    public int EarlyLeaveMinutes { get; set; }
    public bool IsOnApprovedLeave { get; set; }
    public AttendanceStatus Status { get; set; } = AttendanceStatus.Present;
    public string Source { get; set; } = "manual";
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class AttendanceDevice
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public string DeviceCode { get; set; } = string.Empty;
    public string DeviceType { get; set; } = "QR"; // QR, RFID, Biometric
    public string Label { get; set; } = string.Empty;
    public string EncryptedSharedSecret { get; set; } = string.Empty;
    public Guid? ApiKeyId { get; set; }
    public string? ApiKeyHash { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset? LastSyncAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
}

public sealed class AttendanceSyncLog
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid DeviceId { get; set; }
    public int ReceivedCount { get; set; }
    public int AcceptedCount { get; set; }
    public int DuplicateCount { get; set; }
    public int RejectedCount { get; set; }
    public string Status { get; set; } = "Succeeded";
    public string? ErrorSummary { get; set; }
    public string? ErrorSummaryJson { get; set; }
    public DateTimeOffset SyncedAtUtc { get; set; }
}

public sealed record AttendanceSummaryResult(
    int TotalSessions,
    int PresentCount,
    int AbsentCount,
    int LateCount,
    int HalfDayCount,
    int ExcusedCount,
    int LeaveCount,
    decimal WeightedPercentage,
    bool IsBelowThreshold);

/// <summary>
/// Pure calculation engine for student attendance percentage and shortage detection (FR-ATT-005).
/// </summary>
public static class AttendanceSummaryCalculator
{
    public static AttendanceSummaryResult Calculate(
        IReadOnlyCollection<AttendanceStatus> statuses,
        decimal shortageThresholdPercent = 75.00m,
        decimal lateWeight = 1.00m,
        decimal halfDayWeight = 0.50m,
        bool countExcusedAsPresent = true)
    {
        if (statuses.Count == 0)
        {
            return new AttendanceSummaryResult(0, 0, 0, 0, 0, 0, 0, 100.00m, false);
        }

        int present = statuses.Count(s => s == AttendanceStatus.Present);
        int absent = statuses.Count(s => s == AttendanceStatus.Absent);
        int late = statuses.Count(s => s == AttendanceStatus.Late);
        int halfDay = statuses.Count(s => s == AttendanceStatus.HalfDay);
        int excused = statuses.Count(s => s == AttendanceStatus.Excused);
        int leave = statuses.Count(s => s == AttendanceStatus.Leave);

        decimal weighted = present
            + (late * lateWeight)
            + (halfDay * halfDayWeight)
            + (countExcusedAsPresent ? excused : 0);

        decimal pct = decimal.Round(weighted * 100m / statuses.Count, 2, MidpointRounding.ToEven);
        return new AttendanceSummaryResult(
            statuses.Count, present, absent, late, halfDay, excused, leave, pct, pct < shortageThresholdPercent);
    }
}
