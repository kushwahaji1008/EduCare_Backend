using EduCore.BuildingBlocks.Abstractions.Entitlements;
using EduCore.BuildingBlocks.Security;

using EduCore.Modules.Hr.Contracts;
using EduCore.Modules.Hr.Models;

using EduCore.Modules.Hr.Services;

using Microsoft.AspNetCore.Http;

using Microsoft.AspNetCore.Mvc;

using Microsoft.AspNetCore.RateLimiting;



namespace EduCore.Modules.Hr.Controllers.V1;



[ApiController]

[Route("")]

[RequireEntitlement(EntitlementKeys.HrPayroll)]
public sealed class HrController([FromServices] HrAppService service) : ControllerBase

{

    [HttpGet("/api/v1/hr/departments")]

    public async Task<IResult> ListDepartmentsAsync(CancellationToken ct)

        => (await service.ListDepartmentsAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/hr/departments")]

    public async Task<IResult> CreateDepartmentAsync([FromBody] CreateDepartmentRequest req, CancellationToken ct)

        => (await service.CreateDepartmentAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/hr/designations")]

    public async Task<IResult> ListDesignationsAsync(CancellationToken ct)

        => (await service.ListDesignationsAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/hr/designations")]

    public async Task<IResult> CreateDesignationAsync([FromBody] CreateDesignationRequest req, CancellationToken ct)

        => (await service.CreateDesignationAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/hr/employees")]

    public async Task<IResult> ListEmployeesAsync([FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] bool? teachersOnly, CancellationToken ct)

        => (await service.ListEmployeesAsync(page, pageSize, teachersOnly, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/hr/employees")]

    public async Task<IResult> CreateEmployeeAsync([FromBody] CreateEmployeeRequest req, CancellationToken ct)

        => (await service.CreateEmployeeAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/hr/employees/{employeeId:guid}")]

    public async Task<IResult> GetEmployeeAsync([FromRoute] Guid employeeId, CancellationToken ct)

        => (await service.GetEmployeeAsync(employeeId, ct)).ToHttpResult(HttpContext);



    [HttpPut("/api/v1/hr/employees/{employeeId:guid}/compensation")]

    public async Task<IResult> UpsertCompensationAsync([FromRoute] Guid employeeId, [FromBody] UpsertCompensationRequest req, CancellationToken ct)

        => (await service.UpsertCompensationAsync(employeeId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/hr/employees/{employeeId:guid}/compensation/reveal")]

    public async Task<IResult> RevealCompensationAsync([FromRoute] Guid employeeId, CancellationToken ct)

        => (await service.RevealCompensationAsync(employeeId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/hr/employees/{employeeId:guid}/separate")]

    public async Task<IResult> InitiateSeparationAsync([FromRoute] Guid employeeId, [FromBody] InitiateSeparationRequest req, CancellationToken ct)

        => (await service.InitiateSeparationAsync(employeeId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/hr/documents/expiring")]

    public async Task<IResult> ListExpiringDocumentsAsync([FromQuery] int? days, CancellationToken ct)

        => (await service.ListExpiringDocumentsAsync(days, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/hr/leave-types")]

    public async Task<IResult> ListLeaveTypesAsync(CancellationToken ct)

        => (await service.ListLeaveTypesAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/hr/leave-types")]

    public async Task<IResult> CreateLeaveTypeAsync([FromBody] CreateLeaveTypeRequest req, CancellationToken ct)

        => (await service.CreateLeaveTypeAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/hr/leaves")]

    public async Task<IResult> ListLeavesAsync([FromQuery] LeaveStatus? status, CancellationToken ct)

        => (await service.ListLeavesAsync(status, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/hr/leaves")]

    public async Task<IResult> ApplyLeaveAsync([FromBody] ApplyLeaveRequest req, CancellationToken ct)

        => (await service.ApplyLeaveAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/hr/leaves/{leaveId:guid}/decision")]

    public async Task<IResult> DecideLeaveAsync([FromRoute] Guid leaveId, [FromBody] DecideLeaveRequest req, CancellationToken ct)

        => (await service.DecideLeaveAsync(leaveId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/hr/shifts")]

    public async Task<IResult> ListShiftsAsync(CancellationToken ct)

        => (await service.ListShiftsAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/hr/shifts")]

    public async Task<IResult> CreateShiftAsync([FromBody] CreateShiftRequest req, CancellationToken ct)

        => (await service.CreateShiftAsync(req, ct)).ToHttpResult(HttpContext);



}

