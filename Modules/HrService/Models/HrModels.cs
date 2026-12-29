using EduCore.BuildingBlocks.Application.Pagination;
using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.Modules.Hr.Contracts;
using EduCore.Modules.Hr.Domain;
using EduCore.Modules.Hr.Persistence;

namespace EduCore.Modules.Hr.Models;

public sealed record CreateDepartmentRequest(string Code, string Name);

public sealed record CreateDesignationRequest(string Code, string Name);

public sealed record CreateEmployeeRequest(
    Guid BranchId, string EmployeeCode, string FullName, string Email, string Phone,
    Guid? DepartmentId, Guid? DesignationId, Guid? LinkedUserId, bool IsTeacher,
    DateOnly JoiningDate, string? Qualifications, string? SubjectSpecializations);

public sealed record UpsertCompensationRequest(string Currency, decimal BaseMonthlySalary, string? BankAccountNumber, string? IfscCode, string? BankName);

public sealed record CreateLeaveTypeRequest(string Code, string Name, decimal AnnualQuotaDays, bool IsPaid);

public sealed record ApplyLeaveRequest(Guid EmployeeId, Guid LeaveTypeId, DateOnly StartDate, DateOnly EndDate, decimal TotalDays, string Reason);

public sealed record DecideLeaveRequest(LeaveStatus Status, string? Remarks);

public sealed record CreateShiftRequest(string Name, TimeOnly StartTime, TimeOnly EndTime, int GraceMinutes);

public sealed record InitiateSeparationRequest(string SeparationType, DateOnly LastWorkingDate, string Reason);
