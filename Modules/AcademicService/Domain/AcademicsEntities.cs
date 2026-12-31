using System.Text.Json.Serialization;
using EduCare.Modules.Academics.Contracts;

namespace EduCare.Modules.Academics.Domain;

public sealed class AcademicSession
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public AcademicStructureType StructureType { get; set; } = AcademicStructureType.School;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool IsCurrent { get; set; }
    public bool IsActive { get; set; } = true;
    public AcademicSessionStatus Status { get; set; } = AcademicSessionStatus.Planned;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
}

public sealed class SchoolClass
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid AcademicSessionId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
}

public sealed class Section
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid ClassId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Capacity { get; set; } = 40;
    public Guid? RoomId { get; set; }
    public Guid? ClassTeacherEmployeeId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;

    [JsonIgnore]
    public SchoolClass? Class { get; set; }
}

public sealed class Course
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid AcademicSessionId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int? DurationWeeks { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
}

public sealed class Batch
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid CourseId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Capacity { get; set; } = 60;
    public int EnrolledCount { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public Guid? RoomId { get; set; }
    public BatchStatus Status { get; set; } = BatchStatus.Active;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;

    [JsonIgnore]
    public Course? Course { get; set; }
}

public sealed class Subject
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public SubjectType SubjectType { get; set; } = SubjectType.Core;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
}

public sealed class ClassSubject
{
    public Guid TenantId { get; set; }
    public Guid ClassId { get; set; }
    public Guid SubjectId { get; set; }
}

public sealed class BatchSubject
{
    public Guid TenantId { get; set; }
    public Guid BatchId { get; set; }
    public Guid SubjectId { get; set; }
}

public sealed class TeacherAssignment
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? AcademicSessionId { get; set; }
    public Guid TeacherEmployeeId { get; set; }
    public Guid? TeacherUserId { get; set; }
    public Guid? SectionId { get; set; }
    public Guid? BatchId { get; set; }
    public Guid SubjectId { get; set; }
    public int WeeklyPeriods { get; set; } = 1;
    public bool IsClassTeacher { get; set; }
    public DateTimeOffset AssignedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
}

public sealed class Room
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string RoomType { get; set; } = "Classroom";
    public int Capacity { get; set; } = 40;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
}

public sealed class TimetablePeriod
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public bool IsBreak { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
}

public sealed class TimetableEntry
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid AcademicSessionId { get; set; }
    public Guid? PeriodId { get; set; }
    public Guid? SectionId { get; set; }
    public Guid? BatchId { get; set; }
    public Guid SubjectId { get; set; }
    public Guid TeacherEmployeeId { get; set; }
    public Guid? RoomId { get; set; }
    public bool IsOneTime { get; set; }
    public DayOfWeek? DayOfWeek { get; set; }
    public DateOnly? SpecificDate { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public string Status { get; set; } = "Draft"; // Draft, Published, Cancelled
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
}

public sealed class SubstituteAssignment
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid AcademicSessionId { get; set; }
    public Guid TimetableEntryId { get; set; }
    public DateOnly SubstitutionDate { get; set; }
    public Guid? PeriodId { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public Guid AbsentTeacherEmployeeId { get; set; }
    public Guid SubstituteTeacherEmployeeId { get; set; }
    public Guid? SectionId { get; set; }
    public Guid? BatchId { get; set; }
    public Guid SubjectId { get; set; }
    public Guid? RoomId { get; set; }
    public string? Reason { get; set; }
    public SubstituteAssignmentStatus Status { get; set; } = SubstituteAssignmentStatus.Assigned;
    public Guid AssignedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
}

public sealed class SyllabusUnit
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid AcademicSessionId { get; set; }
    public Guid SubjectId { get; set; }
    public AcademicScopeType ScopeType { get; set; } = AcademicScopeType.Section;
    public Guid ScopeId { get; set; }
    public int UnitNumber { get; set; }
    public string UnitTitle { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int CompletionPercentage { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public Guid? UpdatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
}

public sealed record TimetableConflict(Guid EntryAId, Guid EntryBId, string ConflictKind, string Description);

/// <summary>
/// Preserved domain overlap detector used by existing callers and unit tests.
/// </summary>
public static class TimetableConflictDetector
{
    public static IReadOnlyList<TimetableConflict> FindConflicts(
        TimetableEntry candidate,
        IEnumerable<TimetableEntry> existingEntries)
    {
        return DetailedConflictDetector.FindConflicts(candidate, existingEntries)
            .Select(c => new TimetableConflict(
                c.EntryId,
                c.ConflictingEntryId ?? Guid.Empty,
                c.Code switch
                {
                    DetailedConflictDetector.TeacherConflictCode => "TeacherOverlap",
                    DetailedConflictDetector.RoomConflictCode => "RoomOverlap",
                    _ => "GroupOverlap"
                },
                c.Message))
            .ToList();
    }

    public static bool TimesOverlap(TimeOnly startA, TimeOnly endA, TimeOnly startB, TimeOnly endB) =>
        AcademicDomainRules.PeriodsOverlap(startA, endA, startB, endB);
}
