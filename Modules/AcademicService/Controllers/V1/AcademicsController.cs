using EduCore.BuildingBlocks.Abstractions.Entitlements;
using EduCore.BuildingBlocks.Security;
using EduCore.Modules.Academics.Models;
using EduCore.Modules.Academics.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EduCore.Modules.Academics.Controllers.V1;

[ApiController]
[Route("")]
public sealed class AcademicsController([FromServices] AcademicsAppService service) : ControllerBase
{
    [HttpGet("/api/v1/academics/sessions")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> ListSessionsAsync(CancellationToken ct)
        => (await service.ListSessionsAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/academics/sessions")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> CreateSessionAsync([FromBody] CreateSessionRequest req, CancellationToken ct)
        => (await service.CreateSessionAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/academics/classes")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> ListClassesAsync(CancellationToken ct)
        => (await service.ListClassesAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/academics/classes")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> CreateClassAsync([FromBody] CreateClassRequest req, CancellationToken ct)
        => (await service.CreateClassAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/academics/sections")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> ListSectionsAsync([FromQuery] Guid? classId, CancellationToken ct)
        => (await service.ListSectionsAsync(classId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/academics/sections")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> CreateSectionAsync([FromBody] CreateSectionRequest req, CancellationToken ct)
        => (await service.CreateSectionAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/academics/courses")]
    [RequireEntitlement(EntitlementKeys.AcademicCoaching)]
    public async Task<IResult> ListCoursesAsync(CancellationToken ct)
        => (await service.ListCoursesAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/academics/courses")]
    [RequireEntitlement(EntitlementKeys.AcademicCoaching)]
    public async Task<IResult> CreateCourseAsync([FromBody] CreateCourseRequest req, CancellationToken ct)
        => (await service.CreateCourseAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/academics/batches")]
    [RequireEntitlement(EntitlementKeys.AcademicCoaching)]
    public async Task<IResult> ListBatchesAsync([FromQuery] Guid? courseId, CancellationToken ct)
        => (await service.ListBatchesAsync(courseId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/academics/batches")]
    [RequireEntitlement(EntitlementKeys.AcademicCoaching)]
    public async Task<IResult> CreateBatchAsync([FromBody] CreateBatchRequest req, CancellationToken ct)
        => (await service.CreateBatchAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/academics/subjects")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> ListSubjectsAsync(CancellationToken ct)
        => (await service.ListSubjectsAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/academics/subjects")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> CreateSubjectAsync([FromBody] CreateSubjectRequest req, CancellationToken ct)
        => (await service.CreateSubjectAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/academics/teacher-assignments")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> ListTeacherAssignmentsAsync(CancellationToken ct)
        => (await service.ListTeacherAssignmentsAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/academics/teacher-assignments")]
    [RequireEntitlement(EntitlementKeys.Core)]
    public async Task<IResult> AssignTeacherAsync([FromBody] AssignTeacherRequest req, CancellationToken ct)
        => (await service.AssignTeacherAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/timetable/rooms")]
    [RequireEntitlement(EntitlementKeys.AcademicTimetable)]
    public async Task<IResult> ListRoomsAsync(CancellationToken ct)
        => (await service.ListRoomsAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/timetable/rooms")]
    [RequireEntitlement(EntitlementKeys.AcademicTimetable)]
    public async Task<IResult> CreateRoomAsync([FromBody] CreateRoomRequest req, CancellationToken ct)
        => (await service.CreateRoomAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/timetable/entries")]
    [RequireEntitlement(EntitlementKeys.AcademicTimetable)]
    public async Task<IResult> ListEntriesAsync([FromQuery] Guid? academicSessionId, CancellationToken ct)
        => (await service.ListEntriesAsync(academicSessionId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/timetable/entries")]
    [RequireEntitlement(EntitlementKeys.AcademicTimetable)]
    public async Task<IResult> CreateEntryAsync([FromBody] CreateTimetableEntryRequest req, CancellationToken ct)
        => (await service.CreateEntryAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/timetable/entries/{entryId:guid}/publish")]
    [RequireEntitlement(EntitlementKeys.AcademicTimetable)]
    public async Task<IResult> PublishEntryAsync([FromRoute] Guid entryId, CancellationToken ct)
        => (await service.PublishEntryAsync(entryId, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/timetable/entries/{entryId:guid}/substitutes")]
    [RequireEntitlement(EntitlementKeys.AcademicTimetable)]
    public async Task<IResult> SuggestSubstitutesAsync([FromRoute] Guid entryId, [FromQuery] DateOnly date, CancellationToken ct)
        => (await service.SuggestSubstitutesAsync(entryId, date, ct)).ToHttpResult(HttpContext);

}
