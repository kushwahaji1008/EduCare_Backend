using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Identity.Models;
using EduCare.Modules.Identity.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EduCare.Modules.Identity.Controllers.V1;

[ApiController]
[Route("/api/v1/platform")]
public sealed class PlatformStaffController([FromServices] PlatformStaffAppService service) : ControllerBase
{
    [HttpGet("roles")]
    public async Task<IResult> ListPlatformRolesAsync(CancellationToken cancellationToken)
        => (await service.ListPlatformRolesAsync(cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("staff")]
    public async Task<IResult> ListStaffAsync(CancellationToken cancellationToken)
        => (await service.ListStaffAsync(cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("staff")]
    public async Task<IResult> CreateStaffAsync([FromBody] CreatePlatformStaffRequest request, CancellationToken cancellationToken)
        => (await service.CreateStaffAsync(request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPut("staff/{userId:guid}/role")]
    public async Task<IResult> UpdateStaffRoleAsync([FromRoute] Guid userId, [FromBody] UpdatePlatformStaffRoleRequest request, CancellationToken cancellationToken)
        => (await service.UpdateStaffRoleAsync(userId, request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPatch("staff/{userId:guid}/status")]
    public async Task<IResult> UpdateStaffStatusAsync([FromRoute] Guid userId, [FromBody] UpdatePlatformStaffStatusRequest request, CancellationToken cancellationToken)
        => (await service.UpdateStaffStatusAsync(userId, request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);
}
