using EduCore.BuildingBlocks.Security;

using EduCore.Modules.Platform.Models;

using EduCore.Modules.Platform.Services;

using Microsoft.AspNetCore.Http;

using Microsoft.AspNetCore.Mvc;

using Microsoft.AspNetCore.RateLimiting;



namespace EduCore.Modules.Platform.Controllers.V1;



[ApiController]

[Route("")]

public sealed class PlatformAdminController([FromServices] PlatformAdminAppService service) : ControllerBase

{

    [HttpGet("/api/v1/plans")]
    [HttpGet("/api/v1/subscriptions/plans")]
    public async Task<IResult> ListPublicPlansAsync(CancellationToken cancellationToken)

        => (await service.ListPublicPlansAsync(cancellationToken)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/audit/logs")]

    public async Task<IResult> ListAuditLogsAsync([FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] string? action, CancellationToken cancellationToken)

        => (await service.ListAuditLogsAsync(page, pageSize, action, cancellationToken)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/platform/analytics/overview")]

    public async Task<IResult> GetPlatformOverviewAsync(CancellationToken cancellationToken)

        => (await service.GetPlatformOverviewAsync(cancellationToken)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/platform/tenants")]

    public async Task<IResult> ListPlatformTenantsAsync([FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] string? search, CancellationToken cancellationToken)

        => (await service.ListPlatformTenantsAsync(page, pageSize, search, cancellationToken)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/platform/tenants/{tenantId:guid}")]

    public async Task<IResult> GetPlatformTenantDetailAsync([FromRoute] Guid tenantId, CancellationToken cancellationToken)

        => (await service.GetPlatformTenantDetailAsync(tenantId, cancellationToken)).ToHttpResult(HttpContext);



    [HttpPatch("/api/v1/platform/tenants/{tenantId:guid}/status")]
    public async Task<IResult> UpdateTenantStatusAsync([FromRoute] Guid tenantId, [FromBody] UpdateTenantStatusRequest request, CancellationToken cancellationToken)
        => (await service.UpdateTenantStatusAsync(tenantId, request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/platform/features")]
    public async Task<IResult> ListFeatureCatalogAsync(CancellationToken cancellationToken)
        => (await service.ListFeatureCatalogAsync(cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/platform/plans")]
    public async Task<IResult> ListAllPlatformPlansAsync(CancellationToken cancellationToken)
        => (await service.ListAllPlatformPlansAsync(cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/platform/plans")]
    public async Task<IResult> UpsertPlatformPlanAsync([FromBody] UpsertSubscriptionPlanRequest request, CancellationToken cancellationToken)
        => (await service.UpsertPlatformPlanAsync(request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/platform/plans/{planId:guid}")]
    public async Task<IResult> UpdatePlatformPlanAsync([FromRoute] Guid planId, [FromBody] UpdateSubscriptionPlanRequest request, CancellationToken cancellationToken)
        => (await service.UpdatePlatformPlanAsync(planId, request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/platform/tenants/{tenantId:guid}/entitlements")]
    public async Task<IResult> GetPlatformTenantEntitlementsAsync([FromRoute] Guid tenantId, CancellationToken cancellationToken)
        => (await service.GetPlatformTenantEntitlementsAsync(tenantId, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/platform/tenants/{tenantId:guid}/feature-overrides")]
    public async Task<IResult> SetTenantFeatureOverrideAsync([FromRoute] Guid tenantId, [FromBody] SetTenantFeatureOverrideRequest request, CancellationToken cancellationToken)
        => (await service.SetTenantFeatureOverrideAsync(tenantId, request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);



}

