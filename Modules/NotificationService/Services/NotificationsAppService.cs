using EduCare.Modules.Notification.Contracts;

using Microsoft.AspNetCore.Http;

using EduCare.BuildingBlocks.Abstractions.Ports;

using System.Text.Json;

using EduCare.Api.Hubs;

using EduCare.BuildingBlocks.Security;

using EduCare.BuildingBlocks.Application.Messaging;

using EduCare.BuildingBlocks.Domain.Abstractions;

using EduCare.BuildingBlocks.Domain.Exceptions;

using EduCare.Modules.Communications.Contracts;

using EduCare.Modules.Communications.Domain;

using EduCare.Modules.Communications.Persistence;

using EduCare.BuildingBlocks.Abstractions.Security;

using Microsoft.AspNetCore.SignalR;

using Microsoft.EntityFrameworkCore;

using EduCare.BuildingBlocks.Application.Results;

using EduCare.Modules.Notification.Models;



namespace EduCare.Modules.Notification.Services;



public sealed class NotificationsAppService(IAuthorizationPolicyContext authz, CommunicationsDbContext db, IHubContext<NotificationHub> hub, IAuditEventRecorder audit, IClock clock, IEmailSender emailSender, ISmsSender smsSender, IWhatsAppSender whatsAppSender, IPushSender pushSender, IStudentEnrollmentPort guardianChecker, ITeacherAssignmentPort teacherChecker, IPortalDataPort portalData)

