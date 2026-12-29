using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.Modules.Payroll.Contracts;
using EduCore.Modules.Payroll.Domain;
using EduCore.Modules.Payroll.Persistence;

namespace EduCore.Modules.Payroll.Models;

public sealed record CreateSalaryComponentRequest(string Code, string Name, string ComponentType, decimal DefaultAmount);

public sealed record PreparePayrollItemInput(Guid EmployeeId, decimal GrossEarnings, decimal TotalDeductions);

public sealed record PreparePayrollRunRequest(int Year, int Month, string Currency, IReadOnlyList<PreparePayrollItemInput> Items);

public sealed record ExecutePayrollRequest(string PaymentReference);
