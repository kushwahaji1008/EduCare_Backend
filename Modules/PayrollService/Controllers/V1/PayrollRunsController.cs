using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Payroll.Models;
using EduCare.Modules.Payroll.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EduCare.Modules.Payroll.Controllers.V1;

[ApiController]
[Route("api/v1/payroll")]
[RequireEntitlement(EntitlementKeys.HrPayroll)]
public sealed class PayrollRunsController(
    [FromServices] PayrollAppService service,
    [FromServices] PayrollConfigService config) : ControllerBase
{
    [HttpGet("dashboard")]
    public async Task<IResult> GetDashboardAsync(CancellationToken ct)
        => (await service.GetDashboardAsync(ct)).ToHttpResult(HttpContext);

    [HttpGet("components")]
    public async Task<IResult> ListComponentsAsync(CancellationToken ct)
        => (await config.ListComponentsAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("components")]
    public async Task<IResult> CreateComponentAsync([FromBody] CreateSalaryComponentRequest req, CancellationToken ct)
        => (await config.CreateComponentAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPut("components/{id:guid}")]
    public async Task<IResult> UpdateComponentAsync([FromRoute] Guid id, [FromBody] UpdateSalaryComponentRequest req, CancellationToken ct)
        => (await config.UpdateComponentAsync(id, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("structures")]
    public async Task<IResult> ListStructuresAsync(CancellationToken ct)
        => (await config.ListStructuresAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("structures")]
    public async Task<IResult> CreateStructureAsync([FromBody] CreateSalaryStructureRequest req, CancellationToken ct)
        => (await config.CreateStructureAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPut("structures/{id:guid}")]
    public async Task<IResult> UpdateStructureAsync([FromRoute] Guid id, [FromBody] UpdateSalaryStructureRequest req, CancellationToken ct)
        => (await config.UpdateStructureAsync(id, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("employees/{empId:guid}/assignments")]
    public async Task<IResult> ListEmployeeAssignmentsAsync([FromRoute] Guid empId, CancellationToken ct)
        => (await config.ListEmployeeAssignmentsAsync(empId, ct)).ToHttpResult(HttpContext);

    [HttpPost("employees/{empId:guid}/assignments")]
    public async Task<IResult> AssignEmployeeSalaryAsync([FromRoute] Guid empId, [FromBody] AssignEmployeeSalaryRequest req, CancellationToken ct)
        => (await config.AssignEmployeeSalaryAsync(empId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("statutory-rules")]
    public async Task<IResult> ListStatutoryRulesAsync(CancellationToken ct)
        => (await config.ListStatutoryRulesAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("statutory-rules")]
    public async Task<IResult> CreateStatutoryRuleAsync([FromBody] CreateStatutoryRuleRequest req, CancellationToken ct)
        => (await config.CreateStatutoryRuleAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("runs")]
    public async Task<IResult> ListPayrollRunsAsync(CancellationToken ct)
        => (await service.ListPayrollRunsAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("runs")]
    public async Task<IResult> PreparePayrollRunAsync([FromBody] PreparePayrollRunRequest req, CancellationToken ct)
        => (await service.PreparePayrollRunAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("runs/{runId:guid}")]
    public async Task<IResult> GetPayrollRunAsync([FromRoute] Guid runId, CancellationToken ct)
        => (await service.GetPayrollRunAsync(runId, ct)).ToHttpResult(HttpContext);

    [HttpPatch("runs/{runId:guid}/items/{itemId:guid}")]
    public async Task<IResult> AdjustPayrollItemAsync([FromRoute] Guid runId, [FromRoute] Guid itemId, [FromBody] AdjustPayrollItemRequest req, CancellationToken ct)
        => (await service.AdjustPayrollItemAsync(runId, itemId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("runs/{runId:guid}/submit")]
    public async Task<IResult> SubmitPayrollRunAsync([FromRoute] Guid runId, CancellationToken ct)
        => (await service.SubmitPayrollRunAsync(runId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("runs/{runId:guid}/approve")]
    public async Task<IResult> ApprovePayrollRunAsync([FromRoute] Guid runId, [FromBody] DecidePayrollRunRequest? req, CancellationToken ct)
        => (await service.ApprovePayrollRunAsync(runId, req?.Remarks, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("runs/{runId:guid}/reject")]
    public async Task<IResult> RejectPayrollRunAsync([FromRoute] Guid runId, [FromBody] DecidePayrollRunRequest? req, CancellationToken ct)
        => (await service.RejectPayrollRunAsync(runId, req?.Remarks, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("runs/{runId:guid}/execute")]
    public async Task<IResult> ExecutePayrollRunAsync([FromRoute] Guid runId, [FromBody] ExecutePayrollRequest req, CancellationToken ct)
        => (await service.ExecutePayrollRunAsync(runId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("runs/{runId:guid}/bank-export")]
    public async Task<IResult> ExportBankTransferCsvAsync([FromRoute] Guid runId, CancellationToken ct)
        => (await service.ExportBankTransferCsvAsync(runId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("payslips/me")]
    public async Task<IResult> ListMyPayslipsAsync(CancellationToken ct)
        => (await service.ListMyPayslipsAsync(ct)).ToHttpResult(HttpContext);

    [HttpGet("payslips/{itemId:guid}/pdf")]
    public async Task<IResult> GetPayslipPdfAsync([FromRoute] Guid itemId, CancellationToken ct)
        => (await service.GetPayslipPdfAsync(itemId, ct)).ToHttpResult(HttpContext);
}