{


    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckAuthenticated(IAuthorizationPolicyContext ctx, bool allowDuringMfaSetup = false)
    {
        var session = ctx.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired && !allowDuringMfaSetup) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA enrollment required", "Your role requires MFA enrollment before accessing this resource.")); }
        return (session, null);
    }

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckPermission(IAuthorizationPolicyContext ctx, string permissionCode, bool requireTenantScope = false, bool requirePlatformScope = false)
    {
        var (session, err) = CheckAuthenticated(ctx);
        if (err is not null || session is null) { return (null, err); }
        if (requirePlatformScope && !session.IsPlatformMode) { return (null, ServiceOutcome.Fail(403, "PLATFORM_SCOPE_REQUIRED", "Platform scope required", "Switch to Platform Control Plane context to perform this action.")); }
        if (requireTenantScope && !session.ActiveTenantId.HasValue) { return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant scope required", "Select an active institution tenant to perform this action.")); }
        if (!ctx.HasPermission(permissionCode)) { return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'.")); }
        return (session, null);
    }


    public async Task<ServiceOutcome> ListNoticesAsync(CancellationToken ct)

    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);

        if (authErr is not null || session is null) { return authErr!; }
        if (!session.ActiveTenantId.HasValue) { return ServiceOutcome.Fail( 403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }
        bool canSeeAll = authz.HasPermission(PermissionCodes.CommsNoticesPublish) || authz.HasPermission(PermissionCodes.AcademicsManage);
        bool isParent = session.Roles.Contains(RoleCodes.Parent, StringComparer.Ordinal);
        bool isStudent = session.Roles.Contains(RoleCodes.Student, StringComparer.Ordinal);
        bool isStaff = !isParent && !isStudent;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var items = await db.Notices.AsNoTracking()
            .Where(n => n.BranchId == null || !session.ActiveBranchId.HasValue || n.BranchId == session.ActiveBranchId)
            .Where(n => canSeeAll
                || n.AudienceScope == "All"
                || (isStudent && n.AudienceScope == "Students")
                || (isParent && n.AudienceScope == "Parents")
                || (isStaff && n.AudienceScope == "Staff"))
            .OrderByDescending(n => n.PublishedAtUtc)
            .Take(50)
            .ToListAsync(ct);
        return ServiceOutcome.Ok(items);
    }



    public async Task<ServiceOutcome> PublishNoticeAsync(PublishNoticeRequest req, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.CommsNoticesPublish, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        var notice = new Notice
        {
            TenantId = tenantId,
            BranchId = req.BranchId,
            AudienceScope = req.AudienceScope.Trim(),
            Category = req.Category.Trim(),
            Title = req.Title.Trim(),
            Body = req.Body.Trim(),
            PublishedByUserId = session.UserId,
            PublishedAtUtc = now,
            ExpiresAtUtc = req.ExpiresAtUtc
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Notices.Add(notice);

        var targets = (req.RecipientUserIds ?? []).Distinct().ToList();
        foreach (Guid uid in targets)
        {
            db.InAppNotifications.Add(new InAppNotification
            {
                TenantId = tenantId,
                RecipientUserId = uid,
                NoticeId = notice.Id,
                Category = notice.Category,
                Title = notice.Title,
                Body = notice.Body,
                CreatedAtUtc = now
            });
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        string group = req.BranchId.HasValue
            ? NotificationHub.BranchGroup(tenantId, req.BranchId.Value)
            : NotificationHub.TenantGroup(tenantId);
        await hub.Clients.Group(group).SendAsync("noticePublished", new
        {
            notice.Id, notice.Title, notice.Category, notice.AudienceScope, notice.PublishedAtUtc
        }, ct);

        await audit.RecordAsync(tenantId, req.BranchId, session.UserId, "user", "comms.notice_published", "notice",
            notice.Id.ToString("D"), "succeeded", notice.AudienceScope, correlationId, null,
            outboxEventType: "comms.notice.published",
            outboxPayloadJson: JsonSerializer.Serialize(new { tenantId, notice.Id, notice.Category, recipientCount = targets.Count }),
            cancellationToken: ct);

        return ServiceOutcome.Created($"/api/v1/communications/notices/{notice.Id}", notice);
    }



    public async Task<ServiceOutcome> ListMyNotificationsAsync(CancellationToken ct)

    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);

        if (authErr is not null || session is null) { return authErr!; }
        if (!session.ActiveTenantId.HasValue) { return ServiceOutcome.Fail( 403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var items = await db.InAppNotifications.AsNoTracking()
            .Where(n => n.RecipientUserId == session.UserId)
            .OrderByDescending(n => n.CreatedAtUtc)
            .Take(100)
            .ToListAsync(ct);
        return ServiceOutcome.Ok(new { unreadCount = items.Count(i => !i.IsRead), items });
    }

    public async Task<ServiceOutcome> MarkAllNotificationsReadAsync(CancellationToken ct)
    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null || session is null || !session.ActiveTenantId.HasValue) { return authErr ?? ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }
        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        int updated = await db.InAppNotifications
            .Where(n => n.RecipientUserId == session.UserId && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true).SetProperty(n => n.ReadAtUtc, now), ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(new { markedRead = updated });
    }



    public async Task<ServiceOutcome> MarkNotificationReadAsync(Guid notificationId, CancellationToken ct)

    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);

        if (authErr is not null || session is null) { return authErr!; }
        if (!session.ActiveTenantId.HasValue) { return ServiceOutcome.Fail( 403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var item = await db.InAppNotifications.FirstOrDefaultAsync(n => n.Id == notificationId && n.RecipientUserId == session.UserId, ct);
        if (item is null) { return ServiceOutcome.Fail( 404, "NOTIFICATION_NOT_FOUND", "Not found", "Notification not found."); }
        if (!item.IsRead)
        {
            item.IsRead = true;
            item.ReadAtUtc = clock.UtcNow;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        return ServiceOutcome.Ok(item);
    }



    public async Task<ServiceOutcome> ListTemplatesAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.TenantSettingsRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.NotificationTemplates.AsNoTracking().OrderBy(t => t.Code).ThenBy(t => t.Locale).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateTemplateAsync(CreateTemplateRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.TenantSettingsWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        var t = new NotificationTemplate
        {
            TenantId = session.ActiveTenantId!.Value,
            Code = req.Code.Trim().ToUpperInvariant(),
            Channel = req.Channel,
            Locale = req.Locale.Trim().ToLowerInvariant(),
            SubjectTemplate = req.SubjectTemplate?.Trim(),
            BodyTemplate = req.BodyTemplate
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.NotificationTemplates.Add(t);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/communications/templates", t);
    }



    public async Task<ServiceOutcome> ListMyPreferencesAsync(CancellationToken ct)

    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);

        if (authErr is not null || session is null) { return authErr!; }
        if (!session.ActiveTenantId.HasValue) { return ServiceOutcome.Fail( 403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.NotificationPreferences.AsNoTracking().Where(p => p.UserId == session.UserId).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> UpsertPreferenceAsync(UpdatePreferenceRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);

        if (authErr is not null || session is null) { return authErr!; }
        if (!session.ActiveTenantId.HasValue) { return ServiceOutcome.Fail( 403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }
        string category = req.Category.Trim();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var pref = await db.NotificationPreferences.FirstOrDefaultAsync(p => p.UserId == session.UserId && p.Channel == req.Channel && p.Category == category, ct);
        if (pref is null)
        {
            pref = new NotificationPreference
            {
                TenantId = session.ActiveTenantId.Value,
                UserId = session.UserId,
                Channel = req.Channel,
                Category = category,
                IsOptedOut = req.IsOptedOut,
                UpdatedAtUtc = clock.UtcNow
            };
            db.NotificationPreferences.Add(pref);
        }
        else
        {
            pref.IsOptedOut = req.IsOptedOut;
            pref.UpdatedAtUtc = clock.UtcNow;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(pref);
    }



    public async Task<ServiceOutcome> DispatchNotificationAsync(DispatchNotificationRequest req, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.CommsNoticesPublish, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        string locale = string.IsNullOrWhiteSpace(req.Locale) ? "en" : req.Locale.Trim().ToLowerInvariant();
        string category = req.Category.Trim();
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Enforce opt-out preference before touching any external provider (FR-COM-003)
        if (req.RecipientUserId.HasValue)
        {
            bool optedOut = await db.NotificationPreferences.AsNoTracking()
                .AnyAsync(p => p.UserId == req.RecipientUserId.Value && p.Channel == req.Channel && p.Category == category && p.IsOptedOut, ct);
            if (optedOut)
            {
                var skipped = new NotificationDelivery
                {
                    TenantId = tenantId, RecipientUserId = req.RecipientUserId, Channel = req.Channel,
                    Category = category, RecipientAddress = req.RecipientAddress.Trim(), TemplateCode = req.TemplateCode,
                    Locale = locale, Status = DeliveryStatus.SkippedOptOut, CreatedAtUtc = now
                };
                db.NotificationDeliveries.Add(skipped);
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return ServiceOutcome.Ok(skipped);
            }
        }

        string renderedSubject = req.Subject ?? string.Empty;
        string renderedBody = req.Body ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(req.TemplateCode))
        {
            string code = req.TemplateCode.Trim().ToUpperInvariant();
            var template = await db.NotificationTemplates.AsNoTracking()
                .FirstOrDefaultAsync(t => t.Code == code && t.Channel == req.Channel && t.Locale == locale && t.IsActive, ct);
            if (template is null) { return ServiceOutcome.Fail( 404, "TEMPLATE_NOT_FOUND", "Not found", "Active notification template not found for channel/locale."); }
            var vars = req.Variables ?? new Dictionary<string, string>();
            try
            {
                renderedBody = TemplateRenderer.Render(template.BodyTemplate, vars, req.Channel);
                if (!string.IsNullOrWhiteSpace(template.SubjectTemplate))
                {
                    renderedSubject = TemplateRenderer.Render(template.SubjectTemplate, vars, req.Channel);
                }
            }
            catch (DomainException ex)
            {
                return ServiceOutcome.Fail( 400, ex.ErrorCode, "Template error", ex.Message);
            }
        }

        var delivery = new NotificationDelivery
        {
            TenantId = tenantId, RecipientUserId = req.RecipientUserId, Channel = req.Channel,
            Category = category, RecipientAddress = req.RecipientAddress.Trim(), TemplateCode = req.TemplateCode,
            Locale = locale, Status = DeliveryStatus.Queued, CreatedAtUtc = now
        };

        try
        {
            switch (req.Channel)
            {
                case NotificationChannel.InApp:
                    if (!req.RecipientUserId.HasValue) { return ServiceOutcome.Fail( 400, "RECIPIENT_USER_REQUIRED", "Invalid target", "In-app notifications require recipientUserId."); }
                    db.InAppNotifications.Add(new InAppNotification { TenantId = tenantId, RecipientUserId = req.RecipientUserId.Value, Category = category, Title = renderedSubject, Body = renderedBody, CreatedAtUtc = now });
                    delivery.Status = DeliveryStatus.Sent;
                    delivery.ProviderName = "signalr-inapp";
                    delivery.SentAtUtc = now;
                    await hub.Clients.Group(NotificationHub.UserGroup(tenantId, req.RecipientUserId.Value))
                        .SendAsync("notificationReceived", new { title = renderedSubject, body = renderedBody, category }, ct);
                    break;
                case NotificationChannel.Email:
                    var emailRes = await emailSender.SendAsync(new EmailMessage(req.RecipientAddress, renderedSubject, renderedBody, renderedBody, tenantId, correlationId), ct);
                    delivery.Status = DeliveryStatus.Sent; delivery.ProviderName = emailRes.ProviderName; delivery.ProviderReference = emailRes.ProviderMessageId; delivery.SentAtUtc = emailRes.DispatchedAtUtc;
                    break;
                case NotificationChannel.Sms:
                    var smsRes = await smsSender.SendAsync(new SmsMessage(req.RecipientAddress, renderedBody, tenantId, correlationId, req.TemplateCode), ct);
                    delivery.Status = DeliveryStatus.Sent; delivery.ProviderName = smsRes.ProviderName; delivery.ProviderReference = smsRes.ProviderMessageId; delivery.SentAtUtc = smsRes.DispatchedAtUtc;
                    break;
                case NotificationChannel.WhatsApp:
                    var waRes = await whatsAppSender.SendAsync(new WhatsAppMessage(req.RecipientAddress, req.TemplateCode ?? "general_notice", locale, [renderedBody], tenantId, correlationId), ct);
                    delivery.Status = DeliveryStatus.Sent; delivery.ProviderName = waRes.ProviderName; delivery.ProviderReference = waRes.ProviderMessageId; delivery.SentAtUtc = waRes.DispatchedAtUtc;
                    break;
                case NotificationChannel.Push:
                    var pushRes = await pushSender.SendAsync(req.RecipientAddress, renderedSubject, renderedBody, ct);
                    delivery.Status = DeliveryStatus.Sent; delivery.ProviderName = pushRes.ProviderName; delivery.ProviderReference = pushRes.ProviderMessageId; delivery.SentAtUtc = pushRes.DispatchedAtUtc;
                    break;
            }
        }
        catch (ConfigurationMissingException ex)
        {
            delivery.Status = DeliveryStatus.Failed;
            delivery.LastError = ex.Message;
            db.NotificationDeliveries.Add(delivery);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            throw; // Fail loudly with CONFIGURATION_MISSING (never fake sent!)
        }

        db.NotificationDeliveries.Add(delivery);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(delivery);
    }



    public async Task<ServiceOutcome> ListDeliveriesAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.AuditRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.NotificationDeliveries.AsNoTracking().OrderByDescending(d => d.CreatedAtUtc).Take(100).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> ListMyMessagesAsync(CancellationToken ct)

    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);

        if (authErr is not null || session is null) { return authErr!; }
        if (!session.ActiveTenantId.HasValue) { return ServiceOutcome.Fail( 403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var items = await db.SafeguardedMessages.AsNoTracking()
            .Where(m => m.SenderUserId == session.UserId || m.RecipientUserId == session.UserId)
            .OrderByDescending(m => m.SentAtUtc)
            .Take(100)
            .ToListAsync(ct);
        return ServiceOutcome.Ok(items);
    }



    public async Task<ServiceOutcome> SendSafeguardedMessageAsync(SendSafeguardedMessageRequest req, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);

        if (authErr is not null || session is null) { return authErr!; }
        if (!session.ActiveTenantId.HasValue) { return ServiceOutcome.Fail( 403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }

        Guid tenantId = session.ActiveTenantId.Value;
        bool isAdminOrStaff = authz.HasPermission(PermissionCodes.StudentsRead) || authz.HasPermission(PermissionCodes.AcademicsManage);
        bool isLinkedGuardian = req.StudentContextId.HasValue
            && await guardianChecker.CanUserAccessStudentAsync(tenantId, session.UserId, req.StudentContextId.Value, ct);
        bool hasVerifiedAssignment = authz.HasPermission(PermissionCodes.StudentsRead)
            || await teacherChecker.IsUserAssignedAsTeacherAsync(tenantId, session.UserId, null, null, ct);

        var eval = SafeguardingPolicyEngine.Evaluate(isAdminOrStaff, isLinkedGuardian, req.RecipientIsStudent, hasVerifiedAssignment, req.Body);
        if (!eval.Allowed)
        {
            await audit.RecordAsync(tenantId, session.ActiveBranchId, session.UserId, "user", "comms.message_blocked_safeguarding",
                "safeguarded_message", req.RecipientUserId.ToString("D"), "denied", eval.BlockReason, correlationId, null, cancellationToken: ct);
            return ServiceOutcome.Fail( 403, "SAFEGUARDING_BLOCKED", "Blocked by safeguarding policy", eval.BlockReason!);
        }

        string primaryRole = session.Roles.FirstOrDefault() ?? "User";
        var msg = new SafeguardedMessage
        {
            TenantId = tenantId,
            SenderUserId = session.UserId,
            SenderRole = primaryRole,
            RecipientUserId = req.RecipientUserId,
            StudentContextId = req.StudentContextId,
            Subject = req.Subject.Trim(),
            Body = req.Body.Trim(),
            IsFlagged = eval.IsFlagged,
            FlagReason = eval.FlagReason,
            SentAtUtc = clock.UtcNow
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.SafeguardedMessages.Add(msg);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        if (req.RecipientIsStudent || req.StudentContextId.HasValue || eval.IsFlagged)
        {
            await audit.RecordAsync(tenantId, session.ActiveBranchId, session.UserId, "user", "comms.safeguarded_message_sent",
                "safeguarded_message", msg.Id.ToString("D"), eval.IsFlagged ? "flagged" : "succeeded", eval.FlagReason, correlationId, null, cancellationToken: ct);
        }

        return ServiceOutcome.Created($"/api/v1/communications/messages/{msg.Id}", msg);
    }



    public async Task<ServiceOutcome> RegisterPushDeviceAsync(RegisterPushDeviceRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);

        if (authErr is not null || session is null) { return authErr!; }
        if (!session.ActiveTenantId.HasValue) { return ServiceOutcome.Fail( 403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }

        string token = req.DeviceToken.Trim();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var existing = await db.PushDeviceTokens.FirstOrDefaultAsync(t => t.UserId == session.UserId && t.DeviceToken == token, ct);
        if (existing is null)
        {
            existing = new PushDeviceToken
            {
                TenantId = session.ActiveTenantId.Value, UserId = session.UserId,
                Platform = req.Platform.Trim().ToLowerInvariant(), DeviceToken = token,
                IsActive = true, RegisteredAtUtc = clock.UtcNow
            };
            db.PushDeviceTokens.Add(existing);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        return ServiceOutcome.Ok(existing);
    }



    public async Task<ServiceOutcome> GetParentChildSummaryAsync(Guid studentId, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.PortalChildRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        var outcome = await portalData.GetParentChildSummaryAsync(session.ActiveTenantId!.Value, session.ActiveBranchId, session.UserId, studentId, correlationId, ct);
        return outcome.StatusCode == 200 ? ServiceOutcome.Ok(outcome.Payload) : ServiceOutcome.Fail( outcome.StatusCode, outcome.ErrorCode!, outcome.Title!, outcome.Detail!);
    }



    public async Task<ServiceOutcome> GetStudentSelfPortalAsync(CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.PortalSelfRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        await using var ctx = await db.Database.BeginTransactionAsync(ct);
        var notices = await db.Notices.AsNoTracking().Where(n => n.AudienceScope == "All" || n.AudienceScope == "Students").OrderByDescending(n => n.PublishedAtUtc).Take(10).ToListAsync(ct);
        var outcome = await portalData.GetStudentSelfPortalAsync(session.UserId, notices, ct);
        return outcome.StatusCode == 200 ? ServiceOutcome.Ok(outcome.Payload) : ServiceOutcome.Fail( outcome.StatusCode, outcome.ErrorCode!, outcome.Title!, outcome.Detail!);
    }



    public async Task<ServiceOutcome> GetTeacherSelfPortalAsync(CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AttendanceMark, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        var outcome = await portalData.GetTeacherSelfPortalAsync(session.UserId, ct);
        return outcome.StatusCode == 200 ? ServiceOutcome.Ok(outcome.Payload) : ServiceOutcome.Fail( outcome.StatusCode, outcome.ErrorCode!, outcome.Title!, outcome.Detail!);
    }



}

