using EduCore.BuildingBlocks.Security;
using EduCore.Modules.Platform.Models;
using EduCore.Modules.Platform.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EduCore.Modules.Platform.Controllers.V1;

[ApiController]
[Route("/api/v1/platform/sales")]
public sealed class PlatformSalesController([FromServices] PlatformSalesAppService service) : ControllerBase
{
    [HttpGet("trials")]
    public async Task<IResult> ListTrialsAsync(CancellationToken cancellationToken)
        => (await service.ListTrialsAsync(cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("trials")]
    public async Task<IResult> CreateTrialAsync([FromBody] CreateTrialLeadRequest request, CancellationToken cancellationToken)
        => (await service.CreateTrialAsync(request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPatch("trials/{leadId:guid}")]
    public async Task<IResult> UpdateTrialAsync([FromRoute] Guid leadId, [FromBody] UpdateTrialLeadRequest request, CancellationToken cancellationToken)
        => (await service.UpdateTrialAsync(leadId, request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("partners")]
    public async Task<IResult> ListPartnersAsync(CancellationToken cancellationToken)
        => (await service.ListPartnersAsync(cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("partners")]
    public async Task<IResult> CreatePartnerAsync([FromBody] CreatePartnerRequest request, CancellationToken cancellationToken)
        => (await service.CreatePartnerAsync(request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("partners/{partnerId:guid}/decision")]
    public async Task<IResult> DecidePartnerStatusAsync([FromRoute] Guid partnerId, [FromBody] DecidePartnerStatusRequest request, CancellationToken cancellationToken)
        => (await service.DecidePartnerStatusAsync(partnerId, request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("commissions")]
    public async Task<IResult> ListCommissionsAsync([FromQuery] Guid? partnerId, CancellationToken cancellationToken)
        => (await service.ListCommissionsAsync(partnerId, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("commissions")]
    public async Task<IResult> RecordCommissionAsync([FromBody] RecordPartnerCommissionRequest request, CancellationToken cancellationToken)
        => (await service.RecordCommissionAsync(request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);
}
