using EduCore.BuildingBlocks.Abstractions.Entitlements;
using EduCore.BuildingBlocks.Security;

using EduCore.Modules.Platform.Models;

using EduCore.Modules.Platform.Services;

using Microsoft.AspNetCore.Http;

using Microsoft.AspNetCore.Mvc;

using Microsoft.AspNetCore.RateLimiting;



namespace EduCore.Modules.Platform.Controllers.V1;



[ApiController]

[Route("")]

[RequireEntitlement(EntitlementKeys.Core)]
public sealed class TenantsController([FromServices] TenantsAppService service) : ControllerBase

{

    [HttpGet("/api/v1/tenant/settings")]
    [HttpGet("/api/v1/tenants/current")]
    public async Task<IResult> GetSettingsAsync(CancellationToken cancellationToken)

        => (await service.GetSettingsAsync(cancellationToken)).ToHttpResult(HttpContext);



    [HttpPut("/api/v1/tenant/settings")]
    [HttpPut("/api/v1/tenants/current")]
    public async Task<IResult> UpdateSettingsAsync([FromBody] UpdateTenantSettingsRequest request, CancellationToken cancellationToken)

        => (await service.UpdateSettingsAsync(request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/tenant/onboarding")]

    public async Task<IResult> GetOnboardingAsync(CancellationToken cancellationToken)

        => (await service.GetOnboardingAsync(cancellationToken)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/tenant/onboarding/{stepKey}/complete")]

    public async Task<IResult> CompleteOnboardingStepAsync([FromRoute] string stepKey, CancellationToken cancellationToken)

        => (await service.CompleteOnboardingStepAsync(stepKey, cancellationToken)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/tenant/branches")]
    [HttpGet("/api/v1/branches")]
    public async Task<IResult> ListBranchesAsync(CancellationToken cancellationToken)

        => (await service.ListBranchesAsync(cancellationToken)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/tenant/branches/{branchId:guid}")]
    [HttpGet("/api/v1/branches/{branchId:guid}")]
    public async Task<IResult> GetBranchAsync([FromRoute] Guid branchId, CancellationToken cancellationToken)
        => (await service.GetBranchAsync(branchId, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPatch("/api/v1/branches/{branchId:guid}/status")]
    public async Task<IResult> SetBranchStatusAsync([FromRoute] Guid branchId, [FromBody] SetBranchStatusRequest request, CancellationToken cancellationToken)
        => (await service.SetBranchStatusAsync(branchId, request.IsActive, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/tenant/branches")]
    [HttpPost("/api/v1/branches")]
    public async Task<IResult> CreateBranchAsync([FromBody] CreateBranchRequest request, CancellationToken cancellationToken)

        => (await service.CreateBranchAsync(request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);



    [HttpPut("/api/v1/tenant/branches/{branchId:guid}")]
    [HttpPut("/api/v1/branches/{branchId:guid}")]
    public async Task<IResult> UpdateBranchAsync([FromRoute] Guid branchId, [FromBody] UpdateBranchRequest request, CancellationToken cancellationToken)

        => (await service.UpdateBranchAsync(branchId, request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/tenant/invitations")]

    public async Task<IResult> ListInvitationsAsync(CancellationToken cancellationToken)

        => (await service.ListInvitationsAsync(cancellationToken)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/tenant/invitations")]

    public async Task<IResult> CreateInvitationAsync([FromBody] CreateInvitationRequest request, CancellationToken cancellationToken)

        => (await service.CreateInvitationAsync(request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);



    [HttpDelete("/api/v1/tenant/invitations/{invitationId:guid}")]

    public async Task<IResult> RevokeInvitationAsync([FromRoute] Guid invitationId, CancellationToken cancellationToken)

        => (await service.RevokeInvitationAsync(invitationId, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/tenant/subscription")]

    public async Task<IResult> GetSubscriptionAsync(CancellationToken cancellationToken)

        => (await service.GetSubscriptionAsync(cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/tenants/current/entitlements")]
    [HttpGet("/api/v1/tenant/entitlements")]
    public async Task<IResult> GetEntitlementsAsync(CancellationToken cancellationToken)
        => (await service.GetEntitlementsAsync(cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/tenants/current/subscription/change")]
    [HttpPost("/api/v1/tenant/subscription/change")]
    public async Task<IResult> ChangeSubscriptionAsync([FromBody] ChangeSubscriptionPlanRequest request, CancellationToken cancellationToken)
        => (await service.ChangeSubscriptionAsync(request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/tenant/exports")]

    public async Task<IResult> RequestExportAsync(CancellationToken cancellationToken)

        => (await service.RequestExportAsync(HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/tenant/offboarding")]

    public async Task<IResult> RequestOffboardingAsync([FromBody] RequestOffboardingRequest request, CancellationToken cancellationToken)

        => (await service.RequestOffboardingAsync(request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);



}

