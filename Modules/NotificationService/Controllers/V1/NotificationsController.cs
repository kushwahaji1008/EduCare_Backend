using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Security;

using EduCare.Modules.Notification.Models;

using EduCare.Modules.Notification.Services;

using Microsoft.AspNetCore.Http;

using Microsoft.AspNetCore.Mvc;

using Microsoft.AspNetCore.RateLimiting;



namespace EduCare.Modules.Notification.Controllers.V1;



[ApiController]

[Route("")]

[RequireEntitlement(EntitlementKeys.CommsPortals)]
public sealed class NotificationsController([FromServices] NotificationsAppService service) : ControllerBase

{

    [HttpGet("/api/v1/communications/notices")]

    public async Task<IResult> ListNoticesAsync(CancellationToken ct)

        => (await service.ListNoticesAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/communications/notices")]

    public async Task<IResult> PublishNoticeAsync([FromBody] PublishNoticeRequest req, CancellationToken ct)

        => (await service.PublishNoticeAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/communications/notifications")]

    public async Task<IResult> ListMyNotificationsAsync(CancellationToken ct)

        => (await service.ListMyNotificationsAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/communications/notifications/{notificationId:guid}/read")]
    [HttpPatch("/api/v1/notifications/{notificationId:guid}/read")]
    public async Task<IResult> MarkNotificationReadAsync([FromRoute] Guid notificationId, CancellationToken ct)
        => (await service.MarkNotificationReadAsync(notificationId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/notifications/read-all")]
    [HttpPost("/api/v1/communications/notifications/read-all")]
    public async Task<IResult> MarkAllNotificationsReadAsync(CancellationToken ct)
        => (await service.MarkAllNotificationsReadAsync(ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/communications/templates")]

    public async Task<IResult> ListTemplatesAsync(CancellationToken ct)

        => (await service.ListTemplatesAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/communications/templates")]

    public async Task<IResult> CreateTemplateAsync([FromBody] CreateTemplateRequest req, CancellationToken ct)

        => (await service.CreateTemplateAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/communications/preferences")]

    public async Task<IResult> ListMyPreferencesAsync(CancellationToken ct)

        => (await service.ListMyPreferencesAsync(ct)).ToHttpResult(HttpContext);



    [HttpPut("/api/v1/communications/preferences")]

    public async Task<IResult> UpsertPreferenceAsync([FromBody] UpdatePreferenceRequest req, CancellationToken ct)

        => (await service.UpsertPreferenceAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/communications/dispatch")]

    public async Task<IResult> DispatchNotificationAsync([FromBody] DispatchNotificationRequest req, CancellationToken ct)

        => (await service.DispatchNotificationAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/communications/deliveries")]

    public async Task<IResult> ListDeliveriesAsync(CancellationToken ct)

        => (await service.ListDeliveriesAsync(ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/communications/messages")]

    public async Task<IResult> ListMyMessagesAsync(CancellationToken ct)

        => (await service.ListMyMessagesAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/communications/messages")]

    public async Task<IResult> SendSafeguardedMessageAsync([FromBody] SendSafeguardedMessageRequest req, CancellationToken ct)

        => (await service.SendSafeguardedMessageAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/communications/push-devices")]

    public async Task<IResult> RegisterPushDeviceAsync([FromBody] RegisterPushDeviceRequest req, CancellationToken ct)

        => (await service.RegisterPushDeviceAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/portals/parent/children/{studentId:guid}/summary")]

    public async Task<IResult> GetParentChildSummaryAsync([FromRoute] Guid studentId, CancellationToken ct)

        => (await service.GetParentChildSummaryAsync(studentId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/portals/student/me")]

    public async Task<IResult> GetStudentSelfPortalAsync(CancellationToken ct)

        => (await service.GetStudentSelfPortalAsync(ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/portals/teacher/me")]

    public async Task<IResult> GetTeacherSelfPortalAsync(CancellationToken ct)

        => (await service.GetTeacherSelfPortalAsync(ct)).ToHttpResult(HttpContext);



}

