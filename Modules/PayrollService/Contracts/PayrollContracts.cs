namespace EduCare.Modules.Payroll.Contracts;

public enum PayrollRunStatus
{
    Draft = 1,
    Prepared = 2,
    Approved = 3,
    Executed = 4,
    Calculated = 5,
    PendingApproval = 6,
    Rejected = 7
}

public enum SalaryComponentType
{
    Earning = 1,
    Deduction = 2
}

public enum SalaryCalculationType
{
    Fixed = 1,
    PercentOfBasic = 2,
    PercentOfGross = 3,
    Formula = 4
}

public static class PayrollModuleInfo
{
    public const string Name = "PayrollService";
}
