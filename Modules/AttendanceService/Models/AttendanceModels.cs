using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.BuildingBlocks.Infrastructure.Context;
using EduCore.Modules.Attendance.Contracts;
using EduCore.Modules.Attendance.Domain;
using EduCore.Modules.Attendance.Persistence;

namespace EduCore.Modules.Attendance.Models;

public sealed record UpdateAttendancePolicyRequest(decimal ShortageThresholdPercent, int CorrectionWindowDays, decimal LatePresentWeight, decimal HalfDayPresentWeight, bool CountExcusedAsPresent);

public sealed record CreateAttendanceSessionRequest(Guid BranchId, AttendanceSessionType SessionType, DateOnly SessionDate, Guid? SectionId, Guid? BatchId, Guid? TimetableEntryId, string? EventName);

public sealed record MarkAttendanceItem(Guid StudentId, AttendanceStatus Status, string? Remarks);

public sealed record MarkAttendanceRequest(IReadOnlyList<MarkAttendanceItem> Entries);

public sealed record RequestCorrectionRequest(Guid StudentAttendanceId, AttendanceStatus AfterStatus, string? AfterRemarks, string Reason);

public sealed record DecideCorrectionRequest(bool Approve, string? Remarks);

public sealed record EmployeeCheckInOutRequest(Guid BranchId, Guid EmployeeId, DateOnly WorkDate, DateTimeOffset? CheckedInAtUtc, DateTimeOffset? CheckedOutAtUtc, int LateMinutes, int EarlyLeaveMinutes);

public sealed record RegisterDeviceRequest(Guid BranchId, string DeviceCode, string DeviceType, string Label);

public sealed record DeviceSyncEntry(Guid AttendanceSessionId, Guid StudentId, AttendanceStatus Status, string? Remarks);

public sealed record DeviceSyncRequest(string TenantSlug, IReadOnlyList<DeviceSyncEntry> Entries);
