using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Storage.Models;
using EduCare.Modules.Storage.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EduCare.Modules.Storage.Controllers.V1;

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

    // ---- Centralized Private Vault (/api/v1/files/*) ----

    [HttpPost("/api/v1/files/upload")]
    [RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<IResult> UploadAsync(
        IFormFile? file,
        [FromForm] string? ownerModule,
        [FromForm] string? ownerEntityType,
        [FromForm] Guid? ownerEntityId,
        [FromForm] DateTimeOffset? retentionUntilUtc,
        [FromServices] FileVaultAppService vault,
        CancellationToken ct)
        => (await vault.UploadAsync(file, ownerModule, ownerEntityType, ownerEntityId, retentionUntilUtc, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/files")]
    public async Task<IResult> ListFilesAsync(
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        [FromQuery] string? ownerModule,
        [FromQuery] string? ownerEntityType,
        [FromQuery] Guid? ownerEntityId,
        [FromQuery] string? scanStatus,
        [FromServices] FileVaultAppService vault,
        CancellationToken ct)
        => (await vault.ListFilesAsync(page, pageSize, ownerModule, ownerEntityType, ownerEntityId, scanStatus, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/files/usage")]
    public async Task<IResult> GetUsageAsync([FromServices] FileVaultAppService vault, CancellationToken ct)
        => (await vault.GetUsageAsync(ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/files/{fileId:guid}")]
    public async Task<IResult> GetFileMetadataAsync([FromRoute] Guid fileId, [FromServices] FileVaultAppService vault, CancellationToken ct)
        => (await vault.GetFileMetadataAsync(fileId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/files/{fileId:guid}/download-ticket")]
    public async Task<IResult> IssueVaultDownloadTicketAsync(
        [FromRoute] Guid fileId,
        [FromBody] CreateFileDownloadTicketRequest? request,
        [FromServices] FileVaultAppService vault,
        CancellationToken ct)
        => (await vault.IssueDownloadTicketAsync(fileId, request?.Inline ?? false, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/files/download/{ticket}")]
    public async Task<IResult> DownloadByTicketAsync(
        [FromRoute] string ticket,
        [FromServices] FileVaultAppService vault,
        CancellationToken ct)
    {
        var (stream, contentType, contentDisposition, error) = await vault.ConsumeAndOpenDownloadAsync(ticket, ct);
        if (error is not null || stream is null)
        {
            return (error ?? EduCare.BuildingBlocks.Application.Results.ServiceOutcome.Fail(404, "TICKET_EXPIRED", "Expired", "Ticket expired.")).ToHttpResult(HttpContext);
        }

        HttpContext.Response.Headers.XContentTypeOptions = "nosniff";
        HttpContext.Response.Headers.CacheControl = "private, no-store, max-age=0";
        if (!string.IsNullOrWhiteSpace(contentDisposition))
        {
            HttpContext.Response.Headers.ContentDisposition = contentDisposition;
        }

        return Results.Stream(stream, contentType ?? "application/octet-stream");
    }

    [HttpPost("/api/v1/files/{fileId:guid}/retry-scan")]
    public async Task<IResult> RetryScanAsync([FromRoute] Guid fileId, [FromServices] FileVaultAppService vault, CancellationToken ct)
        => (await vault.RetryScanAsync(fileId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpDelete("/api/v1/files/{fileId:guid}")]
    public async Task<IResult> DeleteFileAsync([FromRoute] Guid fileId, [FromServices] FileVaultAppService vault, CancellationToken ct)
        => (await vault.DeleteAsync(fileId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);
}
