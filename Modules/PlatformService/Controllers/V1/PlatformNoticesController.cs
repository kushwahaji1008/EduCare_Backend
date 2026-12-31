using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Platform.Models;
using EduCare.Modules.Platform.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EduCare.Modules.Platform.Controllers.V1;

[ApiController]
[Route("")]
public sealed class PlatformNoticesController([FromServices] PlatformNoticesAppService service) : ControllerBase
{
    [HttpGet("/api/v1/platform/notices")]
    public async Task<IResult> ListAllAsync(CancellationToken cancellationToken)
        => (await service.ListAllAsync(cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/platform/notices")]
    public async Task<IResult> CreateAsync([FromBody] CreatePlatformNoticeRequest request, CancellationToken cancellationToken)
        => (await service.CreateAsync(request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPatch("/api/v1/platform/notices/{noticeId:guid}")]
    public async Task<IResult> UpdateAsync([FromRoute] Guid noticeId, [FromBody] UpdatePlatformNoticeRequest request, CancellationToken cancellationToken)
        => (await service.UpdateAsync(noticeId, request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/notices/active")]
    public async Task<IResult> ListActiveAsync(CancellationToken cancellationToken)
        => (await service.ListActiveAsync(cancellationToken)).ToHttpResult(HttpContext);
}
