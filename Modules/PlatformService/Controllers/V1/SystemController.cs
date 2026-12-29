using EduCore.BuildingBlocks.Security;

using EduCore.Modules.Platform.Models;

using EduCore.Modules.Platform.Services;

using Microsoft.AspNetCore.Http;

using Microsoft.AspNetCore.Mvc;

using Microsoft.AspNetCore.RateLimiting;



namespace EduCore.Modules.Platform.Controllers.V1;



[ApiController]

[Route("api/v1/system")]

public sealed class SystemController([FromServices] SystemInfoAppService service) : ControllerBase

{

    [HttpGet("info")]

    public async Task<IResult> GetSystemInfoAsync(CancellationToken cancellationToken)

        => (await service.GetSystemInfoAsync(HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);



}

