using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Abstractions.Ports;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Domain.Exceptions;
using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Communications.Contracts;
using EduCare.Modules.Communications.Domain;
using EduCare.Modules.Communications.Persistence;
using EduCare.Modules.Notification.Models;
using EduCare.Modules.Notification.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace EduCare.Modules.Notification.Services;

public sealed class NotificationEnterpriseService(
    IAuthorizationPolicyContext authz,
    CommunicationsDbContext db,
    IClock clock,
    IAuditEventRecorder audit,
    IRecipientDirectoryPort recipientPort,
    MessageCreditService creditService,
    NotificationRealtimePublisher realtime,
    IPlatformTenantPort platformPort,
    IEntitlementResolver entitlements,
    ScopedTenantContext tenantContext,
    IConfiguration configuration)
{
    private static readonly JsonSerializerOptions WebhookJsonOptions = new() { PropertyNameCaseInsensitive = true };

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException?.GetType().GetProperty("SqlState")?.GetValue(ex.InnerException) as string == "23505";

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckAuthenticated(IAuthorizationPolicyContext ctx)
    {
        var session = ctx.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA required", "Enroll MFA before accessing notifications.")); }
        if (!session.ActiveTenantId.HasValue) { return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active tenant.")); }
        return (session, null);
    }

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckPermission(IAuthorizationPolicyContext ctx, string permissionCode)
    {
        var (session, err) = CheckAuthenticated(ctx);
        if (err is not null || session is null) { return (null, err); }
        if (!ctx.HasPermission(permissionCode)) { return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'.")); }
        return (session, null);
    }

    // ─── NOTIFICATION CENTER ────────────────────────────────────────────────

    public async Task<ServiceOutcome> ListNotificationsAsync(string? category, bool unreadOnly, int page, int pageSize, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        int take = Math.Clamp(pageSize, 1, 100);
        int skip = Math.Max(0, page - 1) * take;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var query = db.InAppNotifications.AsNoTracking().Where(n => n.RecipientUserId == session.UserId);
        if (unreadOnly) { query = query.Where(n => !n.IsRead); }
        if (!string.IsNullOrWhiteSpace(category) && !string.Equals(category, "All", StringComparison.OrdinalIgnoreCase))
        {
            string cat = category.Trim();
            query = query.Where(n => EF.Functions.ILike(n.Category, cat));
        }

        int total = await query.CountAsync(ct);
        int unreadCount = await db.InAppNotifications.AsNoTracking().CountAsync(n => n.RecipientUserId == session.UserId && !n.IsRead, ct);
        var items = await query.OrderByDescending(n => n.CreatedAtUtc).Skip(skip).Take(take).ToListAsync(ct);
        return ServiceOutcome.Ok(new { page = Math.Max(1, page), pageSize = take, total, unreadCount, items });
    }

    public async Task<ServiceOutcome> GetUnreadCountAsync(CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        int unreadCount = await db.InAppNotifications.AsNoTracking().CountAsync(n => n.RecipientUserId == session.UserId && !n.IsRead, ct);
        return ServiceOutcome.Ok(new { unreadCount });
    }

    public async Task<ServiceOutcome> MarkReadAsync(Guid id, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var item = await db.InAppNotifications.FirstOrDefaultAsync(n => n.Id == id && n.RecipientUserId == session.UserId, ct);
        if (item is null) { return ServiceOutcome.Fail(404, "NOTIFICATION_NOT_FOUND", "Not found", "Notification not found."); }
        if (!item.IsRead)
        {
            item.IsRead = true;
            item.ReadAtUtc = clock.UtcNow;
            item.UpdatedAtUtc = item.ReadAtUtc;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        int unreadCount = await db.InAppNotifications.AsNoTracking().CountAsync(n => n.RecipientUserId == session.UserId && !n.IsRead, ct);
        await realtime.UnreadCountUpdatedAsync(tenantId, session.UserId, unreadCount, ct);
        return ServiceOutcome.Ok(new { item, unreadCount });
    }

    public async Task<ServiceOutcome> MarkAllReadAsync(CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        int updated = await db.InAppNotifications
            .Where(n => n.RecipientUserId == session.UserId && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true).SetProperty(n => n.ReadAtUtc, now).SetProperty(n => n.UpdatedAtUtc, now), ct);
        await tx.CommitAsync(ct);
        await realtime.UnreadCountUpdatedAsync(tenantId, session.UserId, 0, ct);
        return ServiceOutcome.Ok(new { markedRead = updated, unreadCount = 0 });
    }

    // ─── ANNOUNCEMENTS ──────────────────────────────────────────────────────

    public async Task<ServiceOutcome> ListAnnouncementsAsync(string? status, CancellationToken ct)
    {
        var (_, err) = CheckAuthenticated(authz);
        if (err is not null) { return err; }
        bool isManager = authz.HasPermission(PermissionCodes.CommsNoticesPublish);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var query = db.Announcements.AsNoTracking().AsQueryable();
        if (!isManager) { query = query.Where(a => a.Status == "sent"); }
        else if (!string.IsNullOrWhiteSpace(status))
        {
            string st = status.Trim().ToLowerInvariant();
            query = query.Where(a => a.Status == st);
        }

        return ServiceOutcome.Ok(await query.OrderByDescending(a => a.CreatedAtUtc).Take(100).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateAnnouncementAsync(CreateAnnouncementRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CommsNoticesPublish);
        if (err is not null || session is null) { return err!; }
        if (!NotificationDomainRules.IsValidScopeType(req.TargetScopeType))
        {
            return ServiceOutcome.Fail(400, "INVALID_RECIPIENT_SCOPE", "Invalid scope", "Target scope must be tenant, branch, role, section, batch, or users.");
        }
        if (req.BranchId.HasValue && !authz.HasBranchAccess(req.BranchId.Value))
        {
            return ServiceOutcome.Fail(403, "TENANT_ACCESS_DENIED", "Branch denied", "You do not have access to the selected branch.");
        }
        if (req.Channels is null || req.Channels.Count == 0)
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Channel required", "Select at least one delivery channel.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        var recipients = await recipientPort.ResolveAudienceAsync(tenantId, req.BranchId ?? session.ActiveBranchId, req.TargetScopeType, req.TargetScopeIds ?? [], ct);
        int estimatedCredits = NotificationDomainRules.ComputeEstimatedCredits(recipients.Count, req.Channels);
        DateTimeOffset now = clock.UtcNow;

        var announcement = new Announcement
        {
            TenantId = tenantId,
            BranchId = req.BranchId ?? session.ActiveBranchId,
            TargetScopeType = req.TargetScopeType.Trim().ToLowerInvariant(),
            TargetScopeIdsJson = req.TargetScopeIds is null ? null : JsonSerializer.Serialize(req.TargetScopeIds),
            Title = req.Title.Trim(),
            Body = req.Body.Trim(),
            ChannelsJson = JsonSerializer.Serialize(req.Channels.Distinct().Select(c => c.ToString())),
            Category = NotificationDomainRules.NormalizeCategory(req.Category),
            Priority = string.IsNullOrWhiteSpace(req.Priority) ? "Normal" : req.Priority.Trim(),
            AttachmentFileId = req.AttachmentFileId,
            Status = req.ScheduledAtUtc.HasValue && req.ScheduledAtUtc.Value > now ? "scheduled" : "draft",
            EstimatedRecipients = recipients.Count,
            EstimatedCredits = estimatedCredits,
            ScheduledAtUtc = req.ScheduledAtUtc?.ToUniversalTime(),
            CreatedByUserId = session.UserId,
            CreatedAtUtc = now
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Announcements.Add(announcement);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/announcements/{announcement.Id}", announcement);
    }

    public async Task<ServiceOutcome> UpdateAnnouncementAsync(Guid id, UpdateAnnouncementRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CommsNoticesPublish);
        if (err is not null || session is null) { return err!; }
        if (!NotificationDomainRules.IsValidScopeType(req.TargetScopeType))
        {
            return ServiceOutcome.Fail(400, "INVALID_RECIPIENT_SCOPE", "Invalid scope", "Unsupported target scope.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var ann = await db.Announcements.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (ann is null) { return ServiceOutcome.Fail(404, "ANNOUNCEMENT_NOT_FOUND", "Not found", "Announcement not found."); }
        if (ann.Status == "sent") { return ServiceOutcome.Fail(409, "ANNOUNCEMENT_ALREADY_SENT", "Already sent", "Sent announcements cannot be modified."); }

        var recipients = await recipientPort.ResolveAudienceAsync(tenantId, ann.BranchId, req.TargetScopeType, req.TargetScopeIds ?? [], ct);
        ann.Title = req.Title.Trim();
        ann.Body = req.Body.Trim();
        ann.TargetScopeType = req.TargetScopeType.Trim().ToLowerInvariant();
        ann.TargetScopeIdsJson = req.TargetScopeIds is null ? null : JsonSerializer.Serialize(req.TargetScopeIds);
        ann.ChannelsJson = JsonSerializer.Serialize(req.Channels.Distinct().Select(c => c.ToString()));
        ann.Category = NotificationDomainRules.NormalizeCategory(req.Category);
        ann.Priority = string.IsNullOrWhiteSpace(req.Priority) ? "Normal" : req.Priority.Trim();
        ann.AttachmentFileId = req.AttachmentFileId;
        ann.ScheduledAtUtc = req.ScheduledAtUtc?.ToUniversalTime();
        ann.Status = ann.ScheduledAtUtc.HasValue && ann.ScheduledAtUtc.Value > clock.UtcNow ? "scheduled" : "draft";
        ann.EstimatedRecipients = recipients.Count;
        ann.EstimatedCredits = NotificationDomainRules.ComputeEstimatedCredits(recipients.Count, req.Channels);
        ann.UpdatedAtUtc = clock.UtcNow;

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(ann);
    }

    public async Task<ServiceOutcome> SendAnnouncementAsync(Guid id, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CommsNoticesPublish);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var ann = await db.Announcements.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (ann is null) { return ServiceOutcome.Fail(404, "ANNOUNCEMENT_NOT_FOUND", "Not found", "Announcement not found."); }
        if (ann.Status == "sent") { return ServiceOutcome.Fail(409, "ANNOUNCEMENT_ALREADY_SENT", "Already sent", "This announcement has already been dispatched."); }
        if (ann.Status == "cancelled") { return ServiceOutcome.Fail(409, "INVALID_TRANSITION", "Cancelled", "Cancelled announcements cannot be sent."); }

        var channels = (JsonSerializer.Deserialize<List<string>>(ann.ChannelsJson) ?? ["InApp"])
            .Select(c => Enum.TryParse<NotificationChannel>(c, true, out var parsed) ? parsed : NotificationChannel.InApp)
            .Distinct()
            .ToList();
        var scopeIds = string.IsNullOrWhiteSpace(ann.TargetScopeIdsJson)
            ? []
            : JsonSerializer.Deserialize<List<string>>(ann.TargetScopeIdsJson) ?? [];

        var recipients = await recipientPort.ResolveAudienceAsync(tenantId, ann.BranchId, ann.TargetScopeType, scopeIds, ct);
        int estimatedCredits = NotificationDomainRules.ComputeEstimatedCredits(recipients.Count, channels);

        if (estimatedCredits > 0)
        {
            var usage = await creditService.GetOrCreateUsageAsync(tenantId, ct);
            if (usage.CreditBalance < estimatedCredits)
            {
                return ServiceOutcome.Fail(403, "INSUFFICIENT_MESSAGE_CREDITS", "Insufficient credits",
                    $"Announcement requires approximately {estimatedCredits} SMS/WhatsApp credit(s), but only {usage.CreditBalance} remain.");
            }
        }

        var (queuedInApp, queuedExternal) = await EnqueueAnnouncementFanOutAsync(tenantId, ann, channels, recipients, session.UserId, ct);
        ann.Status = "sent";
        ann.SentAtUtc = clock.UtcNow;
        ann.EstimatedRecipients = recipients.Count;
        ann.EstimatedCredits = estimatedCredits;
        ann.UpdatedAtUtc = ann.SentAtUtc;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await realtime.AnnouncementPublishedAsync(tenantId, ann.BranchId, new { ann.Id, ann.Title, ann.Category, ann.Priority, ann.SentAtUtc }, ct);
        await audit.RecordAsync(tenantId, ann.BranchId, session.UserId, "user", "comms.announcement_sent", "announcement", ann.Id.ToString("D"), "succeeded", $"inApp={queuedInApp},external={queuedExternal}", correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(new { announcement = ann, recipients = recipients.Count, queuedInApp, queuedExternal });
    }

    public async Task<ServiceOutcome> CancelAnnouncementAsync(Guid id, CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.CommsNoticesPublish);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var ann = await db.Announcements.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (ann is null) { return ServiceOutcome.Fail(404, "ANNOUNCEMENT_NOT_FOUND", "Not found", "Announcement not found."); }
        if (ann.Status == "sent") { return ServiceOutcome.Fail(409, "ANNOUNCEMENT_ALREADY_SENT", "Already sent", "Sent announcements cannot be cancelled."); }
        ann.Status = "cancelled";
        ann.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(ann);
    }

    public async Task<(int InApp, int External)> EnqueueAnnouncementFanOutAsync(
        Guid tenantId,
        Announcement ann,
        IReadOnlyList<NotificationChannel> channels,
        IReadOnlyList<RecipientContactPortDto> recipients,
        Guid actorUserId,
        CancellationToken ct)
    {
        DateTimeOffset now = clock.UtcNow;
        var userIds = recipients.Select(r => r.UserId).ToList();
        var prefs = await db.UserNotificationPreferences.AsNoTracking()
            .Where(p => userIds.Contains(p.UserId) && p.Category == ann.Category)
            .ToDictionaryAsync(p => p.UserId, ct);

        int inAppCount = 0;
        int externalCount = 0;

        foreach (var r in recipients)
        {
            prefs.TryGetValue(r.UserId, out var pref);
            Guid? notificationId = null;

            foreach (var ch in channels)
            {
                bool enabled = ch switch
                {
                    NotificationChannel.InApp => pref?.InAppEnabled ?? true,
                    NotificationChannel.Email => pref?.EmailEnabled ?? true,
                    NotificationChannel.Sms => pref?.SmsEnabled ?? true,
                    NotificationChannel.WhatsApp => pref?.WhatsAppEnabled ?? true,
                    _ => true
                };

                string idemKey = NotificationDomainRules.BuildEventIdempotencyKey("announcement", ann.Id.ToString("D"), r.UserId, ch);
                bool exists = await db.NotificationIdempotencyRecords.AnyAsync(i => i.IdempotencyKey == idemKey, ct);
                if (exists) { continue; }

                db.NotificationIdempotencyRecords.Add(new NotificationIdempotencyRecord
                {
                    TenantId = tenantId,
                    IdempotencyKey = idemKey,
                    EventKey = "announcement",
                    CreatedAtUtc = now
                });

                if (!enabled)
                {
                    db.NotificationDeliveries.Add(new NotificationDelivery
                    {
                        TenantId = tenantId,
                        AnnouncementId = ann.Id,
                        RecipientUserId = r.UserId,
                        Channel = ch,
                        Category = ann.Category,
                        RecipientAddress = "opted-out",
                        DestinationMasked = "opted-out",
                        Locale = r.PreferredLocale,
                        Status = DeliveryStatus.SkippedOptOut,
                        AttemptCount = 0,
                        CreatedAtUtc = now
                    });
                    continue;
                }

                if (ch == NotificationChannel.InApp)
                {
                    var n = new InAppNotification
                    {
                        TenantId = tenantId,
                        RecipientUserId = r.UserId,
                        Category = ann.Category,
                        Title = ann.Title,
                        Body = ann.Body,
                        Priority = ann.Priority,
                        ActionUrl = "/communications",
                        CreatedAtUtc = now,
                        CreatedByUserId = actorUserId
                    };
                    db.InAppNotifications.Add(n);
                    notificationId = n.Id;
                    inAppCount++;
                    continue;
                }

                string? dest = ch == NotificationChannel.Email ? r.Email : r.Phone;
                if (string.IsNullOrWhiteSpace(dest)) { continue; }

                db.NotificationDispatchJobs.Add(new NotificationDispatchJob
                {
                    TenantId = tenantId,
                    IdempotencyKey = idemKey,
                    EventKey = "announcement",
                    Category = ann.Category,
                    AnnouncementId = ann.Id,
                    NotificationId = notificationId,
                    RecipientUserId = r.UserId,
                    Channel = ch.ToString(),
                    DestinationAddress = dest.Trim(),
                    DestinationMasked = NotificationDomainRules.MaskDestination(ch, dest),
                    Subject = ann.Title,
                    Body = ann.Body,
                    Locale = r.PreferredLocale,
                    Status = "queued",
                    AttemptCount = 0,
                    NextAttemptAtUtc = now,
                    CreditReferenceId = $"ann:{ann.Id:N}:{r.UserId:N}:{ch}",
                    CreatedAtUtc = now
                });
                externalCount++;
            }
        }

        return (inAppCount, externalCount);
    }

    // ─── TEMPLATES & VERSIONS ───────────────────────────────────────────────

    public async Task<ServiceOutcome> ListTemplatesAsync(string? eventKey, string? locale, CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.TenantSettingsRead);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var query = db.NotificationTemplates.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(eventKey))
        {
            string ek = eventKey.Trim();
            query = query.Where(t => EF.Functions.ILike(t.EventKey, $"%{ek}%") || EF.Functions.ILike(t.Code, $"%{ek}%"));
        }
        if (!string.IsNullOrWhiteSpace(locale))
        {
            string loc = locale.Trim().ToLowerInvariant();
            query = query.Where(t => t.Locale == loc);
        }
        return ServiceOutcome.Ok(await query.OrderBy(t => t.EventKey).ThenBy(t => t.Channel).ThenBy(t => t.Locale).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateTemplateAsync(UpsertTemplateEnterpriseRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.TenantSettingsWrite);
        if (err is not null || session is null) { return err!; }
        if (req.Channel is NotificationChannel.Sms or NotificationChannel.WhatsApp && string.IsNullOrWhiteSpace(req.ProviderTemplateId))
        {
            return ServiceOutcome.Fail(400, "MISSING_PROVIDER_TEMPLATE_ID", "Template ID required", "SMS and WhatsApp templates require an approved provider template ID.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        var tpl = new NotificationTemplate
        {
            TenantId = tenantId,
            Code = req.Code.Trim().ToUpperInvariant(),
            EventKey = string.IsNullOrWhiteSpace(req.EventKey) ? req.Code.Trim().ToUpperInvariant() : req.EventKey.Trim(),
            Channel = req.Channel,
            Locale = string.IsNullOrWhiteSpace(req.Locale) ? "en" : req.Locale.Trim().ToLowerInvariant(),
            SubjectTemplate = req.SubjectTemplate?.Trim(),
            BodyTemplate = req.BodyTemplate,
            ProviderTemplateId = req.ProviderTemplateId?.Trim(),
            Version = 1,
            IsActive = req.IsActive,
            CreatedByUserId = session.UserId,
            CreatedAtUtc = now
        };
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            db.NotificationTemplates.Add(tpl);
            db.NotificationTemplateVersions.Add(new NotificationTemplateVersion
            {
                TenantId = tenantId, TemplateId = tpl.Id, Version = 1,
                SubjectTemplate = tpl.SubjectTemplate, BodyTemplate = tpl.BodyTemplate,
                ProviderTemplateId = tpl.ProviderTemplateId, ChangedByUserId = session.UserId, CreatedAtUtc = now
            });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ServiceOutcome.Created($"/api/v1/notifications/templates/{tpl.Id}", tpl);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_TEMPLATE", "Duplicate template", "A template with that code, channel, and locale already exists.");
        }
    }

    public async Task<ServiceOutcome> UpdateTemplateAsync(Guid id, UpsertTemplateEnterpriseRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.TenantSettingsWrite);
        if (err is not null || session is null) { return err!; }
        if (req.Channel is NotificationChannel.Sms or NotificationChannel.WhatsApp && string.IsNullOrWhiteSpace(req.ProviderTemplateId))
        {
            return ServiceOutcome.Fail(400, "MISSING_PROVIDER_TEMPLATE_ID", "Template ID required", "SMS and WhatsApp templates require an approved provider template ID.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var tpl = await db.NotificationTemplates.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (tpl is null) { return ServiceOutcome.Fail(404, "TEMPLATE_NOT_FOUND", "Not found", "Template not found."); }

        DateTimeOffset now = clock.UtcNow;
        tpl.EventKey = string.IsNullOrWhiteSpace(req.EventKey) ? tpl.EventKey : req.EventKey.Trim();
        tpl.SubjectTemplate = req.SubjectTemplate?.Trim();
        tpl.BodyTemplate = req.BodyTemplate;
        tpl.ProviderTemplateId = req.ProviderTemplateId?.Trim();
        tpl.IsActive = req.IsActive;
        tpl.Version++;
        tpl.UpdatedAtUtc = now;

        db.NotificationTemplateVersions.Add(new NotificationTemplateVersion
        {
            TenantId = tpl.TenantId, TemplateId = tpl.Id, Version = tpl.Version,
            SubjectTemplate = tpl.SubjectTemplate, BodyTemplate = tpl.BodyTemplate,
            ProviderTemplateId = tpl.ProviderTemplateId, ChangedByUserId = session.UserId, CreatedAtUtc = now
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(tpl);
    }

    public async Task<ServiceOutcome> PreviewTemplateAsync(Guid id, IReadOnlyDictionary<string, string>? sampleVariables, CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.TenantSettingsRead);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var tpl = await db.NotificationTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, ct);
        if (tpl is null) { return ServiceOutcome.Fail(404, "TEMPLATE_NOT_FOUND", "Not found", "Template not found."); }

        var placeholders = NotificationDomainRules.ExtractPlaceholders($"{tpl.SubjectTemplate} {tpl.BodyTemplate}");
        var vars = sampleVariables is { Count: > 0 }
            ? sampleVariables
            : placeholders.ToDictionary(p => p, p => $"[{p}]");

        try
        {
            string renderedBody = NotificationDomainRules.RenderSafe(tpl.BodyTemplate, vars, tpl.Channel);
            string? renderedSubject = string.IsNullOrWhiteSpace(tpl.SubjectTemplate)
                ? null
                : NotificationDomainRules.RenderSafe(tpl.SubjectTemplate, vars, tpl.Channel);
            return ServiceOutcome.Ok(new { tpl.Id, tpl.Channel, tpl.Locale, placeholders, renderedSubject, renderedBody });
        }
        catch (DomainException ex)
        {
            return ServiceOutcome.Fail(400, ex.ErrorCode, "Preview error", ex.Message);
        }
    }

    // ─── PREFERENCES MATRIX ─────────────────────────────────────────────────

    public async Task<ServiceOutcome> GetPreferencesMatrixAsync(CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var stored = await db.UserNotificationPreferences.AsNoTracking()
            .Where(p => p.UserId == session.UserId)
            .ToDictionaryAsync(p => p.Category, StringComparer.OrdinalIgnoreCase, ct);

        string[] categories = ["Attendance", "Fees", "Exams", "LMS", "HR", "Announcements", "System"];
        return ServiceOutcome.Ok(categories.Select(c =>
        {
            stored.TryGetValue(c, out var p);
            return new
            {
                category = c,
                inAppEnabled = p?.InAppEnabled ?? true,
                emailEnabled = p?.EmailEnabled ?? true,
                smsEnabled = p?.SmsEnabled ?? true,
                whatsAppEnabled = p?.WhatsAppEnabled ?? true
            };
        }));
    }

    public async Task<ServiceOutcome> UpsertPreferencesMatrixAsync(UpdatePreferencesMatrixRequest req, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        foreach (var row in req.Rows ?? [])
        {
            string cat = NotificationDomainRules.NormalizeCategory(row.Category);
            var existing = await db.UserNotificationPreferences.FirstOrDefaultAsync(p => p.UserId == session.UserId && p.Category == cat, ct);
            if (existing is null)
            {
                db.UserNotificationPreferences.Add(new UserNotificationPreference
                {
                    TenantId = tenantId, UserId = session.UserId, Category = cat,
                    InAppEnabled = row.InAppEnabled, EmailEnabled = row.EmailEnabled,
                    SmsEnabled = row.SmsEnabled, WhatsAppEnabled = row.WhatsAppEnabled, UpdatedAtUtc = now
                });
            }
            else
            {
                existing.InAppEnabled = row.InAppEnabled;
                existing.EmailEnabled = row.EmailEnabled;
                existing.SmsEnabled = row.SmsEnabled;
                existing.WhatsAppEnabled = row.WhatsAppEnabled;
                existing.UpdatedAtUtc = now;
            }
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetPreferencesMatrixAsync(ct);
    }

    // ─── DELIVERY LOGS & DEAD LETTERS ───────────────────────────────────────

    public async Task<ServiceOutcome> ListDeliveryLogsAsync(string? channel, string? status, string? search, int page, int pageSize, CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.AuditRead);
        if (err is not null) { return err; }
        int take = Math.Clamp(pageSize, 1, 100);
        int skip = Math.Max(0, page - 1) * take;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var query = db.NotificationDeliveries.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(channel) && Enum.TryParse<NotificationChannel>(channel, true, out var ch))
        {
            query = query.Where(d => d.Channel == ch);
        }
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<DeliveryStatus>(status, true, out var st))
        {
            query = query.Where(d => d.Status == st);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            string pattern = $"%{search.Trim()}%";
            query = query.Where(d => EF.Functions.ILike(d.DestinationMasked, pattern) || EF.Functions.ILike(d.Category, pattern) || (d.ProviderName != null && EF.Functions.ILike(d.ProviderName, pattern)));
        }

        int total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(d => d.CreatedAtUtc).Skip(skip).Take(take).ToListAsync(ct);
        return ServiceOutcome.Ok(new
        {
            page = Math.Max(1, page),
            pageSize = take,
            total,
            items = rows.Select(d => new
            {
                d.Id, d.NotificationId, d.AnnouncementId, d.RecipientUserId,
                channel = d.Channel.ToString(),
                d.Category,
                destinationMasked = string.IsNullOrWhiteSpace(d.DestinationMasked) ? NotificationDomainRules.MaskDestination(d.Channel, d.RecipientAddress) : d.DestinationMasked,
                providerName = d.ProviderName,
                providerMessageId = d.ProviderReference,
                status = d.Status.ToString(),
                attemptCount = Math.Max(d.AttemptCount, (short)d.RetryCount),
                errorMessage = d.LastError,
                d.SentAtUtc, d.DeliveredAtUtc, d.CreatedAtUtc
            })
        });
    }

    public async Task<ServiceOutcome> ListDeadLettersAsync(CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.AuditRead);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.NotificationDeadLetters.AsNoTracking().OrderByDescending(d => d.CreatedAtUtc).Take(100).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> RetryDeadLetterAsync(Guid id, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CommsNoticesPublish);
        if (err is not null || session is null) { return err!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var dl = await db.NotificationDeadLetters.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (dl is null) { return ServiceOutcome.Fail(404, "DEAD_LETTER_NOT_FOUND", "Not found", "Dead-letter entry not found."); }
        var job = await db.NotificationDispatchJobs.FirstOrDefaultAsync(j => j.Id == dl.JobId, ct);
        if (job is not null)
        {
            job.Status = "queued";
            job.AttemptCount = 0;
            job.NextAttemptAtUtc = clock.UtcNow;
            job.UpdatedAtUtc = clock.UtcNow;
        }
        dl.ResolvedAtUtc = clock.UtcNow;
        dl.ResolvedByUserId = session.UserId;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(new { retried = true, jobId = dl.JobId });
    }

    // ─── MESSAGE CREDITS ────────────────────────────────────────────────────

    public async Task<ServiceOutcome> GetCreditsSummaryAsync(CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        if (!authz.HasPermission(PermissionCodes.CommsNoticesPublish) && !authz.HasPermission(PermissionCodes.SubscriptionRead))
        {
            return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Missing permission to view message credits.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var usage = await creditService.GetOrCreateUsageAsync(tenantId, ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(new
        {
            usage.CreditBalance,
            usage.SmsUsed,
            usage.WhatsAppUsed,
            usage.EmailSent,
            isLowCredit = usage.CreditBalance < 100,
            usage.UpdatedAtUtc
        });
    }

    public async Task<ServiceOutcome> ListCreditTransactionsAsync(CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.CommsNoticesPublish);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.NotificationCreditTransactions.AsNoTracking().OrderByDescending(t => t.CreatedAtUtc).Take(100).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> AdjustCreditsAsync(AdjustMessageCreditsRequest req, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.SubscriptionManage);
        if (err is not null || session is null) { return err!; }
        if (req.Amount == 0 || string.IsNullOrWhiteSpace(req.Reason))
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Invalid adjustment", "Non-zero amount and reason are required.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        string refId = string.IsNullOrWhiteSpace(req.ReferenceId) ? $"adj:{Guid.CreateVersion7():N}" : req.ReferenceId.Trim();
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            int balance = await creditService.AdjustAsync(tenantId, req.Amount, req.TxType.Trim().ToLowerInvariant(), refId, req.Reason.Trim(), session.UserId, ct);
            await tx.CommitAsync(ct);
            await audit.RecordAsync(tenantId, null, session.UserId, "user", "comms.credits_adjusted", "tenant_message_usage", tenantId.ToString("D"), "succeeded", $"delta={req.Amount},balance={balance}", correlationId, null, cancellationToken: ct);
            return ServiceOutcome.Ok(new { creditBalance = balance, referenceId = refId });
        }
        catch (InvalidOperationException)
        {
            return ServiceOutcome.Fail(403, "INSUFFICIENT_MESSAGE_CREDITS", "Insufficient credits", "Adjustment would reduce credit balance below zero.");
        }
    }

    // ─── PROVIDER WEBHOOKS ──────────────────────────────────────────────────

    public async Task<ServiceOutcome> ProcessProviderWebhookAsync(
        string provider,
        string rawBody,
        string? signatureHeader,
        string? timestampHeader,
        string? tenantSlugHeader,
        CancellationToken ct)
    {
        string prov = provider.Trim().ToLowerInvariant();
        string? secret = configuration[$"NotificationWebhooks:{prov}:Secret"] ?? configuration[$"Webhooks:{prov}:Secret"];
        if (string.IsNullOrWhiteSpace(secret))
        {
            throw new ConfigurationMissingException($"NotificationWebhooks:{prov}",
                $"Webhook signing secret for '{prov}' is not configured. Set NotificationWebhooks__{prov}__Secret.");
        }

        DateTimeOffset now = clock.UtcNow;
        if (!NotificationDomainRules.VerifyWebhookSignature(secret, rawBody, signatureHeader, timestampHeader, now))
        {
            return ServiceOutcome.Fail(401, "WEBHOOK_SIGNATURE_INVALID", "Invalid signature", "Webhook signature verification or replay window check failed.");
        }

        ProviderWebhookPayload? payload;
        try { payload = JsonSerializer.Deserialize<ProviderWebhookPayload>(rawBody, WebhookJsonOptions); }
        catch { return ServiceOutcome.Fail(400, "INVALID_PAYLOAD", "Invalid JSON", "Webhook JSON could not be parsed."); }

        string? slug = !string.IsNullOrWhiteSpace(tenantSlugHeader) ? tenantSlugHeader.Trim() : payload?.TenantSlug?.Trim();
        if (string.IsNullOrWhiteSpace(slug) || string.IsNullOrWhiteSpace(payload?.EventId))
        {
            return ServiceOutcome.Fail(400, "INVALID_PAYLOAD", "Missing fields", "Tenant slug and eventId are required.");
        }

        var tenant = await platformPort.ResolveTenantBySlugAsync(slug, ct);
        if (tenant is null) { return ServiceOutcome.Fail(404, "TENANT_NOT_FOUND", "Unknown tenant", "Tenant could not be resolved."); }
        if (!await entitlements.IsEnabledAsync(tenant.Id, EntitlementKeys.CommsPortals, ct))
        {
            return ServiceOutcome.Fail(403, "ENTITLEMENT_REQUIRED", "Disabled", "Communications entitlement is not enabled.");
        }

        tenantContext.SetVerifiedTenant(tenant.Id);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        bool dup = await db.NotificationProviderWebhookLogs.AsNoTracking()
            .AnyAsync(w => w.ProviderName == prov && w.ProviderEventId == payload.EventId, ct);
        if (dup) { return ServiceOutcome.Ok(new { idempotentReplay = true }); }

        db.NotificationProviderWebhookLogs.Add(new NotificationProviderWebhookLog
        {
            TenantId = tenant.Id,
            ProviderName = prov,
            ProviderEventId = payload.EventId.Trim(),
            ProviderMessageId = payload.ProviderMessageId?.Trim(),
            StatusReported = (payload.Status ?? "unknown").Trim().ToLowerInvariant(),
            SignatureValid = true,
            PayloadSha256 = NotificationDomainRules.ComputeSha256Hex(rawBody),
            ReceivedAtUtc = now
        });

        Guid? updatedDeliveryId = null;
        string? newStatusStr = null;
        if (!string.IsNullOrWhiteSpace(payload.ProviderMessageId))
        {
            var delivery = await db.NotificationDeliveries.FirstOrDefaultAsync(d => d.ProviderReference == payload.ProviderMessageId.Trim(), ct);
            if (delivery is not null)
            {
                string st = (payload.Status ?? "").Trim().ToLowerInvariant();
                if (st is "delivered" or "read")
                {
                    delivery.Status = DeliveryStatus.Delivered;
                    delivery.DeliveredAtUtc = now;
                }
                else if (st is "failed" or "undelivered" or "bounced")
                {
                    delivery.Status = DeliveryStatus.Failed;
                    delivery.LastError = payload.ErrorMessage?.Trim();
                }
                delivery.UpdatedAtUtc = now;
                updatedDeliveryId = delivery.Id;
                newStatusStr = delivery.Status.ToString();
            }
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        if (updatedDeliveryId.HasValue && newStatusStr is not null)
        {
            await realtime.DeliveryStatusUpdatedAsync(tenant.Id, updatedDeliveryId.Value, newStatusStr, ct);
        }
        return ServiceOutcome.Ok(new { accepted = true, idempotentReplay = false, deliveryId = updatedDeliveryId });
    }
}
