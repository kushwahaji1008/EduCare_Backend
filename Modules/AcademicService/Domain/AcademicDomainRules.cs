using System.Text.RegularExpressions;
using EduCare.Modules.Academics.Contracts;

namespace EduCare.Modules.Academics.Domain;

public static partial class AcademicDomainRules
{
    public const int DefaultMaxWeeklyPeriodsPerTeacher = 40;
    public const int MinimumYear = 2000;
    public const int MaximumYear = 2100;

    public static bool IsValidDateRange(DateOnly startDate, DateOnly endDate) =>
        endDate > startDate && startDate.Year >= MinimumYear && endDate.Year <= MaximumYear;

    public static bool IsValidOptionalDateRange(DateOnly startDate, DateOnly? endDate) =>
        !endDate.HasValue || IsValidDateRange(startDate, endDate.Value);

    public static bool IsValidTimeRange(TimeOnly startTime, TimeOnly endTime) => endTime > startTime;

    public static bool CanActivateSession(AcademicSessionStatus currentStatus) =>
        currentStatus != AcademicSessionStatus.Closed;

    public static bool CanCloseSession(AcademicSessionStatus currentStatus) =>
        currentStatus != AcademicSessionStatus.Closed;

    public static bool CanTransitionBatchStatus(BatchStatus from, BatchStatus to)
    {
        if (from == to)
        {
            return true;
        }

        return (from, to) switch
        {
            (BatchStatus.Planned, BatchStatus.Active) => true,
            (BatchStatus.Planned, BatchStatus.Archived) => true,
            (BatchStatus.Active, BatchStatus.Completed) => true,
            (BatchStatus.Active, BatchStatus.Archived) => true,
            (BatchStatus.Completed, BatchStatus.Archived) => true,
            _ => false
        };
    }

    public static bool HasBatchCapacity(int enrolledCount, int capacity) =>
        capacity > 0 && enrolledCount >= 0 && enrolledCount < capacity;

    public static bool CanReduceBatchCapacity(int enrolledCount, int newCapacity) =>
        newCapacity > 0 && newCapacity >= enrolledCount;

    public static bool IsValidSyllabusProgress(int percentage) =>
        percentage is >= 0 and <= 100;

    public static DateTimeOffset? ResolveSyllabusCompletedAtUtc(
        int newPercentage,
        DateTimeOffset? existingCompletedAtUtc,
        DateTimeOffset nowUtc)
    {
        if (newPercentage >= 100)
        {
            return existingCompletedAtUtc ?? nowUtc;
        }

        return null;
    }

    public static (int TotalUnits, int CompletedUnits, decimal OverallPercentage) ComputeSyllabusStats(
        IEnumerable<SyllabusUnit> units)
    {
        var list = units as IReadOnlyCollection<SyllabusUnit> ?? units.ToList();
        if (list.Count == 0)
        {
            return (0, 0, 0m);
        }

        int completed = list.Count(u => u.CompletionPercentage >= 100);
        decimal avg = Math.Round(list.Average(u => (decimal)u.CompletionPercentage), 2, MidpointRounding.AwayFromZero);
        return (list.Count, completed, avg);
    }

    public static bool PeriodsOverlap(TimeOnly startA, TimeOnly endA, TimeOnly startB, TimeOnly endB) =>
        startA < endB && startB < endA;

    public static bool ValidateTimetableScope(Guid? sectionId, Guid? batchId) =>
        (sectionId.HasValue ^ batchId.HasValue);

    public static AcademicScopeType? ResolveScopeType(Guid? sectionId, Guid? batchId) =>
        sectionId.HasValue && !batchId.HasValue ? AcademicScopeType.Section
        : batchId.HasValue && !sectionId.HasValue ? AcademicScopeType.Batch
        : null;

    public static string NormalizeCode(string raw) => raw.Trim().ToUpperInvariant();

