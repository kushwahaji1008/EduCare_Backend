using EduCore.Modules.Academics.Contracts;

namespace EduCore.Modules.Academics.Models;

public sealed record CreateSessionRequest(string Name, AcademicStructureType StructureType, DateOnly StartDate, DateOnly EndDate, bool IsCurrent);
public sealed record CreateClassRequest(Guid BranchId, Guid AcademicSessionId, string Code, string Name, int SortOrder);
public sealed record CreateSectionRequest(Guid ClassId, string Name, int Capacity);
public sealed record CreateCourseRequest(Guid BranchId, Guid AcademicSessionId, string Code, string Name, string? Description);
public sealed record CreateBatchRequest(Guid CourseId, string Code, string Name, int Capacity, DateOnly StartDate, DateOnly EndDate);
public sealed record CreateSubjectRequest(string Code, string Name);
public sealed record AssignTeacherRequest(Guid TeacherEmployeeId, Guid? TeacherUserId, Guid? SectionId, Guid? BatchId, Guid SubjectId, bool IsClassTeacher);
public sealed record CreateRoomRequest(Guid BranchId, string Code, string Name, int Capacity);
public sealed record CreateTimetableEntryRequest(
    Guid BranchId,
    Guid AcademicSessionId,
    Guid? SectionId,
    Guid? BatchId,
    Guid SubjectId,
    Guid TeacherEmployeeId,
    Guid? RoomId,
    bool IsOneTime,
    DayOfWeek? DayOfWeek,
    DateOnly? SpecificDate,
    TimeOnly StartTime,
    TimeOnly EndTime);
