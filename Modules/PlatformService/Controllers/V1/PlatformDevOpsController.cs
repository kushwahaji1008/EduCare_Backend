using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Platform.Models;
using EduCare.Modules.Platform.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EduCare.Modules.Platform.Controllers.V1;

[ApiController]
[Route("/api/v1/platform/devops")]
public sealed class PlatformDevOpsController([FromServices] PlatformDevOpsAppService service) : ControllerBase
{
    [HttpGet("feature-flags")]
    public async Task<IResult> ListFeatureFlagsAsync(CancellationToken cancellationToken)
        => (await service.ListFeatureFlagsAsync(cancellationToken)).ToHttpResult(HttpContext);

    [HttpPut("feature-flags/{key}")]
    public async Task<IResult> UpsertFeatureFlagAsync([FromRoute] string key, [FromBody] UpsertFeatureFlagRequest request, CancellationToken cancellationToken)
        => (await service.UpsertFeatureFlagAsync(key, request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("jobs/summary")]
    public async Task<IResult> GetJobQueueSummaryAsync(CancellationToken cancellationToken)
        => (await service.GetJobQueueSummaryAsync(cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("jobs/dead-letters")]
    public async Task<IResult> ListDeadLettersAsync(CancellationToken cancellationToken)
        => (await service.ListDeadLettersAsync(cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("jobs/dead-letters/{deadLetterId:guid}/retry")]
    public async Task<IResult> RetryDeadLetterAsync([FromRoute] Guid deadLetterId, CancellationToken cancellationToken)
        => (await service.RetryDeadLetterAsync(deadLetterId, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("integrations/logs")]
    public async Task<IResult> ListSanitizedIntegrationLogsAsync(CancellationToken cancellationToken)
        => (await service.ListSanitizedIntegrationLogsAsync(cancellationToken)).ToHttpResult(HttpContext);
}
