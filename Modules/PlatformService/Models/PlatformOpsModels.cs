namespace EduCore.Modules.Platform.Models;

// Support tickets & ticket-linked support-access grants
public sealed record CreateSupportTicketRequest(
    Guid? TenantId,
    string Subject,
    string Body,
    string? Category = "Technical",
    string? Priority = "Normal");

public sealed record ReplySupportTicketRequest(
    string Body,
    bool IsInternalNote = false);

public sealed record UpdateSupportTicketRequest(
    string? Status,
    string? Priority,
    Guid? AssignedToUserId);

public sealed record RequestSupportAccessGrantRequest(
    Guid TicketId,
    string Scope,
    string Reason,
    int DurationMinutes = 60);

public sealed record DecideSupportAccessGrantRequest(
    bool Approve,
    string? DecisionReason);

// Platform maintenance notices & service banners
public sealed record CreatePlatformNoticeRequest(
    string Title,
    string Body,
    string Severity,
    bool IsPublished,
    DateTimeOffset? StartsAtUtc,
    DateTimeOffset? EndsAtUtc);

public sealed record UpdatePlatformNoticeRequest(
    string? Title,
    string? Body,
    string? Severity,
    bool? IsPublished,
    DateTimeOffset? StartsAtUtc,
    DateTimeOffset? EndsAtUtc);

// SaaS billing invoices, payments, and maker-checker refunds
public sealed record CreateSaasInvoiceRequest(
    Guid TenantId,
    decimal? TaxRatePercent,
    int DueDays = 14,
    string? Notes = null);

public sealed record RecordSaasPaymentRequest(
    decimal Amount,
    string PaymentReference,
    string? Notes);

public sealed record RequestSaasRefundRequest(
    decimal Amount,
    string Reason,
    bool IsCreditNote = false);

public sealed record DecideSaasRefundRequest(
    bool Approve,
    string? Notes);
