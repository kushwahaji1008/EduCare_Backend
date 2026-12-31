using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Crm.Contracts;
using EduCare.Modules.Crm.Models;
using EduCare.Modules.Crm.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EduCare.Modules.Crm.Controllers.V1;

[ApiController]
[Route("")]
[RequireEntitlement(EntitlementKeys.Admissions)]
public sealed class AdmissionsController(
    [FromServices] AdmissionsAppService service,
    [FromServices] AdmissionsAnalyticsAndImportService analytics) : ControllerBase
{
    // --- Public enquiry (entitlement checked inside service after tenant slug lookup) ---
    [HttpGet("/api/v1/public/enquiries/{tenantSlug}")]
    [SkipEntitlement]
    [EnableRateLimiting("auth")]
    public async Task<IResult> GetPublicInstitutionInfoAsync([FromRoute] string tenantSlug, CancellationToken ct)
        => (await service.GetPublicInstitutionInfoAsync(tenantSlug, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/public/enquiries/{tenantSlug}")]
    [SkipEntitlement]
    [EnableRateLimiting("auth")]
    public async Task<IResult> SubmitPublicEnquiryAsync([FromRoute] string tenantSlug, [FromBody] PublicEnquiryRequest request, CancellationToken ct)
        => (await service.SubmitPublicEnquiryAsync(tenantSlug, request, ct)).ToHttpResult(HttpContext);

    // --- Settings, sources, counsellors ---
    [HttpGet("/api/v1/admissions/settings")]
    public async Task<IResult> GetSettingsAsync(CancellationToken ct)
        => (await service.GetSettingsAsync(ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/admissions/settings")]
    public async Task<IResult> UpdateSettingsAsync([FromBody] UpdateAdmissionCrmSettingsRequest request, CancellationToken ct)
        => (await service.UpdateSettingsAsync(request, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/admissions/counsellors")]
    public async Task<IResult> ListCounsellorsAsync([FromQuery] Guid? branchId, CancellationToken ct)
        => (await service.ListCounsellorsAsync(branchId, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/leads/sources")]
    public async Task<IResult> ListLeadSourcesAsync(CancellationToken ct)
        => (await service.ListLeadSourcesAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/leads/sources")]
    public async Task<IResult> CreateLeadSourceAsync([FromBody] CreateLeadSourceRequest request, CancellationToken ct)
        => (await service.CreateLeadSourceAsync(request, ct)).ToHttpResult(HttpContext);

    // --- Leads ---
    [HttpGet("/api/v1/leads")]
    public async Task<IResult> ListLeadsAsync(
        [FromQuery] LeadStatus? status,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        [FromQuery] bool? overdueOnly,
        [FromQuery] Guid? branchId,
        [FromQuery] Guid? sourceId,
        [FromQuery] Guid? counsellorId,
        [FromQuery] LeadPriority? priority,
        [FromQuery] string? search,
        [FromQuery] string? program,
        [FromQuery] bool? unassignedOnly,
        [FromQuery] bool? dueTodayOnly,
        [FromQuery] DateTimeOffset? fromUtc,
        [FromQuery] DateTimeOffset? toUtc,
        [FromQuery] string? sortBy,
        CancellationToken ct)
        => (await service.ListLeadsAsync(status, page, pageSize, overdueOnly, branchId, sourceId, counsellorId, priority, search, program, unassignedOnly, dueTodayOnly, fromUtc, toUtc, sortBy, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/leads/{leadId:guid}")]
    public async Task<IResult> GetLeadAsync([FromRoute] Guid leadId, CancellationToken ct)
        => (await service.GetLeadAsync(leadId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/leads")]
    public async Task<IResult> CreateLeadAsync([FromBody] CreateLeadRequest request, CancellationToken ct)
        => (await service.CreateLeadAsync(request, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/leads/{leadId:guid}")]
    [HttpPatch("/api/v1/leads/{leadId:guid}")]
    public async Task<IResult> UpdateLeadAsync([FromRoute] Guid leadId, [FromBody] UpdateLeadStatusRequest request, CancellationToken ct)
        => (await service.UpdateLeadAsync(leadId, request, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/leads/{leadId:guid}/assign")]
    public async Task<IResult> AssignLeadAsync([FromRoute] Guid leadId, [FromBody] AssignLeadRequest request, CancellationToken ct)
        => (await service.AssignLeadAsync(leadId, request, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/leads/bulk-assign")]
    public async Task<IResult> BulkAssignLeadsAsync([FromBody] BulkAssignLeadsRequest request, CancellationToken ct)
        => (await service.BulkAssignLeadsAsync(request, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/leads/{leadId:guid}/activities")]
    public async Task<IResult> ListLeadActivitiesAsync([FromRoute] Guid leadId, CancellationToken ct)
        => (await service.ListLeadActivitiesAsync(leadId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/leads/{leadId:guid}/communications")]
    public async Task<IResult> LogLeadCommunicationAsync([FromRoute] Guid leadId, [FromBody] LogCommunicationRequest request, CancellationToken ct)
        => (await service.LogLeadCommunicationAsync(leadId, request, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/leads/export")]
    [EnableRateLimiting("exports")]
    public async Task<IResult> ExportLeadsCsvAsync([FromQuery] Guid? branchId, [FromQuery] LeadStatus? status, CancellationToken ct)
        => (await analytics.ExportLeadsCsvAsync(branchId, status, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/leads/import/confirm")]
    public async Task<IResult> ConfirmLeadImportAsync([FromBody] ConfirmLeadImportRequest request, CancellationToken ct)
        => (await analytics.ConfirmLeadImportAsync(request, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    // --- Follow-ups ---
    [HttpGet("/api/v1/leads/{leadId:guid}/follow-ups")]
    public async Task<IResult> ListLeadFollowUpsAsync([FromRoute] Guid leadId, CancellationToken ct)
        => (await service.ListLeadFollowUpsAsync(leadId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/leads/{leadId:guid}/follow-ups")]
    public async Task<IResult> AddFollowUpAsync([FromRoute] Guid leadId, [FromBody] CreateFollowUpRequest request, CancellationToken ct)
        => (await service.AddFollowUpAsync(leadId, request, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/admissions/follow-ups")]
    public async Task<IResult> ListFollowUpsWorkspaceAsync(
        [FromQuery] string? bucket,
        [FromQuery] Guid? branchId,
        [FromQuery] Guid? counsellorId,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken ct)
        => (await service.ListFollowUpsWorkspaceAsync(bucket, branchId, counsellorId, page, pageSize, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/admissions/follow-ups/{followUpId:guid}/complete")]
    public async Task<IResult> CompleteFollowUpAsync([FromRoute] Guid followUpId, [FromBody] CompleteFollowUpRequest request, CancellationToken ct)
        => (await service.CompleteFollowUpAsync(followUpId, request, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/admissions/follow-ups/{followUpId:guid}/reschedule")]
    public async Task<IResult> RescheduleFollowUpAsync([FromRoute] Guid followUpId, [FromBody] RescheduleFollowUpRequest request, CancellationToken ct)
        => (await service.RescheduleFollowUpAsync(followUpId, request, ct)).ToHttpResult(HttpContext);

    // --- Demo Classes ---
    [HttpGet("/api/v1/admissions/demos")]
    public async Task<IResult> ListDemosAsync(
        [FromQuery] Guid? branchId,
        [FromQuery] Guid? teacherId,
        [FromQuery] string? status,
        [FromQuery] DateTimeOffset? fromUtc,
        [FromQuery] DateTimeOffset? toUtc,
        CancellationToken ct)
        => (await service.ListDemosAsync(branchId, teacherId, status, fromUtc, toUtc, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/admissions/demos/{demoId:guid}")]
    public async Task<IResult> GetDemoAsync([FromRoute] Guid demoId, CancellationToken ct)
        => (await service.GetDemoAsync(demoId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/leads/{leadId:guid}/demos")]
    [HttpPost("/api/v1/leads/{leadId:guid}/demo-classes")]
    public async Task<IResult> ScheduleDemoAsync([FromRoute] Guid leadId, [FromBody] ScheduleDemoRequest request, CancellationToken ct)
        => (await service.ScheduleDemoAsync(leadId, request, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/admissions/demos/{demoId:guid}")]
    public async Task<IResult> UpdateDemoAsync([FromRoute] Guid demoId, [FromBody] UpdateDemoRequest request, CancellationToken ct)
        => (await service.UpdateDemoAsync(demoId, request, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/admissions/demos/{demoId:guid}/attendance")]
    public async Task<IResult> RecordDemoAttendanceAsync([FromRoute] Guid demoId, [FromBody] RecordDemoAttendanceRequest request, CancellationToken ct)
        => (await service.RecordDemoAttendanceAsync(demoId, request, ct)).ToHttpResult(HttpContext);

    // --- Analytics ---
    [HttpGet("/api/v1/leads/funnel")]
    [HttpGet("/api/v1/leads/analytics/funnel")]
    public async Task<IResult> GetFunnelAnalyticsAsync([FromQuery] Guid? branchId, CancellationToken ct)
        => (await analytics.GetFunnelAsync(branchId, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/admissions/analytics/overview")]
    public async Task<IResult> GetOverviewAsync([FromQuery] Guid? branchId, [FromQuery] DateTimeOffset? fromUtc, [FromQuery] DateTimeOffset? toUtc, CancellationToken ct)
        => (await analytics.GetOverviewAsync(branchId, fromUtc, toUtc, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/admissions/analytics/sources")]
    public async Task<IResult> GetSourcesReportAsync([FromQuery] Guid? branchId, CancellationToken ct)
        => (await analytics.GetSourceReportAsync(branchId, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/admissions/analytics/branches")]
    public async Task<IResult> GetBranchesReportAsync(CancellationToken ct)
        => (await analytics.GetBranchReportAsync(ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/admissions/analytics/counsellors")]
    public async Task<IResult> GetCounsellorsReportAsync([FromQuery] Guid? branchId, CancellationToken ct)
        => (await analytics.GetCounsellorReportAsync(branchId, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/admissions/analytics/lost-reasons")]
    public async Task<IResult> GetLostReasonsReportAsync([FromQuery] Guid? branchId, CancellationToken ct)
        => (await analytics.GetLostReasonsReportAsync(branchId, ct)).ToHttpResult(HttpContext);

    // --- Checklists & Applications ---
    [HttpGet("/api/v1/admissions/checklist")]
    public async Task<IResult> ListChecklistAsync(CancellationToken ct)
        => (await service.ListChecklistAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/admissions/checklist")]
    public async Task<IResult> UpsertChecklistItemAsync([FromBody] CreateChecklistItemRequest request, CancellationToken ct)
        => (await service.UpsertChecklistItemAsync(request, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/admissions")]
    public async Task<IResult> ListAdmissionsAsync([FromQuery] AdmissionStatus? status, [FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] Guid? branchId, [FromQuery] string? search, CancellationToken ct)
        => (await service.ListAdmissionsAsync(status, page, pageSize, branchId, search, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/admissions/{admissionId:guid}")]
    public async Task<IResult> GetAdmissionAsync([FromRoute] Guid admissionId, CancellationToken ct)
        => (await service.GetAdmissionAsync(admissionId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/admissions")]
    public async Task<IResult> CreateAdmissionAsync([FromBody] CreateAdmissionRequest request, CancellationToken ct)
        => (await service.CreateAdmissionAsync(request, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/admissions/{admissionId:guid}")]
    public async Task<IResult> UpdateAdmissionAsync([FromRoute] Guid admissionId, [FromBody] UpdateAdmissionRequest request, CancellationToken ct)
        => (await service.UpdateAdmissionAsync(admissionId, request, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/admissions/{admissionId:guid}/submit")]
    public async Task<IResult> SubmitAdmissionAsync([FromRoute] Guid admissionId, CancellationToken ct)
        => (await service.SubmitAdmissionAsync(admissionId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/admissions/{admissionId:guid}/review")]
    public async Task<IResult> ReviewAdmissionAsync([FromRoute] Guid admissionId, [FromBody] ReviewAdmissionRequest request, CancellationToken ct)
        => (await service.ReviewAdmissionAsync(admissionId, request, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/admissions/{admissionId:guid}/decision")]
    public async Task<IResult> DecideAdmissionAsync([FromRoute] Guid admissionId, [FromBody] AdmissionDecisionRequest request, CancellationToken ct)
        => (await service.DecideAdmissionAsync(admissionId, request, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/admissions/{admissionId:guid}/enroll")]
    public async Task<IResult> EnrollAdmissionAsync([FromRoute] Guid admissionId, [FromBody] EnrollAdmissionRequest request, CancellationToken ct)
        => (await service.EnrollAdmissionAsync(admissionId, request, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    // --- Documents ---
    [HttpPost("/api/v1/admissions/{admissionId:guid}/documents")]
    [IgnoreAntiforgeryToken]
    [EnableRateLimiting("uploads")]
    public async Task<IResult> UploadAdmissionDocumentAsync([FromRoute] Guid admissionId, [FromForm] IFormFile file, [FromQuery] string documentType, CancellationToken ct)
        => (await service.UploadAdmissionDocumentAsync(admissionId, file, documentType, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/admissions/{admissionId:guid}/documents/{documentId:guid}/verify")]
    public async Task<IResult> VerifyDocumentAsync([FromRoute] Guid admissionId, [FromRoute] Guid documentId, CancellationToken ct)
        => (await service.VerifyDocumentAsync(admissionId, documentId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/admissions/{admissionId:guid}/documents/{documentId:guid}/reject")]
    public async Task<IResult> RejectDocumentAsync([FromRoute] Guid admissionId, [FromRoute] Guid documentId, [FromBody] RejectDocumentRequest request, CancellationToken ct)
        => (await service.RejectDocumentAsync(admissionId, documentId, request, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/admissions/{admissionId:guid}/documents/{documentId:guid}/download")]
    public async Task<IResult> GetAdmissionDocumentDownloadUrlAsync([FromRoute] Guid admissionId, [FromRoute] Guid documentId, CancellationToken ct)
        => (await service.GetAdmissionDocumentDownloadUrlAsync(admissionId, documentId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);
}
