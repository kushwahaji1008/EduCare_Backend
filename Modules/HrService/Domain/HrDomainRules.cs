using EduCare.Modules.Hr.Contracts;

namespace EduCare.Modules.Hr.Domain;

public sealed record DefaultLeaveTypeSpec(string Code, string Name, decimal AnnualQuotaDays, bool IsPaid, decimal CarryForwardLimitDays, string Description);

public static class HrDomainRules
{
    public static readonly IReadOnlyList<DefaultLeaveTypeSpec> DefaultLeaveTypes =
    [
        new("CL", "Casual Leave", 12m, true, 0m, "Short-notice personal or casual absences"),
        new("SL", "Sick Leave", 10m, true, 5m, "Medical illness and recovery"),
        new("EL", "Earned Leave", 15m, true, 30m, "Accrued annual privilege leave"),
        new("LWP", "Leave Without Pay", 0m, false, 0m, "Unpaid approved absence")
    ];

    public static string? MaskBankAccount(string? last4) =>
        string.IsNullOrWhiteSpace(last4) ? null : $"XXXX-XXXX-{last4.Trim()}";

    public static string? MaskPan(string? last4) =>
        string.IsNullOrWhiteSpace(last4) ? null : $"XXXXXX{last4.Trim().ToUpperInvariant()}";

    public static string? MaskIfsc(string? last4) =>
        string.IsNullOrWhiteSpace(last4) ? null : $"XXXXXXX{last4.Trim().ToUpperInvariant()}";

    public static string ExtractLast4(string value)
    {
        string trimmed = value.Trim();
        return trimmed.Length >= 4 ? trimmed[^4..] : trimmed;
    }

    public static bool IsOvernightShift(TimeOnly startTime, TimeOnly endTime) =>
        endTime <= startTime;

    public static decimal ComputeAvailableLeaveBalance(decimal allocatedDays, decimal carryForwardDays, decimal usedDays, decimal pendingDays) =>
        Math.Max(0m, decimal.Round((allocatedDays + carryForwardDays) - usedDays - pendingDays, 2));

    public static bool DatesOverlap(DateOnly aStart, DateOnly aEnd, DateOnly bStart, DateOnly bEnd) =>
        aStart <= bEnd && bStart <= aEnd;

    public static (bool IsValid, decimal NormalizedDays, string? ErrorCode, string? Message) ValidateLeaveApplication(
        DateOnly startDate,
        DateOnly endDate,
        bool isHalfDay,
        decimal requestedDays)
    {
        if (endDate < startDate)
        {
            return (false, 0m, "INVALID_LEAVE_DATES", "End date cannot be earlier than start date.");
        }

        if (isHalfDay)
        {
            if (startDate != endDate)
            {
                return (false, 0m, "INVALID_HALF_DAY_RANGE", "Half-day leave must start and end on the same date.");
            }
            return (true, 0.5m, null, null);
        }

        decimal spanDays = (endDate.DayNumber - startDate.DayNumber) + 1;
        decimal effectiveDays = requestedDays > 0m ? decimal.Round(requestedDays, 2) : spanDays;
        if (effectiveDays <= 0m || effectiveDays > spanDays)
        {
            return (false, 0m, "INVALID_LEAVE_DAYS", $"Leave days must be between 0.5 and {spanDays}.");
        }

        return (true, effectiveDays, null, null);
    }

    public static bool CanDecideLeave(LeaveStatus currentStatus) =>
        currentStatus == LeaveStatus.Pending;

    public static bool IsSelfApproval(Guid? employeeLinkedUserId, Guid actorUserId) =>
        employeeLinkedUserId.HasValue && employeeLinkedUserId.Value == actorUserId;

    public static string BuildEmployeeCacheKey(Guid tenantId, Guid employeeId) =>
        $"hr:employee:{tenantId:D}:{employeeId:D}";

    public static string BuildLeaveBalanceCacheKey(Guid tenantId, Guid employeeId, int year) =>
        $"hr:leave_balance:{tenantId:D}:{employeeId:D}:{year}";
}
