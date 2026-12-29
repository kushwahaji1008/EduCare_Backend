using EduCore.BuildingBlocks.Abstractions.Entitlements;
using EduCore.BuildingBlocks.Security;

using EduCore.Modules.Analytics.Models;

using EduCore.Modules.Analytics.Services;

using Microsoft.AspNetCore.Http;

using Microsoft.AspNetCore.Mvc;

using Microsoft.AspNetCore.RateLimiting;



namespace EduCore.Modules.Analytics.Controllers.V1;



[ApiController]

[Route("")]

[RequireEntitlement(EntitlementKeys.AnalyticsIntelligence)]
public sealed class AnalyticsController([FromServices] AnalyticsAppService service) : ControllerBase

{

    [HttpGet("/api/v1/dynamic/fields")]

    public async Task<IResult> ListCustomFieldsAsync([FromQuery] string? entityType, CancellationToken ct)

        => (await service.ListCustomFieldsAsync(entityType, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/dynamic/fields")]

    public async Task<IResult> CreateCustomFieldAsync([FromBody] CreateCustomFieldRequest req, CancellationToken ct)

        => (await service.CreateCustomFieldAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpPut("/api/v1/dynamic/fields/{fieldId:guid}/values")]

    public async Task<IResult> SetCustomFieldValueAsync([FromRoute] Guid fieldId, [FromBody] SetCustomFieldValueRequest req, CancellationToken ct)

        => (await service.SetCustomFieldValueAsync(fieldId, req, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/dynamic/approval-flows")]

    public async Task<IResult> ListApprovalFlowsAsync(CancellationToken ct)

        => (await service.ListApprovalFlowsAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/dynamic/approval-flows")]

    public async Task<IResult> CreateApprovalFlowAsync([FromBody] CreateApprovalFlowRequest req, CancellationToken ct)

        => (await service.CreateApprovalFlowAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/workflows")]

    public async Task<IResult> ListWorkflowsAsync(CancellationToken ct)

        => (await service.ListWorkflowsAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/workflows")]

    public async Task<IResult> CreateWorkflowAsync([FromBody] CreateWorkflowRequest req, CancellationToken ct)

        => (await service.CreateWorkflowAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/workflows/{workflowId:guid}/trigger")]

    public async Task<IResult> TriggerWorkflowAsync([FromRoute] Guid workflowId, [FromBody] TriggerWorkflowRequest req, CancellationToken ct)

        => (await service.TriggerWorkflowAsync(workflowId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/workflows/executions")]

    public async Task<IResult> ListWorkflowExecutionsAsync(CancellationToken ct)

        => (await service.ListWorkflowExecutionsAsync(ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/reports")]
    public IResult ListReports()
        => service.ListAvailableReports().ToHttpResult(HttpContext);

    [HttpGet("/api/v1/reports/dashboard")]
    [HttpGet("/api/v1/dashboards/summary")]
    public async Task<IResult> GetRoleScopedDashboardAsync(CancellationToken ct)

        => (await service.GetRoleScopedDashboardAsync(ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/reports/exports")]

    public async Task<IResult> ListExportsAsync(CancellationToken ct)

        => (await service.ListExportsAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/reports/exports")]

    public async Task<IResult> RequestExportAsync([FromBody] RequestExportRequest req, CancellationToken ct)

        => (await service.RequestExportAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/reports/exports/{jobId:guid}/decision")]

    public async Task<IResult> DecideExportAsync([FromRoute] Guid jobId, [FromBody] DecideExportRequest req, CancellationToken ct)

        => (await service.DecideExportAsync(jobId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/reports/exports/{jobId:guid}/download-preview")]

    public async Task<IResult> DownloadWatermarkedExportPreviewAsync([FromRoute] Guid jobId, CancellationToken ct)

        => (await service.DownloadWatermarkedExportPreviewAsync(jobId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);




    [HttpPost("/api/v1/ai/tools/invoke")]
    public async Task<IResult> InvokeAiToolAsync([FromBody] InvokeAiToolRequest req, CancellationToken ct)
        => (await service.InvokeAiToolAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/ai/drafts")]
    public async Task<IResult> ListAiDraftsAsync(CancellationToken ct)
        => (await service.ListAiDraftsAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/ai/drafts")]
    public async Task<IResult> GenerateAiDraftAsync([FromBody] GenerateAiDraftRequest req, CancellationToken ct)
        => (await service.GenerateAiDraftAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/ai/drafts/{draftId:guid}/decision")]
    public async Task<IResult> DecideAiDraftAsync([FromRoute] Guid draftId, [FromBody] DecideAiDraftRequest req, CancellationToken ct)
        => (await service.DecideAiDraftAsync(draftId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);
}
