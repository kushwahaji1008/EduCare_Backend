using System.Text.Json.Serialization;
using EduCore.Modules.Academics.Contracts;

namespace EduCore.Modules.Academics.Domain;

public sealed class AcademicSession
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty; // e.g. 2026-27
    public AcademicStructureType StructureType { get; set; } = AcademicStructureType.School;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool IsCurrent { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class SchoolClass
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid AcademicSessionId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty; // e.g. Grade 8
    public int SortOrder { get; set; }
}

public sealed class Section
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid ClassId { get; set; }
    public string Name { get; set; } = string.Empty; // e.g. A
    public int Capacity { get; set; } = 40;
    [JsonIgnore]
    public SchoolClass? Class { get; set; }
}

public sealed class Course
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid AcademicSessionId { get; set; }
    public string Code { get; set; } = string.Empty; // Coaching mode (e.g. JEE-2027)
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public sealed class Batch
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid CourseId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Capacity { get; set; } = 60;
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public bool IsActive { get; set; } = true;
    [JsonIgnore]
    public Course? Course { get; set; }
}

public sealed class Subject
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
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
    public Guid TeacherEmployeeId { get; set; }
    public Guid? TeacherUserId { get; set; }
    public Guid? SectionId { get; set; }
    public Guid? BatchId { get; set; }
    public Guid SubjectId { get; set; }
    public bool IsClassTeacher { get; set; }
    public DateTimeOffset AssignedAtUtc { get; set; }
}

public sealed class Room
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Capacity { get; set; } = 40;
    public bool IsActive { get; set; } = true;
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
}

public sealed class TimetableEntry
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid AcademicSessionId { get; set; }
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
}

public sealed record TimetableConflict(Guid EntryAId, Guid EntryBId, string ConflictKind, string Description);

/// <summary>
/// Pure domain overlap detector enforcing FR-TT-002 BEFORE any timetable entry can be published.
/// Checks teacher overlap, learner-group (section/batch) overlap, and room overlap.
/// </summary>
public static class TimetableConflictDetector
{
    public static IReadOnlyList<TimetableConflict> FindConflicts(
        TimetableEntry candidate,
        IEnumerable<TimetableEntry> existingEntries)
    {
        var conflicts = new List<TimetableConflict>();
        foreach (var other in existingEntries)
        {
            if (other.Id == candidate.Id || other.Status == "Cancelled")
            {
                continue;
            }

            if (!DatesOverlap(candidate, other) || !TimesOverlap(candidate.StartTime, candidate.EndTime, other.StartTime, other.EndTime))
            {
                continue;
            }

            if (candidate.TeacherEmployeeId == other.TeacherEmployeeId)
            {
                conflicts.Add(new TimetableConflict(candidate.Id, other.Id, "TeacherOverlap",
                    $"Teacher is already scheduled from {other.StartTime:HH:mm} to {other.EndTime:HH:mm}."));
            }

            if ((candidate.SectionId.HasValue && candidate.SectionId == other.SectionId)
                || (candidate.BatchId.HasValue && candidate.BatchId == other.BatchId))
            {
                conflicts.Add(new TimetableConflict(candidate.Id, other.Id, "GroupOverlap",
                    $"Class/section or batch already has a session from {other.StartTime:HH:mm} to {other.EndTime:HH:mm}."));
            }

            if (candidate.RoomId.HasValue && candidate.RoomId == other.RoomId)
            {
                conflicts.Add(new TimetableConflict(candidate.Id, other.Id, "RoomOverlap",
                    $"Room is already occupied from {other.StartTime:HH:mm} to {other.EndTime:HH:mm}."));
            }
        }

        return conflicts;
    }

    public static bool TimesOverlap(TimeOnly startA, TimeOnly endA, TimeOnly startB, TimeOnly endB) =>
        startA < endB && startB < endA;

    private static bool DatesOverlap(TimetableEntry a, TimetableEntry b)
    {
        if (a.IsOneTime && b.IsOneTime)
        {
            return a.SpecificDate == b.SpecificDate;
        }

        if (!a.IsOneTime && !b.IsOneTime)
        {
            return a.DayOfWeek == b.DayOfWeek;
        }

        var oneTime = a.IsOneTime ? a : b;
        var recurring = a.IsOneTime ? b : a;
        return oneTime.SpecificDate.HasValue && oneTime.SpecificDate.Value.DayOfWeek == recurring.DayOfWeek;
    }
}
