using EduCare.Modules.Attendance.Contracts;
using FluentValidation;

namespace EduCare.Modules.Attendance.Models;

public sealed record UpdateAttendancePolicyRequest(
    decimal ShortageThresholdPercent,
    int CorrectionWindowDays,
    decimal LatePresentWeight,
    decimal HalfDayPresentWeight,
    bool CountExcusedAsPresent);

public sealed record CreateAttendanceSessionRequest(
    Guid BranchId,
    AttendanceSessionType SessionType,
    DateOnly SessionDate,
    Guid? SectionId = null,
    Guid? BatchId = null,
    Guid? TimetableEntryId = null,
    string? EventName = null,
    Guid? AcademicSessionId = null,
    string? ScopeType = null,
    Guid? ScopeId = null,
    Guid? PeriodId = null);

public sealed record MarkAttendanceItem(Guid StudentId, AttendanceStatus Status, string? Remarks = null);

public sealed record MarkAttendanceRequest(
    IReadOnlyList<MarkAttendanceItem> Entries,
    bool Submit = false,
    bool Lock = false);

public sealed record RequestCorrectionRequest(
    Guid StudentAttendanceId,
    AttendanceStatus AfterStatus,
    string? AfterRemarks,
    string Reason);

public sealed record DecideCorrectionRequest(bool Approve, string? Remarks = null);

public sealed record EmployeeCheckInOutRequest(
    Guid BranchId,
    Guid EmployeeId,
    DateOnly WorkDate,
    DateTimeOffset? CheckedInAtUtc = null,
    DateTimeOffset? CheckedOutAtUtc = null,
    int LateMinutes = 0,
    int EarlyLeaveMinutes = 0,
    string? Source = null);

public sealed record EmployeePunchRequest(
    Guid BranchId,
    Guid? EmployeeId = null,
    DateOnly? WorkDate = null,
    string Source = "web",
    int LateMinutes = 0,
    int EarlyLeaveMinutes = 0);

public sealed record RegisterDeviceRequest(
    Guid BranchId,
    string DeviceCode,
    string DeviceType,
    string Label,
    Guid? ApiKeyId = null);

public sealed record DeviceSyncEntry(
    Guid AttendanceSessionId,
    Guid StudentId,
    AttendanceStatus Status,
    string? Remarks = null,
    DateTimeOffset? PunchedAtUtc = null);

public sealed record DeviceSyncRequest(string TenantSlug, IReadOnlyList<DeviceSyncEntry> Entries);

public sealed record ApiKeyDevicePunchItem(
    string ExternalUserId,
    Guid? AttendanceSessionId,
    Guid? StudentId,
    Guid? EmployeeId,
    AttendanceStatus Status,
    DateTimeOffset? PunchedAtUtc = null,
    string? Remarks = null);

public sealed record ApiKeyDeviceSyncRequest(
    string? TenantSlug,
    IReadOnlyList<ApiKeyDevicePunchItem> Punches);

public sealed class CreateAttendanceSessionValidator : AbstractValidator<CreateAttendanceSessionRequest>
{
    public CreateAttendanceSessionValidator()
    {
        RuleFor(x => x.BranchId).NotEmpty();
        RuleFor(x => x.EventName).MaximumLength(160);
    }
}

public sealed class RequestCorrectionValidator : AbstractValidator<RequestCorrectionRequest>
{
    public RequestCorrectionValidator()
    {
        RuleFor(x => x.StudentAttendanceId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.AfterRemarks).MaximumLength(500);
    }
}

public sealed class RegisterDeviceValidator : AbstractValidator<RegisterDeviceRequest>
{
    public RegisterDeviceValidator()
    {
        RuleFor(x => x.BranchId).NotEmpty();
        RuleFor(x => x.DeviceCode).NotEmpty().MaximumLength(80);
        RuleFor(x => x.DeviceType).NotEmpty().MaximumLength(24);
        RuleFor(x => x.Label).NotEmpty().MaximumLength(120);
    }
}
