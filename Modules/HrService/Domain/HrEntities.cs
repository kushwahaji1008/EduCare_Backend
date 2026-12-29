using System.Text.Json.Serialization;
using EduCore.Modules.Hr.Contracts;

namespace EduCore.Modules.Hr.Domain;

public sealed class Department
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public sealed class Designation
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public sealed class Employee
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid? LinkedUserId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid? DesignationId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public bool IsTeacher { get; set; }
    public DateOnly JoiningDate { get; set; }
    public EmployeeStatus Status { get; set; } = EmployeeStatus.Onboarding;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    public Department? Department { get; set; }
    public Designation? Designation { get; set; }
    public TeacherProfile? TeacherProfile { get; set; }
    public EmployeeCompensationRecord? Compensation { get; set; }
}

public sealed class TeacherProfile
{
    public Guid TenantId { get; set; }
    public Guid EmployeeId { get; init; }
    public string? Qualifications { get; set; }
    public string? SubjectSpecializations { get; set; }
    public int MaxPeriodsPerDay { get; set; } = 6;
    [JsonIgnore]
    public Employee? Employee { get; set; }
}

public sealed class EmployeeContract
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid EmployeeId { get; set; }
    public string ContractType { get; set; } = "Permanent"; // Permanent, Contract, Visiting
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string Status { get; set; } = "Active";
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class EmployeeDocument
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid EmployeeId { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string StorageObjectKey { get; set; } = string.Empty;
    public DateOnly? ExpiresOn { get; set; }
    public DateTimeOffset UploadedAtUtc { get; set; }
}

/// <summary>
/// Restricted compensation & bank details (FR-HR-003, SEC-DATA-002/004).
/// Bank account & IFSC are stored encrypted at rest via IDataProtection / ISecretProtector.
/// Ordinary endpoints return masked last-4 digits only; reveal requires step-up + audit log.
/// </summary>
public sealed class EmployeeCompensationRecord
{
    public Guid TenantId { get; set; }
    public Guid EmployeeId { get; init; }
    public string Currency { get; set; } = "INR";
    public decimal BaseMonthlySalary { get; set; } // numeric(19,4) — never float/double
    public string? EncryptedBankAccountNumber { get; set; }
    public string? BankAccountLast4 { get; set; }
    public string? EncryptedIfscCode { get; set; }
    public string? BankName { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public Guid UpdatedByUserId { get; set; }

    [JsonIgnore]

    public Employee? Employee { get; set; }
}

public sealed class EmployeeSeparation
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid EmployeeId { get; set; }
    public string SeparationType { get; set; } = "Resignation"; // Resignation, Termination, Retirement
    public DateOnly LastWorkingDate { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Status { get; set; } = "Initiated";
    public Guid InitiatedByUserId { get; set; }
    public DateTimeOffset InitiatedAtUtc { get; set; }
}

public sealed class LeaveType
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal AnnualQuotaDays { get; set; }
    public bool IsPaid { get; set; } = true;
    public bool IsActive { get; set; } = true;
}

public sealed class LeaveBalance
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid LeaveTypeId { get; set; }
    public int Year { get; set; }
    public decimal AllocatedDays { get; set; }
    public decimal UsedDays { get; set; }
}

public sealed class EmployeeLeave
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid LeaveTypeId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal TotalDays { get; set; }
    public string Reason { get; set; } = string.Empty;
    public LeaveStatus Status { get; set; } = LeaveStatus.Pending;
    public Guid? ApproverUserId { get; set; }
    public string? ApproverRemarks { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }

    [JsonIgnore]

    public Employee? Employee { get; set; }
    public LeaveType? LeaveType { get; set; }
}

public sealed class EmployeeShift
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public int GraceMinutes { get; set; } = 10;
}

public sealed class EmployeeShiftAssignment
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid ShiftId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
}
