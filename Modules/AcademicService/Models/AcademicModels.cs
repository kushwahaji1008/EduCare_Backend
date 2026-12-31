using EduCare.Modules.Academics.Contracts;
using FluentValidation;

namespace EduCare.Modules.Academics.Models;

// Sessions
public sealed record CreateSessionRequest(string Name, AcademicStructureType StructureType, DateOnly StartDate, DateOnly EndDate, bool IsCurrent = false);
public sealed record UpdateSessionRequest(string Name, DateOnly StartDate, DateOnly EndDate);

// Classes & Sections (School Mode)
public sealed record CreateClassRequest(Guid BranchId, Guid AcademicSessionId, string Code, string Name, int SortOrder = 0);
public sealed record UpdateClassRequest(string Code, string Name, int SortOrder, bool IsActive);
public sealed record CreateSectionRequest(Guid ClassId, string Name, int Capacity = 40, Guid? RoomId = null, Guid? ClassTeacherEmployeeId = null);
public sealed record UpdateSectionRequest(string Name, int Capacity, Guid? RoomId, Guid? ClassTeacherEmployeeId, bool IsActive);

// Courses & Batches (Coaching Mode)
public sealed record CreateCourseRequest(Guid BranchId, Guid AcademicSessionId, string Code, string Name, string? Description = null, int? DurationWeeks = null);
public sealed record UpdateCourseRequest(string Code, string Name, string? Description, int? DurationWeeks, bool IsActive);
public sealed record CreateBatchRequest(Guid CourseId, string Code, string Name, int Capacity, DateOnly StartDate, DateOnly? EndDate = null, Guid? RoomId = null, BatchStatus Status = BatchStatus.Active);
public sealed record UpdateBatchRequest(string Code, string Name, int Capacity, DateOnly StartDate, DateOnly? EndDate, Guid? RoomId, BatchStatus Status, bool IsActive);

// Subjects (Shared)
public sealed record CreateSubjectRequest(string Code, string Name, SubjectType SubjectType = SubjectType.Core, string? Description = null);
public sealed record UpdateSubjectRequest(string Code, string Name, SubjectType SubjectType, string? Description, bool IsActive);

// Teacher Allocations
public sealed record AssignTeacherRequest(
    Guid TeacherEmployeeId,
    Guid? TeacherUserId,
    Guid? SectionId,
    Guid? BatchId,
    Guid SubjectId,
    bool IsClassTeacher = false,
    Guid? BranchId = null,
    Guid? AcademicSessionId = null,
    int WeeklyPeriods = 4);

public sealed record UpdateTeacherAllocationRequest(int WeeklyPeriods, bool IsClassTeacher);

// Rooms & Timetable Periods
public sealed record CreateRoomRequest(Guid BranchId, string Code, string Name, int Capacity = 40, string RoomType = "Classroom");
public sealed record UpdateRoomRequest(string Code, string Name, int Capacity, string RoomType, bool IsActive);
public sealed record CreateTimetablePeriodRequest(Guid BranchId, string Name, int SortOrder, TimeOnly StartTime, TimeOnly EndTime, bool IsBreak = false);
public sealed record UpdateTimetablePeriodRequest(string Name, int SortOrder, TimeOnly StartTime, TimeOnly EndTime, bool IsBreak, bool IsActive);

// Timetable Entries, Conflicts, Publishing & Substitutes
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
    TimeOnly EndTime,
    Guid? PeriodId = null);

public sealed record UpdateTimetableEntryRequest(
    Guid? PeriodId,
    Guid SubjectId,
    Guid TeacherEmployeeId,
    Guid? RoomId,
    DayOfWeek? DayOfWeek,
    DateOnly? SpecificDate,
    TimeOnly StartTime,
    TimeOnly EndTime,
    bool IsOneTime);

public sealed record ValidateConflictsRequest(
    Guid BranchId,
    Guid AcademicSessionId,
    Guid? EntryId = null,
    Guid? SectionId = null,
    Guid? BatchId = null,
    Guid? SubjectId = null,
    Guid? TeacherEmployeeId = null,
    Guid? RoomId = null,
    bool IsOneTime = false,
    DayOfWeek? DayOfWeek = null,
    DateOnly? SpecificDate = null,
    TimeOnly? StartTime = null,
    TimeOnly? EndTime = null);

