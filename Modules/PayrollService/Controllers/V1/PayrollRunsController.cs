using EduCore.BuildingBlocks.Abstractions.Entitlements;
using EduCore.BuildingBlocks.Security;

using EduCore.Modules.Payroll.Models;

using EduCore.Modules.Payroll.Services;

using Microsoft.AspNetCore.Http;

using Microsoft.AspNetCore.Mvc;

using Microsoft.AspNetCore.RateLimiting;



namespace EduCore.Modules.Payroll.Controllers.V1;



[ApiController]

[Route("api/v1/payroll")]

[RequireEntitlement(EntitlementKeys.HrPayroll)]
public sealed class PayrollRunsController([FromServices] PayrollAppService service) : ControllerBase

{

    [HttpGet("components")]

    public async Task<IResult> ListComponentsAsync(CancellationToken ct)

        => (await service.ListComponentsAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("components")]

    public async Task<IResult> CreateComponentAsync([FromBody] CreateSalaryComponentRequest req, CancellationToken ct)

        => (await service.CreateComponentAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpGet("runs")]

    public async Task<IResult> ListPayrollRunsAsync(CancellationToken ct)

        => (await service.ListPayrollRunsAsync(ct)).ToHttpResult(HttpContext);



    [HttpGet("runs/{runId:guid}")]
    public async Task<IResult> GetPayrollRunAsync(Guid runId, CancellationToken ct)
        => (await service.GetPayrollRunAsync(runId, ct)).ToHttpResult(HttpContext);

    [HttpGet("payslips/{payslipId:guid}/pdf")]
    public async Task<IResult> GetPayslipPdfAsync(Guid payslipId, CancellationToken ct)
        => (await service.GetPayslipPdfAsync(payslipId, ct)).ToHttpResult(HttpContext);

    [HttpPost("runs")]

    public async Task<IResult> PreparePayrollRunAsync([FromBody] PreparePayrollRunRequest req, CancellationToken ct)

        => (await service.PreparePayrollRunAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpPost("runs/{runId:guid}/approve")]

    public async Task<IResult> ApprovePayrollRunAsync(Guid runId, CancellationToken ct)

        => (await service.ApprovePayrollRunAsync(runId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpPost("runs/{runId:guid}/execute")]

    public async Task<IResult> ExecutePayrollRunAsync(Guid runId, [FromBody] ExecutePayrollRequest req, CancellationToken ct)

        => (await service.ExecutePayrollRunAsync(runId, req, ct)).ToHttpResult(HttpContext);



}

