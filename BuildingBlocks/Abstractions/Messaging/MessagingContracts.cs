namespace EduCare.BuildingBlocks.Application.Messaging;

public sealed record EmailMessage(
    string ToAddress,
    string Subject,
    string HtmlBody,
    string TextBody,
    Guid? TenantId,
    string CorrelationId);

public sealed record SmsMessage(
    string ToPhoneE164,
    string Body,
    Guid? TenantId,
    string CorrelationId,
    string? TemplateId = null);

public sealed record WhatsAppMessage(
    string ToPhoneE164,
    string TemplateName,
    string LanguageCode,
    IReadOnlyList<string> TemplateParameters,
    Guid? TenantId,
    string CorrelationId);

public sealed record MessageDispatchResult(string ProviderName, string ProviderMessageId, DateTimeOffset DispatchedAtUtc);

public interface IEmailSender
{
    Task<MessageDispatchResult> SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

public interface ISmsSender
{
    Task<MessageDispatchResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default);
}

public interface IWhatsAppSender
{
    Task<MessageDispatchResult> SendAsync(WhatsAppMessage message, CancellationToken cancellationToken = default);
}

public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string? FromAddress { get; set; }
    public string FromName { get; set; } = "EduCare";
    public bool UseTls { get; set; } = true;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Host)
        && !string.IsNullOrWhiteSpace(FromAddress);

    public IReadOnlyList<string> GetMissingKeys()
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(Host))
        {
            missing.Add("Smtp__Host");
        }

        if (string.IsNullOrWhiteSpace(FromAddress))
        {
            missing.Add("Smtp__FromAddress");
        }

        return missing;
    }
}
