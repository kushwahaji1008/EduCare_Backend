using EduCare.Modules.Payroll.Contracts;
using FluentValidation;

namespace EduCare.Modules.Payroll.Models;

public sealed record CreateSalaryComponentRequest(
    string Code,
    string Name,
    string ComponentType,
    decimal DefaultAmount,
    SalaryCalculationType CalculationType = SalaryCalculationType.Fixed,
    string? FormulaExpression = null,
    bool IsTaxable = true,
    bool EligibleForLop = true);

public sealed record UpdateSalaryComponentRequest(
    string Name,
    string ComponentType,
    decimal DefaultAmount,
    SalaryCalculationType CalculationType,
    string? FormulaExpression,
    bool IsTaxable,
    bool EligibleForLop,
    bool IsActive);

public sealed record SalaryStructureItemInput(Guid SalaryComponentId, decimal Value, string? FormulaExpression = null, int SortOrder = 0);

public sealed record CreateSalaryStructureRequest(
    string Code,
    string Name,
    string Currency,
    IReadOnlyList<SalaryStructureItemInput> Items,
    string? Description = null);

public sealed record UpdateSalaryStructureRequest(
    string Name,
    string Currency,
    bool IsActive,
    IReadOnlyList<SalaryStructureItemInput> Items,
    string? Description = null);

public sealed record AssignEmployeeSalaryRequest(
    Guid SalaryStructureId,
    decimal GrossMonthlyAmount,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo = null,
    string? ComponentOverridesJson = null);

public sealed record CreateStatutoryRuleRequest(
    string Code,
    string Name,
    string Jurisdiction,
    string ContributionSide,
    decimal RatePercent,
    decimal? WageCeiling,
    decimal? ThresholdAmount,
    decimal? MaxContribution,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo = null);

public sealed record PreparePayrollItemInput(Guid EmployeeId, decimal GrossEarnings, decimal TotalDeductions);

public sealed record PreparePayrollRunRequest(
    int Year,
    int Month,
    string Currency,
    IReadOnlyList<PreparePayrollItemInput>? Items = null,
    Guid? BranchId = null,
    decimal? MonthlyDivisor = null,
    decimal OvertimeHourlyRate = 0m);

public sealed record AdjustPayrollItemRequest(
    string AdjustmentType, // Bonus, Incentive, Reimbursement, Fine, Allowance, Hold, Unhold
    decimal Amount,
    string Reason);

public sealed record DecidePayrollRunRequest(string? Remarks = null);

public sealed record ExecutePayrollRequest(string PaymentReference);

public sealed class CreateSalaryStructureValidator : AbstractValidator<CreateSalaryStructureRequest>
{
    public CreateSalaryStructureValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.Items).NotEmpty();
    }
}
