namespace EduCare.Modules.Communications.Domain;

public sealed class Announcement
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid? BranchId { get; set; }
    public string TargetScopeType { get; set; } = "tenant"; // tenant, branch, role, section, batch, users
    public string? TargetScopeIdsJson { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string ChannelsJson { get; set; } = "[\"InApp\"]";
    public string Category { get; set; } = "Announcements";
    public string Priority { get; set; } = "Normal";
    public Guid? AttachmentFileId { get; set; }
    public string Status { get; set; } = "draft"; // draft, scheduled, sent, cancelled
    public int EstimatedRecipients { get; set; }
    public int EstimatedCredits { get; set; }
    public DateTimeOffset? ScheduledAtUtc { get; set; }
    public DateTimeOffset? SentAtUtc { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
}

public sealed class NotificationTemplateVersion
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid TemplateId { get; set; }
    public int Version { get; set; }
    public string? SubjectTemplate { get; set; }
    public string BodyTemplate { get; set; } = string.Empty;
    public string? ProviderTemplateId { get; set; }
    public Guid ChangedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class UserNotificationPreference
{
    public Guid TenantId { get; set; }
    public Guid UserId { get; set; }
    public string Category { get; set; } = "Announcements";
    public bool InAppEnabled { get; set; } = true;
    public bool EmailEnabled { get; set; } = true;
    public bool SmsEnabled { get; set; } = true;
    public bool WhatsAppEnabled { get; set; } = true;
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class TenantMessageUsage
{
    public Guid TenantId { get; init; }
    public int CreditBalance { get; set; }
    public int SmsUsed { get; set; }
    public int WhatsAppUsed { get; set; }
    public int EmailSent { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class NotificationCreditTransaction
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string TxType { get; set; } = "debit"; // top_up, debit, refund, adjustment
    public string? Channel { get; set; }
    public int Amount { get; set; }
    public int BalanceAfter { get; set; }
    public string ReferenceId { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public Guid? PerformedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class NotificationDispatchJob
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string EventKey { get; set; } = string.Empty;
    public string Category { get; set; } = "System";
    public Guid? AnnouncementId { get; set; }
    public Guid? NotificationId { get; set; }
    public Guid RecipientUserId { get; set; }
    public string Channel { get; set; } = "Email";
    public string DestinationAddress { get; set; } = string.Empty;
    public string DestinationMasked { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string Locale { get; set; } = "en";
    public string? ProviderTemplateId { get; set; }
    public string? TemplateParametersJson { get; set; }
    public string Status { get; set; } = "queued"; // queued, processing, sent, failed, dead_letter, opted_out
    public int AttemptCount { get; set; }
    public DateTimeOffset NextAttemptAtUtc { get; set; }
    public string? LastError { get; set; }
    public string? CreditReferenceId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
}

public sealed class NotificationIdempotencyRecord
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string EventKey { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class NotificationProviderWebhookLog
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string ProviderName { get; set; } = string.Empty;
    public string ProviderEventId { get; set; } = string.Empty;
    public string? ProviderMessageId { get; set; }
    public string StatusReported { get; set; } = string.Empty;
    public bool SignatureValid { get; set; }
    public string PayloadSha256 { get; set; } = string.Empty;
    public DateTimeOffset ReceivedAtUtc { get; set; }
}

public sealed class NotificationDeadLetter
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid JobId { get; set; }
    public string EventKey { get; set; } = string.Empty;
    public string Channel { get; set; } = string.Empty;
    public Guid RecipientUserId { get; set; }
    public string DestinationMasked { get; set; } = string.Empty;
    public int AttemptCount { get; set; }
    public string ErrorSummary { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? ResolvedAtUtc { get; set; }
    public Guid? ResolvedByUserId { get; set; }
}
