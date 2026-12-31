using EduCare.Modules.Payroll.Contracts;

namespace EduCare.Modules.Payroll.Domain;

public sealed class SalaryComponent
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ComponentType { get; set; } = "Earning"; // Earning, Deduction
    public SalaryCalculationType CalculationType { get; set; } = SalaryCalculationType.Fixed;
    public decimal DefaultAmount { get; set; }
    public string? FormulaExpression { get; set; }
    public bool IsTaxable { get; set; } = true;
    public bool EligibleForLop { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
}

public sealed class SalaryStructure
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Currency { get; set; } = "INR";
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public ICollection<SalaryStructureItem> Items { get; init; } = [];
}

public sealed class SalaryStructureItem
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid SalaryStructureId { get; set; }
    public Guid SalaryComponentId { get; set; }
    public decimal Value { get; set; }
    public string? FormulaExpression { get; set; }
    public int SortOrder { get; set; }
}

public sealed class EmployeeSalaryAssignment
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid SalaryStructureId { get; set; }
    public decimal GrossMonthlyAmount { get; set; }
    public string? ComponentOverridesJson { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public Guid AssignedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class StatutoryRuleConfig
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Code { get; set; } = string.Empty; // PF_EMP, PF_ER, ESI_EMP, ESI_ER, PT, TDS
    public string Name { get; set; } = string.Empty;
    public string Jurisdiction { get; set; } = "IN";
    public string ContributionSide { get; set; } = "Employee"; // Employee, Employer
    public decimal RatePercent { get; set; }
    public decimal? WageCeiling { get; set; }
    public decimal? ThresholdAmount { get; set; }
    public decimal? MaxContribution { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class PayrollRun
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid? BranchId { get; set; }
    public string RunCode { get; set; } = string.Empty;
    public int Year { get; set; }
    public int Month { get; set; }
    public string Currency { get; set; } = "INR";
    public decimal? MonthlyDivisor { get; set; }
    public decimal OvertimeHourlyRate { get; set; }
    public PayrollRunStatus Status { get; set; } = PayrollRunStatus.Draft;
    public decimal TotalGross { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal TotalEmployerContributions { get; set; }
    public decimal TotalNetPay { get; set; }
    public string? DecisionNotes { get; set; }
    public Guid PreparedByUserId { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public Guid? ExecutedByUserId { get; set; }
    public string? PaymentReference { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public DateTimeOffset? ExecutedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public ICollection<PayrollItem> Items { get; init; } = [];
}

public sealed class PayrollItem
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid PayrollRunId { get; set; }
    public Guid EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string? DepartmentName { get; set; }
    public string? DesignationName { get; set; }
    public decimal PayableDays { get; set; }
    public decimal LopDays { get; set; }
    public decimal OvertimeHours { get; set; }
    public decimal GrossEarnings { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal EmployerContributions { get; set; }
    public decimal AdjustmentEarnings { get; set; }
    public decimal AdjustmentDeductions { get; set; }
    public decimal NetPayable { get; set; }
    public bool IsPaymentOnHold { get; set; }
    public string? HoldReason { get; set; }
    public string? BankAccountLast4 { get; set; }
    public string? SnapshotJson { get; set; }
    public string? PayslipReference { get; set; }
    public string? PayslipObjectKey { get; set; }
}

public sealed class PayrollRunAdjustment
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid PayrollRunId { get; set; }
    public Guid PayrollItemId { get; set; }
    public string AdjustmentType { get; set; } = string.Empty; // Bonus, Incentive, Reimbursement, Fine, Allowance, Hold
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class PayrollBankExportLog
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid PayrollRunId { get; set; }
    public Guid ExportedByUserId { get; set; }
    public int EmployeeCount { get; set; }
    public decimal TotalPayout { get; set; }
    public string Format { get; set; } = "NEFT_CSV";
    public string? StorageObjectKey { get; set; }
    public string? CorrelationId { get; set; }
    public DateTimeOffset ExportedAtUtc { get; set; }
}
