using EduCare.Modules.Communications.Contracts;

namespace EduCare.Modules.Notification.Models;

public sealed record CreateAnnouncementRequest(
    Guid? BranchId,
    string TargetScopeType,
    IReadOnlyList<string>? TargetScopeIds,
    string Title,
    string Body,
    IReadOnlyList<NotificationChannel> Channels,
    string Category = "Announcements",
    string Priority = "Normal",
    Guid? AttachmentFileId = null,
    DateTimeOffset? ScheduledAtUtc = null);

public sealed record UpdateAnnouncementRequest(
    string Title,
    string Body,
    string TargetScopeType,
    IReadOnlyList<string>? TargetScopeIds,
    IReadOnlyList<NotificationChannel> Channels,
    string Category = "Announcements",
    string Priority = "Normal",
    Guid? AttachmentFileId = null,
    DateTimeOffset? ScheduledAtUtc = null);

public sealed record UpsertTemplateEnterpriseRequest(
    string Code,
    string EventKey,
    NotificationChannel Channel,
    string Locale,
    string? SubjectTemplate,
    string BodyTemplate,
    string? ProviderTemplateId = null,
    bool IsActive = true);

public sealed record PreviewTemplateRequest(IReadOnlyDictionary<string, string>? SampleVariables);

public sealed record PreferenceMatrixRowInput(
    string Category,
    bool InAppEnabled,
    bool EmailEnabled,
    bool SmsEnabled,
    bool WhatsAppEnabled);

public sealed record UpdatePreferencesMatrixRequest(IReadOnlyList<PreferenceMatrixRowInput> Rows);

public sealed record AdjustMessageCreditsRequest(int Amount, string Reason, string TxType = "top_up", string? ReferenceId = null);

public sealed record ProviderWebhookPayload(
    string? TenantSlug,
    string? EventId,
    string? ProviderMessageId,
    string? Status,
    string? ErrorMessage);
