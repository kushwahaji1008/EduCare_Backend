using EduCare.Modules.Hr.Contracts;
using FluentValidation;

namespace EduCare.Modules.Hr.Models;

public sealed record CreateDepartmentRequest(string Code, string Name, Guid? BranchId = null, Guid? HeadEmployeeId = null, string? Description = null);
public sealed record UpdateDepartmentRequest(string Name, Guid? BranchId, Guid? HeadEmployeeId, string? Description, bool IsActive);

public sealed record CreateDesignationRequest(string Code, string Name, bool IsTeaching = false, string? Description = null);
public sealed record UpdateDesignationRequest(string Name, bool IsTeaching, string? Description, bool IsActive);

public sealed record CreateEmployeeRequest(
    Guid BranchId,
    string EmployeeCode,
    string FullName,
    string Email,
    string Phone,
    Guid? DepartmentId,
    Guid? DesignationId,
    Guid? LinkedUserId,
    bool IsTeacher,
    DateOnly JoiningDate,
    string? Qualifications,
    string? SubjectSpecializations,
    Guid? ReportingManagerId = null,
    EmploymentType EmploymentType = EmploymentType.FullTime,
    EmployeeStatus Status = EmployeeStatus.Active,
    string? Gender = null,
    DateOnly? DateOfBirth = null,
    string? Address = null,
    string? EmergencyContactName = null,
    string? EmergencyContactPhone = null,
    string? PhotoObjectKey = null,
    string? QualificationsJson = null);

public sealed record UpdateEmployeeRequest(
    string FullName,
    string Email,
    string Phone,
    Guid BranchId,
    Guid? DepartmentId,
    Guid? DesignationId,
    Guid? ReportingManagerId,
    bool IsTeacher,
    EmploymentType EmploymentType,
    EmployeeStatus Status,
    string? Gender = null,
    DateOnly? DateOfBirth = null,
    string? Address = null,
    string? EmergencyContactName = null,
    string? EmergencyContactPhone = null,
    string? PhotoObjectKey = null,
    string? Qualifications = null,
    string? SubjectSpecializations = null,
    string? QualificationsJson = null);

public sealed record AddEmployeeDocumentRequest(
    string DocumentType,
    string OriginalFileName,
    string StorageObjectKey,
    Guid? StorageFileId = null,
    DateOnly? ExpiresOn = null,
    string? Notes = null);

public sealed record UpsertCompensationRequest(
    string Currency,
    decimal BaseMonthlySalary,
    string? BankAccountNumber,
    string? IfscCode,
    string? BankName,
    string? AccountHolderName = null,
    string? Pan = null);

public sealed record CreateLeaveTypeRequest(
    string Code,
    string Name,
    decimal AnnualQuotaDays,
    bool IsPaid,
    decimal CarryForwardLimitDays = 0m,
    string? Description = null);

public sealed record AllocateLeaveBalancesRequest(int Year, Guid? EmployeeId = null);

public sealed record ApplyLeaveRequest(
    Guid EmployeeId,
    Guid LeaveTypeId,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal TotalDays,
    string Reason,
    bool IsHalfDay = false,
    string? HalfDaySession = null,
    string? SupportingDocumentKey = null);

public sealed record DecideLeaveRequest(LeaveStatus Status, string? Remarks);

public sealed record CreateShiftRequest(string Name, TimeOnly StartTime, TimeOnly EndTime, int GraceMinutes, Guid? BranchId = null);
public sealed record UpdateShiftRequest(string Name, TimeOnly StartTime, TimeOnly EndTime, int GraceMinutes, Guid? BranchId, bool IsActive);
public sealed record AssignShiftRequest(Guid ShiftId, DateOnly EffectiveFrom, DateOnly? EffectiveTo = null);
public sealed record BulkAssignShiftRequest(Guid ShiftId, IReadOnlyList<Guid> EmployeeIds, DateOnly EffectiveFrom, DateOnly? EffectiveTo = null);

public sealed record InitiateSeparationRequest(string SeparationType, DateOnly LastWorkingDate, string Reason, string? Notes = null, bool MarkSeparatedImmediately = false);

public sealed class CreateEmployeeValidator : AbstractValidator<CreateEmployeeRequest>
{
    public CreateEmployeeValidator()
    {
        RuleFor(x => x.EmployeeCode).NotEmpty().MaximumLength(40);
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(32);
    }
}

public sealed class CreateShiftValidator : AbstractValidator<CreateShiftRequest>
{
    public CreateShiftValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.GraceMinutes).InclusiveBetween(0, 180);
    }
}
