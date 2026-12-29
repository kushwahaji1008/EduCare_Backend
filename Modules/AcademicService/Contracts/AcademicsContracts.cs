namespace EduCore.Modules.Academics.Contracts;

public enum AcademicStructureType
{
    School = 1,
    Coaching = 2
}

public interface ITeacherAssignmentChecker
{
    Task<bool> IsTeacherAssignedToGroupAsync(
        Guid tenantId,
        Guid teacherEmployeeId,
        Guid? sectionId,
        Guid? batchId,
        Guid? subjectId,
        CancellationToken ct = default);

    Task<bool> IsUserAssignedAsTeacherAsync(
        Guid tenantId,
        Guid userId,
        Guid? sectionId,
        Guid? batchId,
        CancellationToken ct = default);
}

public static class AcademicsModuleInfo
{
    public const string Name = "Academics";
    public const string TargetRelease = "R3";
}
