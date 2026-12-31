using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Academics.Contracts;
using EduCare.Modules.Academics.Models;
using EduCare.Modules.Academics.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EduCare.Modules.Academics.Controllers.V1;

[ApiController]
[Route("")]
public sealed class AcademicsController(
    [FromServices] AcademicStructureService structure,
    [FromServices] TimetableEngineService timetable,
    [FromServices] SyllabusAppService syllabus) : ControllerBase
{
    // ─── Academic Sessions ────────────────────────────────────────────────────

    [HttpGet("/api/v1/sessions")]
    [HttpGet("/api/v1/academics/sessions")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> ListSessionsAsync(CancellationToken ct)
        => (await structure.ListSessionsAsync(ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/sessions/active")]
    [HttpGet("/api/v1/academics/sessions/active")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> GetActiveSessionAsync(CancellationToken ct)
        => (await structure.GetActiveSessionAsync(ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/sessions/{sessionId:guid}")]
    [HttpGet("/api/v1/academics/sessions/{sessionId:guid}")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> GetSessionByIdAsync([FromRoute] Guid sessionId, CancellationToken ct)
        => (await structure.GetSessionByIdAsync(sessionId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/sessions")]
    [HttpPost("/api/v1/academics/sessions")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> CreateSessionAsync([FromBody] CreateSessionRequest req, CancellationToken ct)
        => (await structure.CreateSessionAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/sessions/{sessionId:guid}")]
    [HttpPut("/api/v1/academics/sessions/{sessionId:guid}")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> UpdateSessionAsync([FromRoute] Guid sessionId, [FromBody] UpdateSessionRequest req, CancellationToken ct)
        => (await structure.UpdateSessionAsync(sessionId, req, ct)).ToHttpResult(HttpContext);

    [HttpPatch("/api/v1/sessions/{sessionId:guid}/active")]
    [HttpPatch("/api/v1/academics/sessions/{sessionId:guid}/active")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> ActivateSessionAsync([FromRoute] Guid sessionId, CancellationToken ct)
        => (await structure.ActivateSessionAsync(sessionId, ct)).ToHttpResult(HttpContext);

    [HttpPatch("/api/v1/sessions/{sessionId:guid}/close")]
    [HttpPatch("/api/v1/academics/sessions/{sessionId:guid}/close")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> CloseSessionAsync([FromRoute] Guid sessionId, CancellationToken ct)
        => (await structure.CloseSessionAsync(sessionId, ct)).ToHttpResult(HttpContext);

    // ─── School Mode: Classes & Sections ──────────────────────────────────────

    [HttpGet("/api/v1/classes")]
    [HttpGet("/api/v1/academics/classes")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> ListClassesAsync([FromQuery] Guid? branchId, [FromQuery] Guid? sessionId, [FromQuery] bool? isActive, CancellationToken ct)
        => (await structure.ListClassesAsync(branchId, sessionId, isActive, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/classes/{classId:guid}")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> GetClassByIdAsync([FromRoute] Guid classId, CancellationToken ct)
        => (await structure.GetClassByIdAsync(classId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/classes")]
    [HttpPost("/api/v1/academics/classes")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> CreateClassAsync([FromBody] CreateClassRequest req, CancellationToken ct)
        => (await structure.CreateClassAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/classes/{classId:guid}")]
    [HttpPut("/api/v1/academics/classes/{classId:guid}")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> UpdateClassAsync([FromRoute] Guid classId, [FromBody] UpdateClassRequest req, CancellationToken ct)
        => (await structure.UpdateClassAsync(classId, req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/academics/sections")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> ListSectionsAsync([FromQuery] Guid? classId, CancellationToken ct)
        => (await structure.ListSectionsAsync(classId, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/classes/{classId:guid}/sections")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> ListSectionsByClassAsync([FromRoute] Guid classId, CancellationToken ct)
        => (await structure.ListSectionsAsync(classId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/academics/sections")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> CreateSectionAsync([FromBody] CreateSectionRequest req, CancellationToken ct)
        => (await structure.CreateSectionAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/classes/{classId:guid}/sections")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> CreateSectionForClassAsync([FromRoute] Guid classId, [FromBody] CreateSectionRequest req, CancellationToken ct)
        => (await structure.CreateSectionAsync(req with { ClassId = classId }, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/sections/{sectionId:guid}")]
    [HttpPut("/api/v1/academics/sections/{sectionId:guid}")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> UpdateSectionAsync([FromRoute] Guid sectionId, [FromBody] UpdateSectionRequest req, CancellationToken ct)
        => (await structure.UpdateSectionAsync(sectionId, req, ct)).ToHttpResult(HttpContext);

    // ─── Coaching Mode: Courses & Batches ─────────────────────────────────────

    [HttpGet("/api/v1/courses")]
    [HttpGet("/api/v1/academics/courses")]
    [RequireEntitlement(EntitlementKeys.AcademicCoaching)]
    public async Task<IResult> ListCoursesAsync([FromQuery] Guid? branchId, [FromQuery] Guid? sessionId, [FromQuery] bool? isActive, CancellationToken ct)
        => (await structure.ListCoursesAsync(branchId, sessionId, isActive, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/courses/{courseId:guid}")]
    [RequireEntitlement(EntitlementKeys.AcademicCoaching)]
    public async Task<IResult> GetCourseByIdAsync([FromRoute] Guid courseId, CancellationToken ct)
        => (await structure.GetCourseByIdAsync(courseId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/courses")]
    [HttpPost("/api/v1/academics/courses")]
    [RequireEntitlement(EntitlementKeys.AcademicCoaching)]
    public async Task<IResult> CreateCourseAsync([FromBody] CreateCourseRequest req, CancellationToken ct)
        => (await structure.CreateCourseAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/courses/{courseId:guid}")]
    [HttpPut("/api/v1/academics/courses/{courseId:guid}")]
    [RequireEntitlement(EntitlementKeys.AcademicCoaching)]
    public async Task<IResult> UpdateCourseAsync([FromRoute] Guid courseId, [FromBody] UpdateCourseRequest req, CancellationToken ct)
        => (await structure.UpdateCourseAsync(courseId, req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/batches")]
    [HttpGet("/api/v1/academics/batches")]
    [RequireEntitlement(EntitlementKeys.AcademicCoaching)]
    public async Task<IResult> ListBatchesAsync([FromQuery] Guid? courseId, [FromQuery] BatchStatus? status, CancellationToken ct)
        => (await structure.ListBatchesAsync(courseId, status, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/batches/{batchId:guid}")]
    [RequireEntitlement(EntitlementKeys.AcademicCoaching)]
    public async Task<IResult> GetBatchByIdAsync([FromRoute] Guid batchId, CancellationToken ct)
        => (await structure.GetBatchByIdAsync(batchId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/batches")]
    [HttpPost("/api/v1/academics/batches")]
    [RequireEntitlement(EntitlementKeys.AcademicCoaching)]
    public async Task<IResult> CreateBatchAsync([FromBody] CreateBatchRequest req, CancellationToken ct)
        => (await structure.CreateBatchAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/batches/{batchId:guid}")]
    [HttpPut("/api/v1/academics/batches/{batchId:guid}")]
    [RequireEntitlement(EntitlementKeys.AcademicCoaching)]
    public async Task<IResult> UpdateBatchAsync([FromRoute] Guid batchId, [FromBody] UpdateBatchRequest req, CancellationToken ct)
        => (await structure.UpdateBatchAsync(batchId, req, ct)).ToHttpResult(HttpContext);

    // ─── Shared Subjects ──────────────────────────────────────────────────────

    [HttpGet("/api/v1/subjects")]
    [HttpGet("/api/v1/academics/subjects")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> ListSubjectsAsync([FromQuery] string? search, [FromQuery] SubjectType? subjectType, [FromQuery] bool? isActive, CancellationToken ct)
        => (await structure.ListSubjectsAsync(search, subjectType, isActive, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/subjects/{subjectId:guid}")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> GetSubjectByIdAsync([FromRoute] Guid subjectId, CancellationToken ct)
        => (await structure.GetSubjectByIdAsync(subjectId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/subjects")]
    [HttpPost("/api/v1/academics/subjects")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> CreateSubjectAsync([FromBody] CreateSubjectRequest req, CancellationToken ct)
        => (await structure.CreateSubjectAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/subjects/{subjectId:guid}")]
    [HttpPut("/api/v1/academics/subjects/{subjectId:guid}")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> UpdateSubjectAsync([FromRoute] Guid subjectId, [FromBody] UpdateSubjectRequest req, CancellationToken ct)
        => (await structure.UpdateSubjectAsync(subjectId, req, ct)).ToHttpResult(HttpContext);

    // ─── Teacher Allocations ──────────────────────────────────────────────────

    [HttpGet("/api/v1/teacher-allocations")]
    [HttpGet("/api/v1/academics/teacher-assignments")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> ListTeacherAllocationsAsync(
        [FromQuery] Guid? teacherEmployeeId,
        [FromQuery] Guid? subjectId,
        [FromQuery] Guid? sectionId,
        [FromQuery] Guid? batchId,
        [FromQuery] Guid? sessionId,
        CancellationToken ct)
        => (await structure.ListTeacherAllocationsAsync(teacherEmployeeId, subjectId, sectionId, batchId, sessionId, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/teacher-allocations/{teacherEmployeeId:guid}/workload")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> GetTeacherWorkloadAsync([FromRoute] Guid teacherEmployeeId, [FromQuery] Guid? sessionId, CancellationToken ct)
        => (await structure.GetTeacherWorkloadAsync(teacherEmployeeId, sessionId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/teacher-allocations")]
    [HttpPost("/api/v1/academics/teacher-assignments")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> AssignTeacherAsync([FromBody] AssignTeacherRequest req, CancellationToken ct)
        => (await structure.AssignTeacherAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/teacher-allocations/{allocationId:guid}")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> UpdateTeacherAllocationAsync([FromRoute] Guid allocationId, [FromBody] UpdateTeacherAllocationRequest req, CancellationToken ct)
        => (await structure.UpdateTeacherAllocationAsync(allocationId, req, ct)).ToHttpResult(HttpContext);

    [HttpDelete("/api/v1/teacher-allocations/{allocationId:guid}")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> DeleteTeacherAllocationAsync([FromRoute] Guid allocationId, CancellationToken ct)
        => (await structure.DeleteTeacherAllocationAsync(allocationId, ct)).ToHttpResult(HttpContext);

    // ─── Rooms & Timetable Periods ────────────────────────────────────────────

    [HttpGet("/api/v1/timetable/rooms")]
    [RequireEntitlement(EntitlementKeys.AcademicTimetable)]
    public async Task<IResult> ListRoomsAsync([FromQuery] Guid? branchId, CancellationToken ct)
        => (await timetable.ListRoomsAsync(branchId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/timetable/rooms")]
    [RequireEntitlement(EntitlementKeys.AcademicTimetable)]
    public async Task<IResult> CreateRoomAsync([FromBody] CreateRoomRequest req, CancellationToken ct)
        => (await timetable.CreateRoomAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/timetable/rooms/{roomId:guid}")]
    [RequireEntitlement(EntitlementKeys.AcademicTimetable)]
    public async Task<IResult> UpdateRoomAsync([FromRoute] Guid roomId, [FromBody] UpdateRoomRequest req, CancellationToken ct)
        => (await timetable.UpdateRoomAsync(roomId, req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/timetable/periods")]
    [RequireEntitlement(EntitlementKeys.AcademicTimetable)]
    public async Task<IResult> ListPeriodsAsync([FromQuery] Guid? branchId, CancellationToken ct)
        => (await timetable.ListPeriodsAsync(branchId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/timetable/periods")]
    [RequireEntitlement(EntitlementKeys.AcademicTimetable)]
    public async Task<IResult> CreatePeriodAsync([FromBody] CreateTimetablePeriodRequest req, CancellationToken ct)
        => (await timetable.CreatePeriodAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/timetable/periods/{periodId:guid}")]
    [RequireEntitlement(EntitlementKeys.AcademicTimetable)]
    public async Task<IResult> UpdatePeriodAsync([FromRoute] Guid periodId, [FromBody] UpdateTimetablePeriodRequest req, CancellationToken ct)
        => (await timetable.UpdatePeriodAsync(periodId, req, ct)).ToHttpResult(HttpContext);

    [HttpDelete("/api/v1/timetable/periods/{periodId:guid}")]
    [RequireEntitlement(EntitlementKeys.AcademicTimetable)]
    public async Task<IResult> DeletePeriodAsync([FromRoute] Guid periodId, CancellationToken ct)
        => (await timetable.DeletePeriodAsync(periodId, ct)).ToHttpResult(HttpContext);

    // ─── Timetable Entries, Conflicts, Publishing & Substitutes ──────────────

    [HttpGet("/api/v1/timetable/entries")]
    [RequireEntitlement(EntitlementKeys.AcademicTimetable)]
    public async Task<IResult> ListEntriesAsync(
        [FromQuery] Guid? academicSessionId,
        [FromQuery] Guid? branchId,
        [FromQuery] Guid? sectionId,
        [FromQuery] Guid? batchId,
        [FromQuery] Guid? teacherEmployeeId,
        [FromQuery] Guid? roomId,
        [FromQuery] DayOfWeek? dayOfWeek,
        [FromQuery] string? status,
        CancellationToken ct)
        => (await timetable.ListEntriesAsync(academicSessionId, branchId, sectionId, batchId, teacherEmployeeId, roomId, dayOfWeek, status, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/timetable/entries")]
    [RequireEntitlement(EntitlementKeys.AcademicTimetable)]
    public async Task<IResult> CreateEntryAsync([FromBody] CreateTimetableEntryRequest req, CancellationToken ct)
        => (await timetable.CreateEntryAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/timetable/entries/{entryId:guid}")]
    [RequireEntitlement(EntitlementKeys.AcademicTimetable)]
    public async Task<IResult> UpdateEntryAsync([FromRoute] Guid entryId, [FromBody] UpdateTimetableEntryRequest req, CancellationToken ct)
        => (await timetable.UpdateEntryAsync(entryId, req, ct)).ToHttpResult(HttpContext);

    [HttpDelete("/api/v1/timetable/entries/{entryId:guid}")]
    [RequireEntitlement(EntitlementKeys.AcademicTimetable)]
    public async Task<IResult> DeleteEntryAsync([FromRoute] Guid entryId, CancellationToken ct)
        => (await timetable.DeleteEntryAsync(entryId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/timetable/validate-conflicts")]
    [RequireEntitlement(EntitlementKeys.AcademicTimetable)]
    public async Task<IResult> ValidateConflictsAsync([FromBody] ValidateConflictsRequest req, CancellationToken ct)
        => (await timetable.ValidateConflictsAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/timetable/publish")]
    [RequireEntitlement(EntitlementKeys.AcademicTimetable)]
    public async Task<IResult> PublishTimetableAsync([FromBody] PublishTimetableRequest req, CancellationToken ct)
        => (await timetable.PublishTimetableAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/timetable/entries/{entryId:guid}/publish")]
    [RequireEntitlement(EntitlementKeys.AcademicTimetable)]
    public async Task<IResult> PublishEntryAsync([FromRoute] Guid entryId, CancellationToken ct)
        => (await timetable.PublishEntryAsync(entryId, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/timetable/substitute-suggestions")]
    [RequireEntitlement(EntitlementKeys.AcademicTimetable)]
    public async Task<IResult> SuggestSubstitutesQueryAsync(
        [FromQuery] DateOnly date,
        [FromQuery] Guid? entryId,
        [FromQuery] Guid? branchId,
        [FromQuery] Guid? academicSessionId,
        [FromQuery] Guid? periodId,
        [FromQuery] Guid? absentTeacherEmployeeId,
        [FromQuery] Guid? sectionId,
        [FromQuery] Guid? batchId,
        [FromQuery] Guid? subjectId,
        CancellationToken ct)
        => (await timetable.SuggestSubstitutesAsync(entryId, date, branchId, academicSessionId, periodId, absentTeacherEmployeeId, sectionId, batchId, subjectId, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/timetable/entries/{entryId:guid}/substitutes")]
    [RequireEntitlement(EntitlementKeys.AcademicTimetable)]
    public async Task<IResult> SuggestSubstitutesAsync([FromRoute] Guid entryId, [FromQuery] DateOnly date, CancellationToken ct)
        => (await timetable.SuggestSubstitutesAsync(entryId, date, null, null, null, null, null, null, null, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/timetable/substitutes")]
    [RequireEntitlement(EntitlementKeys.AcademicTimetable)]
    public async Task<IResult> ListSubstitutesAsync([FromQuery] Guid? branchId, [FromQuery] DateOnly? date, CancellationToken ct)
        => (await timetable.ListSubstitutesAsync(branchId, date, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/timetable/substitutes")]
    [RequireEntitlement(EntitlementKeys.AcademicTimetable)]
    public async Task<IResult> AssignSubstituteAsync([FromBody] AssignSubstituteRequest req, CancellationToken ct)
        => (await timetable.AssignSubstituteAsync(req, ct)).ToHttpResult(HttpContext);

    // ─── Syllabus Progress ────────────────────────────────────────────────────

    [HttpGet("/api/v1/syllabus/{subjectId:guid}")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> ListSyllabusUnitsAsync(
        [FromRoute] Guid subjectId,
        [FromQuery] AcademicScopeType? scopeType,
        [FromQuery] Guid? scopeId,
        CancellationToken ct)
        => (await syllabus.ListUnitsAsync(subjectId, scopeType, scopeId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/syllabus/{subjectId:guid}/units")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> CreateSyllabusUnitAsync([FromRoute] Guid subjectId, [FromBody] CreateSyllabusUnitRequest req, CancellationToken ct)
        => (await syllabus.CreateUnitAsync(req with { SubjectId = subjectId }, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/syllabus/{subjectId:guid}/units/{unitId:guid}")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> UpdateSyllabusUnitAsync([FromRoute] Guid subjectId, [FromRoute] Guid unitId, [FromBody] UpdateSyllabusUnitRequest req, CancellationToken ct)
        => (await syllabus.UpdateUnitAsync(subjectId, unitId, req, ct)).ToHttpResult(HttpContext);

    [HttpPatch("/api/v1/syllabus/{subjectId:guid}/units/{unitId:guid}/progress")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> UpdateSyllabusProgressAsync([FromRoute] Guid subjectId, [FromRoute] Guid unitId, [FromBody] UpdateSyllabusProgressRequest req, CancellationToken ct)
        => (await syllabus.UpdateProgressAsync(subjectId, unitId, req, ct)).ToHttpResult(HttpContext);
}
