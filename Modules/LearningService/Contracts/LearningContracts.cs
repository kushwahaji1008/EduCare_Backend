namespace EduCare.Modules.Learning.Contracts;

public enum DoubtStatus
{
    Open = 1,
    Answered = 2,
    Closed = 3,
    Resolved = 4
}

public enum CourseStatus
{
    Draft = 1,
    Published = 2,
    Archived = 3
}

public enum AssignmentStatus
{
    Draft = 1,
    Published = 2,
    Closed = 3
}

public static class LearningModuleInfo
{
    public const string Name = "LearningService";
}
