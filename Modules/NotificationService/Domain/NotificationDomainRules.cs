using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using EduCare.BuildingBlocks.Domain.Exceptions;
using EduCare.Modules.Communications.Contracts;

namespace EduCare.Modules.Communications.Domain;

public static partial class NotificationDomainRules
{
    public const int MaxAutoDispatchAttempts = 3;
    public const int WebhookMaxClockSkewSeconds = 300;
    public const string RedisBackplaneChannel = "educare:signalr:notifications";

    public static readonly string[] SupportedCategories =
    [
        "Attendance", "Fees", "Exams", "LMS", "HR", "Announcements", "System", "Campus", "Admissions"
    ];

    public static readonly string[] AllowedScopes =
    [
        "tenant", "branch", "role", "section", "batch", "users"
    ];

    public static string BuildCreditCacheKey(Guid tenantId) =>
        $"tenant:{tenantId:D}:msg_credits";

    public static string NormalizeCategory(string? category)
    {
        if (string.IsNullOrWhiteSpace(category)) { return "System"; }
        string trimmed = category.Trim();
        string? match = SupportedCategories.FirstOrDefault(c => string.Equals(c, trimmed, StringComparison.OrdinalIgnoreCase));
        return match ?? trimmed;
    }

    public static bool IsValidScopeType(string? scopeType) =>
        !string.IsNullOrWhiteSpace(scopeType) && AllowedScopes.Contains(scopeType.Trim().ToLowerInvariant(), StringComparer.Ordinal);

    public static int ComputeCreditCost(NotificationChannel channel) =>
        channel is NotificationChannel.Sms or NotificationChannel.WhatsApp ? 1 : 0;

    public static int ComputeEstimatedCredits(int recipientCount, IReadOnlyCollection<NotificationChannel> channels)
    {
        if (recipientCount <= 0 || channels.Count == 0) { return 0; }
        int perRecipient = channels.Distinct().Sum(ComputeCreditCost);
        return recipientCount * perRecipient;
    }

    public static string MaskEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) { return "***"; }
        string trimmed = email.Trim();
        int at = trimmed.IndexOf('@', StringComparison.Ordinal);
        if (at <= 0) { return "***"; }
        string local = trimmed[..at];
        string domain = trimmed[at..];
        string prefix = local.Length <= 2 ? local[..1] : local[..2];
        return $"{prefix}***{domain}";
    }

    public static string MaskPhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) { return "****"; }
        string trimmed = phone.Trim();
        return trimmed.Length <= 4 ? "****" : $"{new string('*', trimmed.Length - 4)}{trimmed[^4..]}";
    }

    public static string MaskDestination(NotificationChannel channel, string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) { return "in-app"; }
        return channel switch
        {
            NotificationChannel.Email => MaskEmail(raw),
            NotificationChannel.Sms or NotificationChannel.WhatsApp => MaskPhone(raw),
            NotificationChannel.Push => raw.Length <= 8 ? "****" : $"***{raw[^6..]}",
            _ => "in-app"
        };
    }

    [GeneratedRegex(@"\{\{\s*([a-zA-Z0-9_]+)\s*\}\}", RegexOptions.Compiled)]
    private static partial Regex PlaceholderRegex();

    public static IReadOnlyList<string> ExtractPlaceholders(string template)
    {
        if (string.IsNullOrWhiteSpace(template)) { return []; }
        return PlaceholderRegex().Matches(template)
            .Select(m => m.Groups[1].Value)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    public static string RenderSafe(string template, IReadOnlyDictionary<string, string> variables, NotificationChannel channel)
    {
        return PlaceholderRegex().Replace(template, match =>
        {
            string key = match.Groups[1].Value;
            if (!variables.TryGetValue(key, out string? value) || value is null)
            {
                throw new DomainException("INVALID_TEMPLATE_VARIABLE", $"Missing required template variable '{key}'.");
            }

            return channel == NotificationChannel.Email
                ? WebUtility.HtmlEncode(value)
                : value.Replace("\r", " ", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);
        });
    }

    public static IReadOnlyList<string> MapWhatsAppParameters(string template, IReadOnlyDictionary<string, string> variables)
    {
        var keys = ExtractPlaceholders(template);
        var values = new List<string>(keys.Count);
        foreach (string key in keys)
        {
            if (!variables.TryGetValue(key, out string? val) || val is null)
            {
                throw new DomainException("INVALID_TEMPLATE_VARIABLE", $"Missing required template variable '{key}'.");
            }
            values.Add(val.Replace("\r", " ", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal));
        }
        return values;
    }

    public static TimeSpan? ComputeRetryDelay(int attemptCount)
    {
        if (attemptCount >= MaxAutoDispatchAttempts) { return null; }
        int seconds = Math.Min(300, 30 * (1 << Math.Clamp(attemptCount, 0, 4)));
        return TimeSpan.FromSeconds(seconds);
    }

    public static string ComputeSha256Hex(string input) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(input)));

    public static string ComputeHmacSha256Hex(string secret, string payload)
    {
        byte[] keyBytes = Encoding.UTF8.GetBytes(secret);
        byte[] dataBytes = Encoding.UTF8.GetBytes(payload);
        return Convert.ToHexStringLower(HMACSHA256.HashData(keyBytes, dataBytes));
    }

    public static bool VerifyWebhookSignature(
        string secret,
        string rawBody,
        string? signatureHeader,
        string? timestampHeader,
        DateTimeOffset nowUtc)
    {
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(signatureHeader))
        {
            return false;
        }

        string signedPayload = rawBody;
        if (!string.IsNullOrWhiteSpace(timestampHeader))
        {
            if (!long.TryParse(timestampHeader.Trim(), out long unixSeconds)) { return false; }
            DateTimeOffset ts = DateTimeOffset.FromUnixTimeSeconds(unixSeconds);
            if (Math.Abs((nowUtc - ts).TotalSeconds) > WebhookMaxClockSkewSeconds) { return false; }
            signedPayload = $"{timestampHeader.Trim()}.{rawBody}";
        }

        string normalizedSig = signatureHeader.Trim();
        if (normalizedSig.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase))
        {
            normalizedSig = normalizedSig["sha256=".Length..];
        }

        string expected = ComputeHmacSha256Hex(secret, signedPayload);
        byte[] expectedBytes = Encoding.UTF8.GetBytes(expected);
        byte[] providedBytes = Encoding.UTF8.GetBytes(normalizedSig.ToLowerInvariant());
        return expectedBytes.Length == providedBytes.Length
            && CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
    }

    public static string BuildEventIdempotencyKey(string eventType, string sourceId, Guid recipientUserId, NotificationChannel channel) =>
        $"{eventType.Trim().ToLowerInvariant()}:{sourceId.Trim()}:{recipientUserId:D}:{channel}";
}