public sealed record PublishTimetableRequest(Guid BranchId, Guid AcademicSessionId, Guid? SectionId = null, Guid? BatchId = null);

public sealed record AssignSubstituteRequest(
    Guid TimetableEntryId,
    DateOnly Date,
    Guid SubstituteTeacherEmployeeId,
    string? Reason = null);

// Syllabus
public sealed record CreateSyllabusUnitRequest(
    Guid BranchId,
    Guid AcademicSessionId,
    Guid SubjectId,
    AcademicScopeType ScopeType,
    Guid ScopeId,
    int UnitNumber,
    string UnitTitle,
    string? Description = null);

public sealed record UpdateSyllabusUnitRequest(int UnitNumber, string UnitTitle, string? Description);
public sealed record UpdateSyllabusProgressRequest(int CompletionPercentage);

// FluentValidation Validators
public sealed class CreateSessionValidator : AbstractValidator<CreateSessionRequest>
{
    public CreateSessionValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(64);
        RuleFor(x => x.EndDate).GreaterThan(x => x.StartDate).WithMessage("End date must be after start date.");
    }
}

public sealed class CreateClassValidator : AbstractValidator<CreateClassRequest>
{
    public CreateClassValidator()
    {
        RuleFor(x => x.BranchId).NotEmpty();
        RuleFor(x => x.AcademicSessionId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
    }
}

public sealed class CreateSectionValidator : AbstractValidator<CreateSectionRequest>
{
    public CreateSectionValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Capacity).InclusiveBetween(1, 500);
    }
}

public sealed class CreateCourseValidator : AbstractValidator<CreateCourseRequest>
{
    public CreateCourseValidator()
    {
        RuleFor(x => x.BranchId).NotEmpty();
        RuleFor(x => x.AcademicSessionId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.DurationWeeks).InclusiveBetween(1, 520).When(x => x.DurationWeeks.HasValue);
    }
}

public sealed class CreateBatchValidator : AbstractValidator<CreateBatchRequest>
{
    public CreateBatchValidator()
    {
        RuleFor(x => x.CourseId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Capacity).InclusiveBetween(1, 2000);
        RuleFor(x => x.EndDate).GreaterThan(x => x.StartDate).When(x => x.EndDate.HasValue);
    }
}

public sealed class CreateSubjectValidator : AbstractValidator<CreateSubjectRequest>
{
    public CreateSubjectValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Description).MaximumLength(500);
    }
}

public sealed class CreateTimetablePeriodValidator : AbstractValidator<CreateTimetablePeriodRequest>
{
    public CreateTimetablePeriodValidator()
    {
        RuleFor(x => x.BranchId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(80);
        RuleFor(x => x.SortOrder).InclusiveBetween(1, 50);
        RuleFor(x => x.EndTime).GreaterThan(x => x.StartTime).WithMessage("Period end time must be after start time.");
    }
}

public sealed class CreateTimetableEntryValidator : AbstractValidator<CreateTimetableEntryRequest>
{
    public CreateTimetableEntryValidator()
    {
        RuleFor(x => x.BranchId).NotEmpty();
        RuleFor(x => x.AcademicSessionId).NotEmpty();
        RuleFor(x => x.SubjectId).NotEmpty();
        RuleFor(x => x.TeacherEmployeeId).NotEmpty();
        RuleFor(x => x.EndTime).GreaterThan(x => x.StartTime);
        RuleFor(x => x).Must(x => x.SectionId.HasValue ^ x.BatchId.HasValue)
            .WithMessage("Exactly one of sectionId or batchId must be supplied.");
    }
}

public sealed class CreateSyllabusUnitValidator : AbstractValidator<CreateSyllabusUnitRequest>
{
    public CreateSyllabusUnitValidator()
    {
        RuleFor(x => x.BranchId).NotEmpty();
        RuleFor(x => x.AcademicSessionId).NotEmpty();
        RuleFor(x => x.SubjectId).NotEmpty();
        RuleFor(x => x.ScopeId).NotEmpty();
        RuleFor(x => x.UnitNumber).InclusiveBetween(1, 500);
        RuleFor(x => x.UnitTitle).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}
