using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Security;

using EduCare.Modules.Platform.Models;

using EduCare.Modules.Platform.Services;

using Microsoft.AspNetCore.Http;

using Microsoft.AspNetCore.Mvc;

using Microsoft.AspNetCore.RateLimiting;



namespace EduCare.Modules.Platform.Controllers.V1;



[ApiController]

[Route("")]

[RequireEntitlement(EntitlementKeys.Core)]
public sealed class SettingsController([FromServices] PlatformSettingsAppService service) : ControllerBase

{

    [HttpGet("/api/v1/tenant/domains")]
    [HttpGet("/api/v1/domains")]
    public async Task<IResult> ListDomainsAsync(CancellationToken ct)

        => (await service.ListDomainsAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/tenant/domains")]
    [HttpPost("/api/v1/domains")]
    public async Task<IResult> AddDomainAsync([FromBody] AddDomainRequest request, CancellationToken ct)

        => (await service.AddDomainAsync(request, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/tenant/domains/{domainId:guid}/verify")]
    [HttpPost("/api/v1/domains/{domainId:guid}/verify")]
    public async Task<IResult> VerifyDomainAsync([FromRoute] Guid domainId, CancellationToken ct)
        => (await service.VerifyDomainAsync(domainId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpDelete("/api/v1/tenant/domains/{domainId:guid}")]
    [HttpDelete("/api/v1/domains/{domainId:guid}")]
    public async Task<IResult> DeleteDomainAsync([FromRoute] Guid domainId, CancellationToken ct)
        => (await service.DeleteDomainAsync(domainId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/tenant/holidays")]
    [HttpGet("/api/v1/holidays")]
    public async Task<IResult> ListHolidaysAsync(CancellationToken ct)

        => (await service.ListHolidaysAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/tenant/holidays")]
    [HttpPost("/api/v1/holidays")]
    public async Task<IResult> CreateHolidayAsync([FromBody] CreateHolidayRequest request, CancellationToken ct)

        => (await service.CreateHolidayAsync(request, ct)).ToHttpResult(HttpContext);



    [HttpDelete("/api/v1/tenant/holidays/{holidayId:guid}")]
    [HttpDelete("/api/v1/holidays/{holidayId:guid}")]
    public async Task<IResult> DeleteHolidayAsync([FromRoute] Guid holidayId, CancellationToken ct)

        => (await service.DeleteHolidayAsync(holidayId, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/tenant/templates")]

    public async Task<IResult> ListTemplatesAsync(CancellationToken ct)

        => (await service.ListTemplatesAsync(ct)).ToHttpResult(HttpContext);



    [HttpPut("/api/v1/tenant/templates")]

    public async Task<IResult> UpsertTemplateAsync([FromBody] UpsertTemplateRequest request, CancellationToken ct)

        => (await service.UpsertTemplateAsync(request, ct)).ToHttpResult(HttpContext);



}

