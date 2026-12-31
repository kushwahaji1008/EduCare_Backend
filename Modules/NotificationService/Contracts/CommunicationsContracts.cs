namespace EduCare.Modules.Communications.Contracts;

public enum NotificationChannel
{
    InApp = 1,
    Email = 2,
    Sms = 3,
    WhatsApp = 4,
    Push = 5
}

public enum DeliveryStatus
{
    Queued = 1,
    Sent = 2,
    Failed = 3,
    SkippedOptOut = 4,
    Delivered = 5
}

public sealed record PushDispatchResult(string ProviderName, string ProviderMessageId, DateTimeOffset DispatchedAtUtc);

/// <summary>
/// Push provider contract (FCM / APNs). Email, SMS, and WhatsApp reuse the shared
/// EduCare.BuildingBlocks.Application.Messaging contracts directly.
/// </summary>
public interface IPushSender
{
    Task<PushDispatchResult> SendAsync(string deviceToken, string title, string body, CancellationToken ct = default);
}

public static class CommunicationsModuleInfo
{
    public const string Name = "Communications";
    public const string TargetRelease = "R7";
}
