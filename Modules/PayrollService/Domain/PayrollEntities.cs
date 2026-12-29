using EduCore.Modules.Payroll.Contracts;

namespace EduCore.Modules.Payroll.Domain;

public sealed class SalaryComponent
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ComponentType { get; set; } = "Earning"; // Earning, Deduction
    public decimal DefaultAmount { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class PayrollRun
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public string Currency { get; set; } = "INR";
    public PayrollRunStatus Status { get; set; } = PayrollRunStatus.Draft;
    public Guid PreparedByUserId { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public Guid? ExecutedByUserId { get; set; }
    public string? PaymentReference { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public DateTimeOffset? ExecutedAtUtc { get; set; }
    public ICollection<PayrollItem> Items { get; init; } = [];
}

public sealed class PayrollItem
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid PayrollRunId { get; set; }
    public Guid EmployeeId { get; set; }
    public decimal GrossEarnings { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal NetPayable { get; set; }
    public string? PayslipReference { get; set; }
}
