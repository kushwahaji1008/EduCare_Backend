using EduCore.BuildingBlocks.Abstractions.Entitlements;
using EduCore.BuildingBlocks.Security;

using EduCore.Modules.Crm.Models;

using EduCore.Modules.Crm.Contracts;
using EduCore.Modules.Crm.Services;

using Microsoft.AspNetCore.Http;

using Microsoft.AspNetCore.Mvc;

using Microsoft.AspNetCore.RateLimiting;



namespace EduCore.Modules.Crm.Controllers.V1;



[ApiController]

[Route("")]

[RequireEntitlement(EntitlementKeys.Admissions)]
public sealed class AdmissionsController([FromServices] AdmissionsAppService service) : ControllerBase

{

    [HttpPost("/api/v1/public/enquiries/{tenantSlug}")]
    [SkipEntitlement]
    [EnableRateLimiting("auth")]

    public async Task<IResult> SubmitPublicEnquiryAsync([FromRoute] string tenantSlug, [FromBody] PublicEnquiryRequest request, CancellationToken ct)

        => (await service.SubmitPublicEnquiryAsync(tenantSlug, request, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/leads/sources")]

    public async Task<IResult> ListLeadSourcesAsync(CancellationToken ct)

        => (await service.ListLeadSourcesAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/leads/sources")]

    public async Task<IResult> CreateLeadSourceAsync([FromBody] CreateLeadSourceRequest request, CancellationToken ct)

        => (await service.CreateLeadSourceAsync(request, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/leads")]

    public async Task<IResult> ListLeadsAsync([FromQuery] LeadStatus? status, [FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] bool? overdueOnly, CancellationToken ct)

        => (await service.ListLeadsAsync(status, page, pageSize, overdueOnly, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/leads")]

    public async Task<IResult> CreateLeadAsync([FromBody] CreateLeadRequest request, CancellationToken ct)

        => (await service.CreateLeadAsync(request, ct)).ToHttpResult(HttpContext);



    [HttpPatch("/api/v1/leads/{leadId:guid}")]

    public async Task<IResult> UpdateLeadAsync([FromRoute] Guid leadId, [FromBody] UpdateLeadStatusRequest request, CancellationToken ct)

        => (await service.UpdateLeadAsync(leadId, request, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/leads/{leadId:guid}/follow-ups")]

    public async Task<IResult> AddFollowUpAsync([FromRoute] Guid leadId, [FromBody] CreateFollowUpRequest request, CancellationToken ct)

        => (await service.AddFollowUpAsync(leadId, request, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/leads/{leadId:guid}/demos")]

    public async Task<IResult> ScheduleDemoAsync([FromRoute] Guid leadId, [FromBody] ScheduleDemoRequest request, CancellationToken ct)

        => (await service.ScheduleDemoAsync(leadId, request, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/leads/analytics/funnel")]

    public async Task<IResult> GetFunnelAnalyticsAsync(CancellationToken ct)

        => (await service.GetFunnelAnalyticsAsync(ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/admissions/checklist")]

    public async Task<IResult> ListChecklistAsync(CancellationToken ct)

        => (await service.ListChecklistAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/admissions/checklist")]

    public async Task<IResult> UpsertChecklistItemAsync([FromBody] CreateChecklistItemRequest request, CancellationToken ct)

        => (await service.UpsertChecklistItemAsync(request, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/admissions")]

    public async Task<IResult> ListAdmissionsAsync([FromQuery] AdmissionStatus? status, [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct)

        => (await service.ListAdmissionsAsync(status, page, pageSize, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/admissions/{admissionId:guid}")]

    public async Task<IResult> GetAdmissionAsync([FromRoute] Guid admissionId, CancellationToken ct)

        => (await service.GetAdmissionAsync(admissionId, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/admissions")]

    public async Task<IResult> CreateAdmissionAsync([FromBody] CreateAdmissionRequest request, CancellationToken ct)

        => (await service.CreateAdmissionAsync(request, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/admissions/{admissionId:guid}/decision")]

    public async Task<IResult> DecideAdmissionAsync([FromRoute] Guid admissionId, [FromBody] AdmissionDecisionRequest request, CancellationToken ct)

        => (await service.DecideAdmissionAsync(admissionId, request, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/admissions/{admissionId:guid}/enroll")]

    public async Task<IResult> EnrollAdmissionAsync([FromRoute] Guid admissionId, [FromBody] EnrollAdmissionRequest request, CancellationToken ct)

        => (await service.EnrollAdmissionAsync(admissionId, request, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/admissions/{admissionId:guid}/documents")]
    [IgnoreAntiforgeryToken]

    public async Task<IResult> UploadAdmissionDocumentAsync([FromRoute] Guid admissionId, [FromForm] IFormFile file, [FromQuery] string documentType, CancellationToken ct)

        => (await service.UploadAdmissionDocumentAsync(admissionId, file, documentType, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/admissions/{admissionId:guid}/documents/{documentId:guid}/download")]

    public async Task<IResult> GetAdmissionDocumentDownloadUrlAsync([FromRoute] Guid admissionId, [FromRoute] Guid documentId, CancellationToken ct)

        => (await service.GetAdmissionDocumentDownloadUrlAsync(admissionId, documentId, ct)).ToHttpResult(HttpContext);



}