    public static bool HasSpecializationMatch(string? specializations, string subjectName, string subjectCode)
    {
        if (string.IsNullOrWhiteSpace(specializations))
        {
            return false;
        }

        var tokens = TokenRegex().Split(specializations)
            .Where(t => t.Length >= 3)
            .ToArray();

        if (tokens.Length == 0)
        {
            return false;
        }

        return tokens.Any(t =>
            subjectName.Contains(t, StringComparison.OrdinalIgnoreCase)
            || subjectCode.Contains(t, StringComparison.OrdinalIgnoreCase)
            || t.Equals(subjectCode, StringComparison.OrdinalIgnoreCase)
            || t.Equals(subjectName, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Computes deterministic ranking score for substitute teacher suggestions.
    /// Higher score = better fit.
    /// </summary>
    public static (int Score, string Reason) ScoreSubstituteCandidate(
        bool hasDirectSubjectAllocation,
        bool hasSpecializationMatch,
        bool teachesSameGroup,
        int existingWeeklyPeriods,
        int maxWeeklyPeriods)
    {
        int score = 0;
        var reasons = new List<string>();

        if (hasDirectSubjectAllocation)
        {
            score += 50;
            reasons.Add("Actively teaches this subject");
        }
        else if (hasSpecializationMatch)
        {
            score += 30;
            reasons.Add("Subject matches specialization");
        }

        if (teachesSameGroup)
        {
            score += 20;
            reasons.Add("Already familiar with this class/batch");
        }

        int safeMax = Math.Max(1, maxWeeklyPeriods);
        int sparePeriods = Math.Max(0, safeMax - existingWeeklyPeriods);
        int workloadBonus = Math.Min(25, sparePeriods);
        score += workloadBonus;
        reasons.Add($"Workload {existingWeeklyPeriods}/{safeMax} periods/week");

        return (score, string.Join(" · ", reasons));
    }

    public static string BuildActiveSessionCacheKey(Guid tenantId) =>
        $"academic:active_session:{tenantId:D}";

    public static string BuildTimetableCacheKey(Guid tenantId, Guid branchId, string scopeType, Guid scopeId) =>
        $"timetable:{tenantId:D}:{branchId:D}:{scopeType.ToLowerInvariant()}:{scopeId:D}";

    public static string BuildTimetableVersionKey(Guid tenantId, Guid branchId) =>
        $"timetable:ver:{tenantId:D}:{branchId:D}";

    [GeneratedRegex(@"[,;|/\s]+", RegexOptions.Compiled)]
    private static partial Regex TokenRegex();
}

/// <summary>
/// Rich domain conflict descriptor emitted with RFC Problem Details 409 responses.
/// </summary>
public sealed record DetailedTimetableConflict(
    string Code,
    string Message,
    Guid EntryId,
    Guid? ConflictingEntryId,
    Guid? TeacherEmployeeId,
    Guid? RoomId,
    Guid? SectionId,
    Guid? BatchId,
    string Resolution);

public static class DetailedConflictDetector
{
    public const string TeacherConflictCode = "TIMETABLE_TEACHER_CONFLICT";
    public const string RoomConflictCode = "TIMETABLE_ROOM_CONFLICT";
    public const string GroupConflictCode = "TIMETABLE_GROUP_CONFLICT";

    public static IReadOnlyList<DetailedTimetableConflict> FindConflicts(
        TimetableEntry candidate,
        IEnumerable<TimetableEntry> existingEntries,
        IEnumerable<SubstituteAssignment>? existingSubstitutes = null)
    {
        var conflicts = new List<DetailedTimetableConflict>();

        foreach (var other in existingEntries)
        {
            if (other.Id == candidate.Id || other.Status == "Cancelled")
            {
                continue;
            }

            if (!DatesOverlap(candidate, other) || !AcademicDomainRules.PeriodsOverlap(candidate.StartTime, candidate.EndTime, other.StartTime, other.EndTime))
            {
                continue;
            }

            if (candidate.TeacherEmployeeId == other.TeacherEmployeeId)
            {
                conflicts.Add(new DetailedTimetableConflict(
                    TeacherConflictCode,
                    $"Teacher is already assigned from {other.StartTime:HH:mm} to {other.EndTime:HH:mm}.",
                    candidate.Id,
                    other.Id,
                    candidate.TeacherEmployeeId,
                    null,
                    null,
                    null,
                    "Choose a different teacher or move the entry to a free period."));
            }

            if ((candidate.SectionId.HasValue && candidate.SectionId == other.SectionId)
                || (candidate.BatchId.HasValue && candidate.BatchId == other.BatchId))
            {
                conflicts.Add(new DetailedTimetableConflict(
                    GroupConflictCode,
                    $"Class/section or batch already has a session from {other.StartTime:HH:mm} to {other.EndTime:HH:mm}.",
                    candidate.Id,
                    other.Id,
                    null,
                    null,
                    candidate.SectionId,
                    candidate.BatchId,
                    "Move one of the sessions to an unoccupied period or day."));
            }

            if (candidate.RoomId.HasValue && candidate.RoomId == other.RoomId)
            {
                conflicts.Add(new DetailedTimetableConflict(
                    RoomConflictCode,
                    $"Room is already occupied from {other.StartTime:HH:mm} to {other.EndTime:HH:mm}.",
                    candidate.Id,
                    other.Id,
                    null,
                    candidate.RoomId,
                    null,
                    null,
                    "Assign an available room or reschedule the session."));
            }
        }

        if (existingSubstitutes is not null && candidate.IsOneTime && candidate.SpecificDate.HasValue)
        {
            foreach (var sub in existingSubstitutes.Where(s =>
                s.Status == SubstituteAssignmentStatus.Assigned
                && s.SubstitutionDate == candidate.SpecificDate.Value
                && AcademicDomainRules.PeriodsOverlap(candidate.StartTime, candidate.EndTime, s.StartTime, s.EndTime)))
            {
                if (sub.SubstituteTeacherEmployeeId == candidate.TeacherEmployeeId)
                {
                    conflicts.Add(new DetailedTimetableConflict(
                        TeacherConflictCode,
                        $"Teacher already has a substitute assignment from {sub.StartTime:HH:mm} to {sub.EndTime:HH:mm} on {sub.SubstitutionDate:yyyy-MM-dd}.",
                        candidate.Id,
                        sub.TimetableEntryId,
                        candidate.TeacherEmployeeId,
                        null,
                        null,
                        null,
                        "Select another available teacher without a substitute duty."));
                }
            }
        }

        return conflicts;
    }

    public static IReadOnlyList<DetailedTimetableConflict> FindInternalBatchConflicts(
        IReadOnlyList<TimetableEntry> batch)
    {
        var conflicts = new List<DetailedTimetableConflict>();
        var seenPairs = new HashSet<string>(StringComparer.Ordinal);

        for (int i = 0; i < batch.Count; i++)
        {
            var entry = batch[i];
            if (entry.Status == "Cancelled")
            {
                continue;
            }

            for (int j = i + 1; j < batch.Count; j++)
            {
                var other = batch[j];
                if (other.Status == "Cancelled")
                {
                    continue;
                }

                var found = FindConflicts(entry, [other]);
                foreach (var c in found)
                {
                    string key = $"{c.Code}:{entry.Id}:{other.Id}";
                    if (seenPairs.Add(key))
                    {
                        conflicts.Add(c);
                    }
                }
            }
        }

        return conflicts;
    }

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
