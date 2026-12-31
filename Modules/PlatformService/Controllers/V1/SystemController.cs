using EduCare.BuildingBlocks.Security;

using EduCare.Modules.Platform.Models;

using EduCare.Modules.Platform.Services;

using Microsoft.AspNetCore.Http;

using Microsoft.AspNetCore.Mvc;

using Microsoft.AspNetCore.RateLimiting;



namespace EduCare.Modules.Platform.Controllers.V1;



[ApiController]

[Route("api/v1/system")]

public sealed class SystemController([FromServices] SystemInfoAppService service) : ControllerBase

{

    [HttpGet("info")]

    public async Task<IResult> GetSystemInfoAsync(CancellationToken cancellationToken)

        => (await service.GetSystemInfoAsync(HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("versions")]

    public IResult GetVersions()

        => SystemInfoAppService.GetVersions().ToHttpResult(HttpContext);



}

