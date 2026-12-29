using EduCore.BuildingBlocks.Abstractions.Entitlements;
using EduCore.BuildingBlocks.Security;

using EduCore.Modules.Attendance.Models;

using EduCore.Modules.Attendance.Services;

using Microsoft.AspNetCore.Http;

using Microsoft.AspNetCore.Mvc;

using Microsoft.AspNetCore.RateLimiting;



namespace EduCore.Modules.Attendance.Controllers.V1;



[ApiController]

[Route("")]

public sealed class AttendanceController([FromServices] AttendanceAppService service) : ControllerBase

{

    [HttpGet("/api/v1/attendance/policy")]
    [RequireEntitlement(EntitlementKeys.AttendanceCore)]

    public async Task<IResult> GetPolicyAsync(CancellationToken ct)

        => (await service.GetPolicyAsync(ct)).ToHttpResult(HttpContext);



    [HttpPut("/api/v1/attendance/policy")]
    [RequireEntitlement(EntitlementKeys.AttendanceCore)]

    public async Task<IResult> UpdatePolicyAsync([FromBody] UpdateAttendancePolicyRequest req, CancellationToken ct)

        => (await service.UpdatePolicyAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/attendance/students/sessions")]
    [RequireEntitlement(EntitlementKeys.AttendanceCore)]

    public async Task<IResult> ListSessionsAsync([FromQuery] DateOnly? date, CancellationToken ct)

        => (await service.ListSessionsAsync(date, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/attendance/students/sessions")]
    [RequireEntitlement(EntitlementKeys.AttendanceCore)]

    public async Task<IResult> CreateSessionAsync([FromBody] CreateAttendanceSessionRequest req, CancellationToken ct)

        => (await service.CreateSessionAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/attendance/students/sessions/{sessionId:guid}/mark")]
    [RequireEntitlement(EntitlementKeys.AttendanceCore)]

    public async Task<IResult> MarkStudentAttendanceAsync([FromRoute] Guid sessionId, [FromBody] MarkAttendanceRequest req, CancellationToken ct)

        => (await service.MarkStudentAttendanceAsync(sessionId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/attendance/students/{studentId:guid}/summary")]
    [RequireEntitlement(EntitlementKeys.AttendanceCore)]

    public async Task<IResult> GetStudentSummaryAsync([FromRoute] Guid studentId, CancellationToken ct)

        => (await service.GetStudentSummaryAsync(studentId, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/attendance/students/shortages")]
    [RequireEntitlement(EntitlementKeys.AttendanceCore)]

    public async Task<IResult> ListShortagesAsync(CancellationToken ct)

        => (await service.ListShortagesAsync(ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/attendance/corrections")]
    [RequireEntitlement(EntitlementKeys.AttendanceCore)]

    public async Task<IResult> ListCorrectionsAsync([FromQuery] string? status, CancellationToken ct)

        => (await service.ListCorrectionsAsync(status, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/attendance/corrections")]
    [RequireEntitlement(EntitlementKeys.AttendanceCore)]

    public async Task<IResult> RequestCorrectionAsync([FromBody] RequestCorrectionRequest req, CancellationToken ct)

        => (await service.RequestCorrectionAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/attendance/corrections/{correctionId:guid}/decision")]
    [RequireEntitlement(EntitlementKeys.AttendanceCore)]

    public async Task<IResult> DecideCorrectionAsync([FromRoute] Guid correctionId, [FromBody] DecideCorrectionRequest req, CancellationToken ct)

        => (await service.DecideCorrectionAsync(correctionId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/attendance/employees")]
    [RequireEntitlement(EntitlementKeys.AttendanceCore)]

    public async Task<IResult> ListEmployeeAttendanceAsync([FromQuery] DateOnly? date, CancellationToken ct)

        => (await service.ListEmployeeAttendanceAsync(date, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/attendance/employees/check")]
    [RequireEntitlement(EntitlementKeys.AttendanceCore)]

    public async Task<IResult> RecordEmployeeAttendanceAsync([FromBody] EmployeeCheckInOutRequest req, CancellationToken ct)

        => (await service.RecordEmployeeAttendanceAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/attendance/devices")]
    [RequireEntitlement(EntitlementKeys.AttendanceDevices)]
    public async Task<IResult> ListDevicesAsync(CancellationToken ct)
        => (await service.ListDevicesAsync(ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/attendance/devices/sync-logs")]
    [RequireEntitlement(EntitlementKeys.AttendanceDevices)]
    public async Task<IResult> ListDeviceSyncLogsAsync(CancellationToken ct)
        => (await service.ListDeviceSyncLogsAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/attendance/devices")]
    [RequireEntitlement(EntitlementKeys.AttendanceDevices)]

    public async Task<IResult> RegisterDeviceAsync([FromBody] RegisterDeviceRequest req, CancellationToken ct)

        => (await service.RegisterDeviceAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/attendance/devices/{deviceCode}/sync")]
    [SkipEntitlement]

    public async Task<IResult> SyncDeviceAsync([FromRoute] string deviceCode, [FromBody] DeviceSyncRequest req, [FromHeader(Name = "X-Device-Timestamp")] string? tsHeader, [FromHeader(Name = "X-Device-Signature")] string? sigHeader, CancellationToken ct)

        => (await service.SyncDeviceAsync(deviceCode, req, tsHeader, sigHeader, ct)).ToHttpResult(HttpContext);



}

