using EduCore.BuildingBlocks.Abstractions.MultiTenancy;
using EduCore.BuildingBlocks.Security;
using EduCore.Modules.Platform.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EduCore.Modules.Platform.Controllers.V1;

/// <summary>
/// Thin SaaS control-plane controller for managing a tenant's single dedicated PostgreSQL database
/// (available in Docker mode only; non-Docker deployments share one PostgreSQL URI with FORCE RLS).
/// </summary>
[ApiController]
[Route("/api/v1/platform/tenants/{tenantId:guid}/database")]
public sealed class PlatformTenantDatabasesController([FromServices] PlatformTenantDatabasesAppService service) : ControllerBase
{
    [HttpGet]
    public async Task<IResult> GetAsync([FromRoute] Guid tenantId, CancellationToken cancellationToken)
        => (await service.GetAsync(tenantId, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("provision")]
    public async Task<IResult> AutoProvisionAsync([FromRoute] Guid tenantId, CancellationToken cancellationToken)
        => (await service.AutoProvisionAsync(tenantId, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPut]
    public async Task<IResult> RegisterManualAsync(
        [FromRoute] Guid tenantId,
        [FromBody] ManualTenantDatabaseRequest request,
        CancellationToken cancellationToken)
        => (await service.RegisterManualAsync(tenantId, request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("migrate")]
    public async Task<IResult> MigrateAsync([FromRoute] Guid tenantId, CancellationToken cancellationToken)
        => (await service.MigrateAsync(tenantId, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("verify")]
    public async Task<IResult> VerifyAsync([FromRoute] Guid tenantId, CancellationToken cancellationToken)
        => (await service.VerifyAsync(tenantId, cancellationToken)).ToHttpResult(HttpContext);
}
