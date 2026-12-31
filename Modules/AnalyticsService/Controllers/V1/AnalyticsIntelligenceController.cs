using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Analytics.Models;
using EduCare.Modules.Analytics.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EduCare.Modules.Analytics.Controllers.V1;

[ApiController]
[Route("")]
[RequireEntitlement(EntitlementKeys.AnalyticsIntelligence)]
public sealed class AnalyticsIntelligenceController([FromServices] AnalyticsIntelligenceService service) : ControllerBase
{
    [HttpGet("/api/v1/analytics/dashboard")]
    public async Task<IResult> GetExecutiveDashboardAsync(
        [FromQuery] Guid? branchId,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        CancellationToken ct)
        => (await service.GetExecutiveDashboardAsync(branchId, fromDate, toDate, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/analytics/reports/catalog")]
    public IResult GetReportCatalog()
        => service.GetReportCatalog().ToHttpResult(HttpContext);

    [HttpPost("/api/v1/analytics/reports/run")]
    public async Task<IResult> RunReportAsync([FromBody] RunReportRequest req, CancellationToken ct)
        => (await service.RunReportAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/analytics/reports/saved")]
    public async Task<IResult> ListSavedReportsAsync(CancellationToken ct)
        => (await service.ListSavedReportsAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/analytics/reports/saved")]
    public async Task<IResult> CreateSavedReportAsync([FromBody] SaveReportRequest req, CancellationToken ct)
        => (await service.CreateSavedReportAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/analytics/reports/saved/{id:guid}")]
    public async Task<IResult> UpdateSavedReportAsync([FromRoute] Guid id, [FromBody] SaveReportRequest req, CancellationToken ct)
        => (await service.UpdateSavedReportAsync(id, req, ct)).ToHttpResult(HttpContext);

    [HttpDelete("/api/v1/analytics/reports/saved/{id:guid}")]
    public async Task<IResult> DeleteSavedReportAsync([FromRoute] Guid id, CancellationToken ct)
        => (await service.DeleteSavedReportAsync(id, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/analytics/exports")]
    public async Task<IResult> CreateExportAsync([FromBody] CreateAnalyticsExportRequest req, CancellationToken ct)
        => (await service.CreateExportAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/analytics/exports/{jobId:guid}")]
    public async Task<IResult> GetExportJobAsync([FromRoute] Guid jobId, CancellationToken ct)
        => (await service.GetExportJobAsync(jobId, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/automations/rules")]
    public async Task<IResult> ListAutomationRulesAsync(CancellationToken ct)
        => (await service.ListAutomationRulesAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/automations/rules")]
    public async Task<IResult> CreateAutomationRuleAsync([FromBody] UpsertAutomationRuleRequest req, CancellationToken ct)
        => (await service.CreateAutomationRuleAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/automations/rules/{id:guid}")]
    public async Task<IResult> UpdateAutomationRuleAsync([FromRoute] Guid id, [FromBody] UpsertAutomationRuleRequest req, CancellationToken ct)
        => (await service.UpdateAutomationRuleAsync(id, req, ct)).ToHttpResult(HttpContext);

    [HttpPatch("/api/v1/automations/rules/{id:guid}")]
    public async Task<IResult> PatchAutomationRuleAsync([FromRoute] Guid id, [FromBody] PatchAutomationRuleRequest req, CancellationToken ct)
        => (await service.PatchAutomationRuleAsync(id, req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/automations/rules/{ruleId:guid}/logs")]
    public async Task<IResult> ListAutomationRuleLogsAsync([FromRoute] Guid ruleId, CancellationToken ct)
        => (await service.ListAutomationRuleLogsAsync(ruleId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/automations/rules/{ruleId:guid}/retry")]
    public async Task<IResult> RetryAutomationRuleAsync([FromRoute] Guid ruleId, CancellationToken ct)
        => (await service.RetryAutomationRuleAsync(ruleId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/analytics/ai/query")]
    public async Task<IResult> QueryAiAssistantAsync([FromBody] AiAnalyticsQueryRequest req, CancellationToken ct)
        => (await service.QueryAiAssistantAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/analytics/ai/draft")]
    public async Task<IResult> GenerateAiDraftAsync([FromBody] AiDraftContentRequest req, CancellationToken ct)
        => (await service.GenerateAiDraftAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/analytics/ai/usage")]
    public async Task<IResult> GetAiUsageAsync(CancellationToken ct)
        => (await service.GetAiUsageAsync(ct)).ToHttpResult(HttpContext);
}
