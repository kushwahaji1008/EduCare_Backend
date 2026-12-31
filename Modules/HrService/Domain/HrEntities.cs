using System.Text.Json.Serialization;
using EduCare.Modules.Hr.Contracts;

namespace EduCare.Modules.Hr.Domain;

public sealed class Department
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? HeadEmployeeId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = "system";
}

public sealed class Designation
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsTeaching { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = "system";
}

public sealed class Employee
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid? LinkedUserId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid? DesignationId { get; set; }
    public Guid? ReportingManagerId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string? Gender { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? Address { get; set; }
    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactPhone { get; set; }
    public string? PhotoObjectKey { get; set; }
    public string? QualificationsJson { get; set; }
    public EmploymentType EmploymentType { get; set; } = EmploymentType.FullTime;
    public bool IsTeacher { get; set; }
    public DateOnly JoiningDate { get; set; }
    public DateOnly? LastWorkingDate { get; set; }
    public EmployeeStatus Status { get; set; } = EmployeeStatus.Active;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = "system";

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
    public string ContractType { get; set; } = "Permanent";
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
    public Guid? StorageFileId { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string StorageObjectKey { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public DateOnly? ExpiresOn { get; set; }
    public Guid? UploadedByUserId { get; set; }
    public DateTimeOffset UploadedAtUtc { get; set; }
}

/// <summary>
/// Restricted compensation, bank &amp; tax details (FR-HR-003, SEC-DATA-002/004).
/// Account number, IFSC, and PAN are encrypted at rest via ISecretProtector.
/// Ordinary API responses return masked last-4 values only; full reveal requires step-up auth + immutable audit log.
/// </summary>
public sealed class EmployeeCompensationRecord
{
    public Guid TenantId { get; set; }
    public Guid EmployeeId { get; init; }
    public string Currency { get; set; } = "INR";
    public decimal BaseMonthlySalary { get; set; }
    public string? AccountHolderName { get; set; }
    public string? EncryptedBankAccountNumber { get; set; }
    public string? BankAccountLast4 { get; set; }
    public string? EncryptedIfscCode { get; set; }
    public string? IfscLast4 { get; set; }
    public string? EncryptedPan { get; set; }
    public string? PanLast4 { get; set; }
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
    public string SeparationType { get; set; } = "Resignation";
    public DateOnly LastWorkingDate { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? Notes { get; set; }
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
    public string? Description { get; set; }
    public decimal AnnualQuotaDays { get; set; }
    public decimal CarryForwardLimitDays { get; set; }
    public bool IsPaid { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class LeaveBalance
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid LeaveTypeId { get; set; }
    public int Year { get; set; }
    public decimal AllocatedDays { get; set; }
    public decimal CarryForwardDays { get; set; }
    public decimal UsedDays { get; set; }
    public decimal PendingDays { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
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
    public bool IsHalfDay { get; set; }
    public string? HalfDaySession { get; set; } // FirstHalf, SecondHalf
    public string Reason { get; set; } = string.Empty;
    public string? SupportingDocumentKey { get; set; }
    public LeaveStatus Status { get; set; } = LeaveStatus.Pending;
    public Guid? ApproverUserId { get; set; }
    public string? ApproverRemarks { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
    public DateTimeOffset? CancelledAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }

    [JsonIgnore]
    public Employee? Employee { get; set; }
    public LeaveType? LeaveType { get; set; }
}

public sealed class EmployeeShift
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid? BranchId { get; set; }
    public string Name { get; set; } = string.Empty;
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public int GraceMinutes { get; set; } = 10;
    public bool IsOvernight { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
}

public sealed class EmployeeShiftAssignment
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid ShiftId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public Guid? AssignedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

/// <summary>Append-only immutable audit log for restricted HR PII/bank/tax reveals.</summary>
public sealed class HrDataAccessLog
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid ActorUserId { get; set; }
    public Guid EmployeeId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? IpAddress { get; set; }
    public string? CorrelationId { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }
}
