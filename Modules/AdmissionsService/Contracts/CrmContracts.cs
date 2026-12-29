namespace EduCore.Modules.Crm.Contracts;

public enum LeadStatus
{
    New = 1,
    Contacted = 2,
    DemoScheduled = 3,
    Qualified = 4,
    Applied = 5,
    Converted = 6,
    Lost = 7
}

public enum LeadPriority
{
    Low = 1,
    Medium = 2,
    High = 3,
    Urgent = 4
}

public enum AdmissionStatus
{
    Draft = 1,
    Submitted = 2,
    UnderReview = 3,
    Waitlisted = 4,
    Approved = 5,
    Rejected = 6,
    Withdrawn = 7,
    Enrolled = 8
}

public static class CrmModuleInfo
{
    public const string Name = "Crm";
    public const string TargetRelease = "R2";
}
