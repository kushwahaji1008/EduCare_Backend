using EduCore.BuildingBlocks.Abstractions.Entitlements;
using EduCore.BuildingBlocks.Abstractions.Security;
using EduCore.BuildingBlocks.Security;
using EduCore.Modules.Storage.Models;
using EduCore.Modules.Storage.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EduCore.Modules.Storage.Controllers.V1;

[ApiController]
[Route("api/v1/storage")]
[RequireEntitlement(EntitlementKeys.Core)]
public sealed class FilesController : ControllerBase
{
    [HttpPost("download-tickets")]
    public IResult IssueTicket(
        [FromBody] IssueDownloadTicketRequest req,
        [FromServices] IAuthorizationPolicyContext authz,
        [FromServices] FileDownloadService service)
    {
        var (session, err) = EndpointAuthzHelper.RequireAuthenticated(HttpContext, authz);
        if (err is not null || session is null) { return err!; }
        if (!session.ActiveTenantId.HasValue)
        {
            return EndpointAuthzHelper.Problem(HttpContext, 403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant.");
        }
        if (!authz.HasPermission(PermissionCodes.StorageRead))
        {
            return EndpointAuthzHelper.Problem(HttpContext, 403, "FORBIDDEN", "Access denied", "Missing required permission 'storage.read'.");
        }

        return service.IssueTicket(session.ActiveTenantId.Value, session.UserId, req.ObjectKey, req.FileName).ToHttpResult(HttpContext);
    }

    [HttpGet("download-tickets/redeem")]
    public async Task<IResult> RedeemTicketAsync(
        [FromQuery] string ticket,
        [FromServices] IAuthorizationPolicyContext authz,
        [FromServices] FileDownloadService service,
        CancellationToken ct)
    {
        var (session, err) = EndpointAuthzHelper.RequireAuthenticated(HttpContext, authz);
        if (err is not null || session is null) { return err!; }
        if (!session.ActiveTenantId.HasValue)
        {
            return EndpointAuthzHelper.Problem(HttpContext, 403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant.");
        }
        if (!authz.HasPermission(PermissionCodes.StorageRead))
        {
            return EndpointAuthzHelper.Problem(HttpContext, 403, "FORBIDDEN", "Access denied", "Missing required permission 'storage.read'.");
        }

        return (await service.RedeemTicketAsync(session.ActiveTenantId.Value, ticket, ct)).ToHttpResult(HttpContext);
    }
}
