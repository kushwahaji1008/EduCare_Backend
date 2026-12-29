using EduCore.BuildingBlocks.Security;
using EduCore.Modules.Platform.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EduCore.Modules.Platform.Controllers.V1;

[ApiController]
[Route("/api/v1/platform/compliance")]
public sealed class PlatformComplianceController([FromServices] PlatformComplianceAppService service) : ControllerBase
{
    [HttpGet("readiness")]
    public async Task<IResult> GetReadinessAsync(CancellationToken cancellationToken)
        => (await service.GetReadinessAsync(cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("evidence-export")]
    public async Task<IResult> ExportEvidenceAsync(CancellationToken cancellationToken)
        => (await service.ExportEvidenceAsync(HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);
}
