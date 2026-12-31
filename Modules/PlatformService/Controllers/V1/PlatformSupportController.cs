using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Platform.Models;
using EduCare.Modules.Platform.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EduCare.Modules.Platform.Controllers.V1;

[ApiController]
[Route("")]
public sealed class PlatformSupportController([FromServices] PlatformSupportAppService service) : ControllerBase
{
    [HttpGet("/api/v1/platform/tickets")]
    public async Task<IResult> ListPlatformTicketsAsync(
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        [FromQuery] string? status,
        [FromQuery] string? priority,
        [FromQuery] Guid? tenantId,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
        => (await service.ListPlatformTicketsAsync(page, pageSize, status, priority, tenantId, search, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/platform/tickets")]
    public async Task<IResult> CreatePlatformTicketAsync([FromBody] CreateSupportTicketRequest request, CancellationToken cancellationToken)
        => (await service.CreatePlatformTicketAsync(request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/platform/tickets/{ticketId:guid}")]
    public async Task<IResult> GetPlatformTicketAsync([FromRoute] Guid ticketId, CancellationToken cancellationToken)
        => (await service.GetPlatformTicketAsync(ticketId, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/platform/tickets/{ticketId:guid}/messages")]
    public async Task<IResult> ReplyPlatformTicketAsync([FromRoute] Guid ticketId, [FromBody] ReplySupportTicketRequest request, CancellationToken cancellationToken)
        => (await service.ReplyPlatformTicketAsync(ticketId, request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPatch("/api/v1/platform/tickets/{ticketId:guid}")]
    public async Task<IResult> UpdatePlatformTicketAsync([FromRoute] Guid ticketId, [FromBody] UpdateSupportTicketRequest request, CancellationToken cancellationToken)
        => (await service.UpdatePlatformTicketAsync(ticketId, request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/platform/support-access")]
    public async Task<IResult> ListPlatformGrantsAsync([FromQuery] string? status, [FromQuery] Guid? tenantId, CancellationToken cancellationToken)
        => (await service.ListPlatformGrantsAsync(status, cancellationToken, tenantId)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/platform/tenants/{tenantId:guid}/support-access")]
    public async Task<IResult> ListTenantSupportGrantsAsync([FromRoute] Guid tenantId, [FromQuery] string? status, CancellationToken cancellationToken)
        => (await service.ListPlatformGrantsAsync(status, cancellationToken, tenantId)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/platform/support-access")]
    public async Task<IResult> RequestSupportAccessGrantAsync([FromBody] RequestSupportAccessGrantRequest request, CancellationToken cancellationToken)
        => (await service.RequestSupportAccessGrantAsync(request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/platform/support-access/{grantId:guid}/decision")]
    public async Task<IResult> DecideSupportAccessGrantAsync([FromRoute] Guid grantId, [FromBody] DecideSupportAccessGrantRequest request, CancellationToken cancellationToken)
        => (await service.DecideSupportAccessGrantAsync(grantId, request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/platform/support-access/{grantId:guid}/revoke")]
    [HttpDelete("/api/v1/platform/support-access/{grantId:guid}")]
    public async Task<IResult> RevokePlatformGrantAsync([FromRoute] Guid grantId, CancellationToken cancellationToken)
        => (await service.RevokePlatformGrantAsync(grantId, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    // Tenant-side endpoints
    [HttpGet("/api/v1/support/tickets")]
    public async Task<IResult> ListTenantTicketsAsync([FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken cancellationToken)
        => (await service.ListTenantTicketsAsync(page, pageSize, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/support/tickets")]
    public async Task<IResult> CreateTenantTicketAsync([FromBody] CreateSupportTicketRequest request, CancellationToken cancellationToken)
        => (await service.CreateTenantTicketAsync(request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/support/tickets/{ticketId:guid}")]
    public async Task<IResult> GetTenantTicketAsync([FromRoute] Guid ticketId, CancellationToken cancellationToken)
        => (await service.GetTenantTicketAsync(ticketId, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/support/tickets/{ticketId:guid}/messages")]
    public async Task<IResult> ReplyTenantTicketAsync([FromRoute] Guid ticketId, [FromBody] ReplySupportTicketRequest request, CancellationToken cancellationToken)
        => (await service.ReplyTenantTicketAsync(ticketId, request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/support/access-grants")]
    public async Task<IResult> ListTenantGrantsAsync(CancellationToken cancellationToken)
        => (await service.ListTenantGrantsAsync(cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/support/access-grants/{grantId:guid}/revoke")]
    public async Task<IResult> RevokeTenantGrantAsync([FromRoute] Guid grantId, CancellationToken cancellationToken)
        => (await service.RevokeTenantGrantAsync(grantId, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);
}
