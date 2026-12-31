using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Hr.Contracts;
using EduCare.Modules.Hr.Models;
using EduCare.Modules.Hr.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EduCare.Modules.Hr.Controllers.V1;

[ApiController]
[Route("")]
[RequireEntitlement(EntitlementKeys.HrPayroll)]
public sealed class HrController(
    [FromServices] HrAppService service,
    [FromServices] HrWorkforceService workforce) : ControllerBase
{
    [HttpGet("/api/v1/hr/dashboard")]
    public async Task<IResult> GetDashboardAsync(CancellationToken ct)
        => (await service.GetDashboardAsync(ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/hr/departments")]
    public async Task<IResult> ListDepartmentsAsync(CancellationToken ct)
        => (await service.ListDepartmentsAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/hr/departments")]
    public async Task<IResult> CreateDepartmentAsync([FromBody] CreateDepartmentRequest req, CancellationToken ct)
        => (await service.CreateDepartmentAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/hr/departments/{id:guid}")]
    public async Task<IResult> UpdateDepartmentAsync([FromRoute] Guid id, [FromBody] UpdateDepartmentRequest req, CancellationToken ct)
        => (await service.UpdateDepartmentAsync(id, req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/hr/designations")]
    public async Task<IResult> ListDesignationsAsync(CancellationToken ct)
        => (await service.ListDesignationsAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/hr/designations")]
    public async Task<IResult> CreateDesignationAsync([FromBody] CreateDesignationRequest req, CancellationToken ct)
        => (await service.CreateDesignationAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/hr/designations/{id:guid}")]
    public async Task<IResult> UpdateDesignationAsync([FromRoute] Guid id, [FromBody] UpdateDesignationRequest req, CancellationToken ct)
        => (await service.UpdateDesignationAsync(id, req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/hr/employees")]
    public async Task<IResult> ListEmployeesAsync(
        [FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] bool? teachersOnly,
        [FromQuery] string? search, [FromQuery] Guid? departmentId, [FromQuery] Guid? designationId,
        [FromQuery] Guid? branchId, [FromQuery] EmploymentType? employmentType,
        [FromQuery] EmployeeStatus? status, [FromQuery] string? sortBy, CancellationToken ct)
        => (await service.ListEmployeesAsync(page, pageSize, teachersOnly, search, departmentId, designationId, branchId, employmentType, status, sortBy, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/hr/employees")]
    public async Task<IResult> CreateEmployeeAsync([FromBody] CreateEmployeeRequest req, CancellationToken ct)
        => (await service.CreateEmployeeAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/hr/employees/{employeeId:guid}")]
    public async Task<IResult> GetEmployeeAsync([FromRoute] Guid employeeId, CancellationToken ct)
        => (await service.GetEmployeeAsync(employeeId, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/hr/employees/{employeeId:guid}")]
    public async Task<IResult> UpdateEmployeeAsync([FromRoute] Guid employeeId, [FromBody] UpdateEmployeeRequest req, CancellationToken ct)
        => (await service.UpdateEmployeeAsync(employeeId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/hr/employees/{employeeId:guid}/documents")]
    public async Task<IResult> ListEmployeeDocumentsAsync([FromRoute] Guid employeeId, CancellationToken ct)
        => (await service.ListEmployeeDocumentsAsync(employeeId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/hr/employees/{employeeId:guid}/documents")]
    public async Task<IResult> AddEmployeeDocumentAsync([FromRoute] Guid employeeId, [FromBody] AddEmployeeDocumentRequest req, CancellationToken ct)
        => (await service.AddEmployeeDocumentAsync(employeeId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/hr/documents/expiring")]
    public async Task<IResult> ListExpiringDocumentsAsync([FromQuery] int? days, CancellationToken ct)
        => (await service.ListExpiringDocumentsAsync(days, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/hr/employees/{employeeId:guid}/bank-details")]
    public async Task<IResult> GetMaskedBankDetailsAsync([FromRoute] Guid employeeId, CancellationToken ct)
        => (await service.GetMaskedBankDetailsAsync(employeeId, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/hr/employees/{employeeId:guid}/bank-details")]
    [HttpPut("/api/v1/hr/employees/{employeeId:guid}/compensation")]
    public async Task<IResult> UpsertCompensationAsync([FromRoute] Guid employeeId, [FromBody] UpsertCompensationRequest req, CancellationToken ct)
        => (await service.UpsertCompensationAsync(employeeId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/hr/employees/{employeeId:guid}/bank-details/reveal")]
    [HttpGet("/api/v1/hr/employees/{employeeId:guid}/compensation/reveal")]
    public async Task<IResult> RevealCompensationAsync([FromRoute] Guid employeeId, CancellationToken ct)
        => (await service.RevealCompensationAsync(employeeId, HttpContext.Connection.RemoteIpAddress?.ToString(), HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/hr/employees/{employeeId:guid}/separate")]
    public async Task<IResult> InitiateSeparationAsync([FromRoute] Guid employeeId, [FromBody] InitiateSeparationRequest req, CancellationToken ct)
        => (await service.InitiateSeparationAsync(employeeId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/hr/shifts")]
    public async Task<IResult> ListShiftsAsync(CancellationToken ct)
        => (await workforce.ListShiftsAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/hr/shifts")]
    public async Task<IResult> CreateShiftAsync([FromBody] CreateShiftRequest req, CancellationToken ct)
        => (await workforce.CreateShiftAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/hr/shifts/{shiftId:guid}")]
    public async Task<IResult> UpdateShiftAsync([FromRoute] Guid shiftId, [FromBody] UpdateShiftRequest req, CancellationToken ct)
        => (await workforce.UpdateShiftAsync(shiftId, req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/hr/employees/{employeeId:guid}/shifts")]
    public async Task<IResult> ListEmployeeShiftsAsync([FromRoute] Guid employeeId, CancellationToken ct)
        => (await workforce.ListEmployeeShiftsAsync(employeeId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/hr/employees/{employeeId:guid}/shifts")]
    public async Task<IResult> AssignShiftAsync([FromRoute] Guid employeeId, [FromBody] AssignShiftRequest req, CancellationToken ct)
        => (await workforce.AssignShiftAsync(employeeId, req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/hr/shifts/bulk-assign")]
    public async Task<IResult> BulkAssignShiftAsync([FromBody] BulkAssignShiftRequest req, CancellationToken ct)
        => (await workforce.BulkAssignShiftAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/hr/leave-types")]
    public async Task<IResult> ListLeaveTypesAsync(CancellationToken ct)
        => (await workforce.ListLeaveTypesAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/hr/leave-types")]
    public async Task<IResult> CreateLeaveTypeAsync([FromBody] CreateLeaveTypeRequest req, CancellationToken ct)
        => (await workforce.CreateLeaveTypeAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/hr/leave-types/seed-defaults")]
    public async Task<IResult> SeedDefaultLeaveTypesAsync(CancellationToken ct)
        => (await workforce.SeedDefaultLeaveTypesAsync(ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/hr/leaves/balances")]
    public async Task<IResult> ListLeaveBalancesAsync([FromQuery] Guid? employeeId, [FromQuery] int? year, CancellationToken ct)
        => (await workforce.ListLeaveBalancesAsync(employeeId, year, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/hr/leaves/balances/allocate")]
    public async Task<IResult> AllocateLeaveBalancesAsync([FromBody] AllocateLeaveBalancesRequest req, CancellationToken ct)
        => (await workforce.AllocateLeaveBalancesAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/hr/leaves/requests")]
    [HttpGet("/api/v1/hr/leaves")]
    public async Task<IResult> ListLeavesAsync([FromQuery] LeaveStatus? status, [FromQuery] Guid? employeeId, CancellationToken ct)
        => (await workforce.ListLeavesAsync(status, employeeId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/hr/leaves/requests")]
    [HttpPost("/api/v1/hr/leaves")]
    public async Task<IResult> ApplyLeaveAsync([FromBody] ApplyLeaveRequest req, CancellationToken ct)
        => (await workforce.ApplyLeaveAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/hr/leaves/requests/{leaveId:guid}/decision")]
    [HttpPost("/api/v1/hr/leaves/{leaveId:guid}/decision")]
    public async Task<IResult> DecideLeaveAsync([FromRoute] Guid leaveId, [FromBody] DecideLeaveRequest req, CancellationToken ct)
        => (await workforce.DecideLeaveAsync(leaveId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/hr/leaves/requests/{leaveId:guid}/cancel")]
    public async Task<IResult> CancelLeaveAsync([FromRoute] Guid leaveId, CancellationToken ct)
        => (await workforce.CancelLeaveAsync(leaveId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);
}
