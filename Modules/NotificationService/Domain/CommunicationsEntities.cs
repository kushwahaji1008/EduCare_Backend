using System.Net;
using System.Text.RegularExpressions;
using EduCare.BuildingBlocks.Domain.Exceptions;
using EduCare.Modules.Communications.Contracts;

namespace EduCare.Modules.Communications.Domain;

public sealed class NotificationTemplate
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string EventKey { get; set; } = string.Empty;
    public NotificationChannel Channel { get; set; } = NotificationChannel.Email;
    public string Locale { get; set; } = "en";
    public string? SubjectTemplate { get; set; }
    public string BodyTemplate { get; set; } = string.Empty;
    public string? ProviderTemplateId { get; set; }
    public int Version { get; set; } = 1;
    public bool IsActive { get; set; } = true;
    public Guid? CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
}

public sealed class Notice
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid? BranchId { get; set; }
    public string AudienceScope { get; set; } = "All"; // All, Parents, Students, Teachers, Branch
    public string Category { get; set; } = "General";
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public Guid PublishedByUserId { get; set; }
    public DateTimeOffset PublishedAtUtc { get; set; }
    public DateTimeOffset? ExpiresAtUtc { get; set; }
}

public sealed class InAppNotification
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid RecipientUserId { get; set; }
    public Guid? NoticeId { get; set; }
    public string Category { get; set; } = "General";
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string? ActionUrl { get; set; }
    public string Priority { get; set; } = "Normal";
    public bool IsRead { get; set; }
    public DateTimeOffset? ReadAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public Guid? CreatedByUserId { get; set; }
}

public sealed class NotificationDelivery
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid? NotificationId { get; set; }
    public Guid? AnnouncementId { get; set; }
    public Guid? RecipientUserId { get; set; }
    public NotificationChannel Channel { get; set; }
    public string Category { get; set; } = "General";
    public string RecipientAddress { get; set; } = string.Empty;
    public string DestinationMasked { get; set; } = string.Empty;
    public string? TemplateCode { get; set; }
    public string Locale { get; set; } = "en";
    public DeliveryStatus Status { get; set; } = DeliveryStatus.Queued;
    public string? ProviderName { get; set; }
    public string? ProviderReference { get; set; }
    public int RetryCount { get; set; }
    public short AttemptCount { get; set; } = 1;
    public string? LastError { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public DateTimeOffset? SentAtUtc { get; set; }
    public DateTimeOffset? DeliveredAtUtc { get; set; }
}

public sealed class NotificationPreference
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid UserId { get; set; }
    public NotificationChannel Channel { get; set; }
    public string Category { get; set; } = "General";
    public bool IsOptedOut { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class SafeguardedMessage
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid SenderUserId { get; set; }
    public string SenderRole { get; set; } = string.Empty;
    public Guid RecipientUserId { get; set; }
    public Guid? StudentContextId { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public bool IsFlagged { get; set; }
    public string? FlagReason { get; set; }
    public DateTimeOffset SentAtUtc { get; set; }
}

public sealed class PushDeviceToken
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid UserId { get; set; }
    public string Platform { get; set; } = "web"; // web, android, ios
    public string DeviceToken { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset RegisteredAtUtc { get; set; }
}

// --- Pure Domain Engines (Zero IO, Unit-Tested) ---
public sealed record SafeguardingEvaluation(bool Allowed, string? BlockReason, bool IsFlagged, string? FlagReason);

public static partial class TemplateRenderer
{
    [GeneratedRegex(@"\{\{\s*([a-zA-Z0-9_]+)\s*\}\}", RegexOptions.Compiled)]
    private static partial Regex PlaceholderRegex();

    public static string Render(string template, IReadOnlyDictionary<string, string> variables, NotificationChannel channel)
    {
        return PlaceholderRegex().Replace(template, match =>
        {
            string key = match.Groups[1].Value;
            if (!variables.TryGetValue(key, out string? value))
            {
                throw new DomainException("TEMPLATE_VARIABLE_MISSING", $"Missing required template variable '{key}'.");
            }

            return channel == NotificationChannel.Email
                ? WebUtility.HtmlEncode(value)
                : value.Replace("\r", " ", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);
        });
    }
}

public static partial class SafeguardingPolicyEngine
{
    [GeneratedRegex(@"(https?://\S+|\b\d{10,13}\b)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex ExternalContactPattern();

    /// <summary>
    /// Enforces safeguarding policy for student-context messaging (SEC-CHILD-002).
    /// Blocks unverified adult-to-student direct messaging and flags external URLs/phone numbers for review.
    /// </summary>
    public static SafeguardingEvaluation Evaluate(
        bool senderIsStaffOrAdmin,
        bool senderIsLinkedGuardian,
        bool recipientIsStudent,
        bool hasVerifiedAssignmentOrLink,
        string body)
    {
        if (recipientIsStudent && !senderIsStaffOrAdmin && !senderIsLinkedGuardian)
        {
            return new SafeguardingEvaluation(false, "Direct unsolicited messaging to students is prohibited by safeguarding policy.", false, null);
        }

        if (recipientIsStudent && senderIsStaffOrAdmin && !hasVerifiedAssignmentOrLink)
        {
            return new SafeguardingEvaluation(false, "Staff may only message students within an authorized class assignment or institutional role.", false, null);
        }

        bool flagged = recipientIsStudent && ExternalContactPattern().IsMatch(body);
        return new SafeguardingEvaluation(
            true,
            null,
            flagged,
            flagged ? "Message contains external URL or phone number pattern — flagged for safeguarding review." : null);
    }
}

public static class RetryBackoffCalculator
{
    public const int MaxAttempts = 5;

    public static TimeSpan? ComputeNextDelay(int completedAttempts)
    {
        if (completedAttempts >= MaxAttempts)
        {
            return null;
        }

        int exponent = Math.Clamp(completedAttempts, 0, 5);
        int seconds = Math.Min(3600, 30 * (1 << exponent)); // 30s, 60s, 120s, 240s, 480s...
        return TimeSpan.FromSeconds(seconds);
    }
}
