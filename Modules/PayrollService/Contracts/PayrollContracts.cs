namespace EduCore.Modules.Payroll.Contracts;

public enum PayrollRunStatus
{
    Draft = 1,
    Prepared = 2,
    Approved = 3,
    Executed = 4
}

public static class PayrollModuleInfo
{
    public const string Name = "PayrollService";
}
