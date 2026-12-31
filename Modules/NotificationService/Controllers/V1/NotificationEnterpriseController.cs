using System.Text;
using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Notification.Models;
using EduCare.Modules.Notification.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EduCare.Modules.Notification.Controllers.V1;

[ApiController]
[Route("")]
[RequireEntitlement(EntitlementKeys.CommsPortals)]
public sealed class NotificationEnterpriseController([FromServices] NotificationEnterpriseService service) : ControllerBase
{
    // ─── NOTIFICATION CENTER ────────────────────────────────────────────────
    [HttpGet("/api/v1/notifications")]
    public async Task<IResult> ListNotificationsAsync(
        [FromQuery] string? category,
        [FromQuery] bool unreadOnly = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
        => (await service.ListNotificationsAsync(category, unreadOnly, page, pageSize, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/notifications/unread-count")]
    public async Task<IResult> GetUnreadCountAsync(CancellationToken ct)
        => (await service.GetUnreadCountAsync(ct)).ToHttpResult(HttpContext);

    // ─── ANNOUNCEMENTS ──────────────────────────────────────────────────────
    [HttpGet("/api/v1/announcements")]
    public async Task<IResult> ListAnnouncementsAsync([FromQuery] string? status, CancellationToken ct)
        => (await service.ListAnnouncementsAsync(status, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/announcements")]
    public async Task<IResult> CreateAnnouncementAsync([FromBody] CreateAnnouncementRequest req, CancellationToken ct)
        => (await service.CreateAnnouncementAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/announcements/{id:guid}")]
    public async Task<IResult> UpdateAnnouncementAsync([FromRoute] Guid id, [FromBody] UpdateAnnouncementRequest req, CancellationToken ct)
        => (await service.UpdateAnnouncementAsync(id, req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/announcements/{id:guid}/send")]
    public async Task<IResult> SendAnnouncementAsync([FromRoute] Guid id, CancellationToken ct)
        => (await service.SendAnnouncementAsync(id, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/announcements/{id:guid}/cancel")]
    public async Task<IResult> CancelAnnouncementAsync([FromRoute] Guid id, CancellationToken ct)
        => (await service.CancelAnnouncementAsync(id, ct)).ToHttpResult(HttpContext);

    // ─── TEMPLATES ──────────────────────────────────────────────────────────
    [HttpGet("/api/v1/notifications/templates")]
    public async Task<IResult> ListTemplatesAsync([FromQuery] string? eventKey, [FromQuery] string? locale, CancellationToken ct)
        => (await service.ListTemplatesAsync(eventKey, locale, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/notifications/templates")]
    public async Task<IResult> CreateTemplateAsync([FromBody] UpsertTemplateEnterpriseRequest req, CancellationToken ct)
        => (await service.CreateTemplateAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/notifications/templates/{id:guid}")]
    public async Task<IResult> UpdateTemplateAsync([FromRoute] Guid id, [FromBody] UpsertTemplateEnterpriseRequest req, CancellationToken ct)
        => (await service.UpdateTemplateAsync(id, req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/notifications/templates/{id:guid}/preview")]
    public async Task<IResult> PreviewTemplateGetAsync([FromRoute] Guid id, CancellationToken ct)
        => (await service.PreviewTemplateAsync(id, null, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/notifications/templates/{id:guid}/preview")]
    public async Task<IResult> PreviewTemplatePostAsync([FromRoute] Guid id, [FromBody] PreviewTemplateRequest req, CancellationToken ct)
        => (await service.PreviewTemplateAsync(id, req.SampleVariables, ct)).ToHttpResult(HttpContext);

    // ─── PREFERENCES MATRIX ─────────────────────────────────────────────────
    [HttpGet("/api/v1/notifications/preferences")]
    public async Task<IResult> GetPreferencesMatrixAsync(CancellationToken ct)
        => (await service.GetPreferencesMatrixAsync(ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/notifications/preferences")]
    public async Task<IResult> UpsertPreferencesMatrixAsync([FromBody] UpdatePreferencesMatrixRequest req, CancellationToken ct)
        => (await service.UpsertPreferencesMatrixAsync(req, ct)).ToHttpResult(HttpContext);

    // ─── DELIVERY LOGS & DEAD LETTERS ───────────────────────────────────────
    [HttpGet("/api/v1/notifications/delivery-logs")]
    public async Task<IResult> ListDeliveryLogsAsync(
        [FromQuery] string? channel,
        [FromQuery] string? status,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
        => (await service.ListDeliveryLogsAsync(channel, status, search, page, pageSize, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/notifications/dead-letters")]
    public async Task<IResult> ListDeadLettersAsync(CancellationToken ct)
        => (await service.ListDeadLettersAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/notifications/dead-letters/{id:guid}/retry")]
    public async Task<IResult> RetryDeadLetterAsync([FromRoute] Guid id, CancellationToken ct)
        => (await service.RetryDeadLetterAsync(id, ct)).ToHttpResult(HttpContext);

    // ─── MESSAGE CREDITS ────────────────────────────────────────────────────
    [HttpGet("/api/v1/notifications/credits")]
    public async Task<IResult> GetCreditsSummaryAsync(CancellationToken ct)
        => (await service.GetCreditsSummaryAsync(ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/notifications/credits/transactions")]
    public async Task<IResult> ListCreditTransactionsAsync(CancellationToken ct)
        => (await service.ListCreditTransactionsAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/notifications/credits/adjust")]
    public async Task<IResult> AdjustCreditsAsync([FromBody] AdjustMessageCreditsRequest req, CancellationToken ct)
        => (await service.AdjustCreditsAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    // ─── DELIVERY RECEIPT WEBHOOKS ──────────────────────────────────────────
    [HttpPost("/api/v1/notifications/webhooks/{provider}")]
    [AllowAnonymous]
    [SkipEntitlement]
    public async Task<IResult> ProcessWebhookAsync(
        [FromRoute] string provider,
        [FromHeader(Name = "X-Webhook-Signature")] string? signatureHeader,
        [FromHeader(Name = "X-Webhook-Timestamp")] string? timestampHeader,
        [FromHeader(Name = "X-Tenant-Slug")] string? tenantSlugHeader,
        CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body, Encoding.UTF8);
        string rawBody = await reader.ReadToEndAsync(ct);
        return (await service.ProcessProviderWebhookAsync(provider, rawBody, signatureHeader, timestampHeader, tenantSlugHeader, ct)).ToHttpResult(HttpContext);
    }
}
