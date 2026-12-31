using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Identity.Models;
using EduCare.Modules.Identity.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EduCare.Modules.Identity.Controllers.V1;

[ApiController]
[Route("")]
public sealed class IamController([FromServices] IamAppService service) : ControllerBase
{
    [HttpGet("/api/v1/iam/members")]
    [HttpGet("/api/v1/users")]
    public async Task<IResult> ListMembersAsync(CancellationToken cancellationToken)
        => (await service.ListMembersAsync(cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/users/{userId:guid}")]
    public async Task<IResult> GetMemberAsync([FromRoute] Guid userId, CancellationToken cancellationToken)
        => (await service.GetMemberAsync(userId, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/iam/members")]
    [HttpPost("/api/v1/users")]
    public async Task<IResult> CreateMemberAccountAsync([FromBody] CreateMemberAccountRequest request, CancellationToken cancellationToken)
        => (await service.CreateMemberAccountAsync(request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/iam/members/{membershipId:guid}/roles")]
    [HttpPost("/api/v1/users/{membershipId:guid}/roles")]
    public async Task<IResult> AssignMemberRolesAsync([FromRoute] Guid membershipId, [FromBody] AssignMemberRolesRequest request, CancellationToken cancellationToken)
        => (await service.AssignMemberRolesAsync(membershipId, request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/iam/members/{membershipId:guid}/branches")]
    [HttpPut("/api/v1/users/{membershipId:guid}")]
    public async Task<IResult> AssignMemberBranchesAsync([FromRoute] Guid membershipId, [FromBody] AssignMemberBranchesRequest request, CancellationToken cancellationToken)
        => (await service.AssignMemberBranchesAsync(membershipId, request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/iam/members/{membershipId:guid}/deactivate")]
    public async Task<IResult> DeactivateMemberAsync([FromRoute] Guid membershipId, CancellationToken cancellationToken)
        => (await service.DeactivateMemberAsync(membershipId, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPatch("/api/v1/users/{userId:guid}/status")]
    public async Task<IResult> SetMemberStatusAsync([FromRoute] Guid userId, [FromBody] SetMemberStatusRequest request, CancellationToken cancellationToken)
        => (await service.SetMemberStatusAsync(userId, request.IsActive, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/iam/members/{membershipId:guid}/permissions")]
    public async Task<IResult> GetMemberPermissionsAsync([FromRoute] Guid membershipId, CancellationToken cancellationToken)
        => (await service.GetMemberPermissionsAsync(membershipId, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/iam/members/{membershipId:guid}/permissions")]
    public async Task<IResult> UpdateMemberPermissionsAsync([FromRoute] Guid membershipId, [FromBody] UpdateMemberPermissionsRequest request, CancellationToken cancellationToken)
        => (await service.UpdateMemberPermissionsAsync(membershipId, request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/iam/roles")]
    [HttpGet("/api/v1/roles")]
    public async Task<IResult> ListRolesAsync(CancellationToken cancellationToken)
        => (await service.ListRolesAsync(cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/iam/permissions")]
    [HttpGet("/api/v1/permissions")]
    public async Task<IResult> ListPermissionsAsync(CancellationToken cancellationToken)
        => (await service.ListPermissionsAsync(cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/iam/permissions/grouped")]
    [HttpGet("/api/v1/permissions/grouped")]
    public async Task<IResult> ListPermissionsGroupedAsync(CancellationToken cancellationToken)
        => (await service.ListPermissionsGroupedAsync(cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/iam/roles")]
    [HttpPost("/api/v1/roles")]
    public async Task<IResult> CreateRoleAsync([FromBody] CreateRoleRequest request, CancellationToken cancellationToken)
        => (await service.CreateRoleAsync(request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/roles/{roleId:guid}")]
    public async Task<IResult> UpdateRoleAsync([FromRoute] Guid roleId, [FromBody] UpdateRoleRequest request, CancellationToken cancellationToken)
        => (await service.UpdateRoleAsync(roleId, request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpDelete("/api/v1/roles/{roleId:guid}")]
    public async Task<IResult> DeleteRoleAsync([FromRoute] Guid roleId, CancellationToken cancellationToken)
        => (await service.DeleteRoleAsync(roleId, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/iam/roles/{roleId:guid}/permissions")]
    [HttpPut("/api/v1/roles/{roleId:guid}/permissions")]
    public async Task<IResult> UpdateRolePermissionsAsync([FromRoute] Guid roleId, [FromBody] UpdateRolePermissionsRequest request, CancellationToken cancellationToken)
        => (await service.UpdateRolePermissionsAsync(roleId, request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpDelete("/api/v1/iam/roles/{roleId:guid}/overrides")]
    [HttpDelete("/api/v1/roles/{roleId:guid}/overrides")]
    public async Task<IResult> ResetRoleOverridesAsync([FromRoute] Guid roleId, CancellationToken cancellationToken)
        => (await service.ResetRoleOverridesAsync(roleId, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/iam/security-policy")]
    [HttpGet("/api/v1/security/policies")]
    public async Task<IResult> GetSecurityPolicyAsync(CancellationToken cancellationToken)
        => (await service.GetSecurityPolicyAsync(cancellationToken)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/iam/security-policy")]
    [HttpPut("/api/v1/security/policies")]
    public async Task<IResult> UpdateSecurityPolicyAsync([FromBody] UpdateSecurityPolicyRequest request, CancellationToken cancellationToken)
        => (await service.UpdateSecurityPolicyAsync(request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/security/api-keys")]
    public async Task<IResult> ListApiKeysAsync(CancellationToken cancellationToken)
        => (await service.ListApiKeysAsync(cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/security/api-keys")]
    public async Task<IResult> CreateApiKeyAsync([FromBody] CreateApiKeyRequest request, CancellationToken cancellationToken)
        => (await service.CreateApiKeyAsync(request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpDelete("/api/v1/security/api-keys/{keyId:guid}")]
    public async Task<IResult> RevokeApiKeyAsync([FromRoute] Guid keyId, CancellationToken cancellationToken)
        => (await service.RevokeApiKeyAsync(keyId, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/audit/data-access")]
    public async Task<IResult> ListDataAccessAuditLogsAsync([FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken cancellationToken)
        => (await service.ListDataAccessAuditLogsAsync(page, pageSize, cancellationToken)).ToHttpResult(HttpContext);
}
