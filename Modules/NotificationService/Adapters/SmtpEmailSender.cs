using System.Net;
using System.Net.Mail;
using EduCore.BuildingBlocks.Application.Messaging;
using EduCore.BuildingBlocks.Domain.Exceptions;

namespace EduCore.BuildingBlocks.Infrastructure.Messaging;

/// <summary>
/// Real SMTP email adapter (zero fake delivery).
/// Throws ConfigurationMissingException listing exact .env keys when SMTP is not configured.
/// </summary>
public sealed class SmtpEmailSender(SmtpOptions options) : IEmailSender
{
    public async Task<MessageDispatchResult> SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        var missing = options.GetMissingKeys();
        if (missing.Count > 0)
        {
            throw new ConfigurationMissingException(
                SmtpOptions.SectionName,
                $"SMTP email delivery is not configured. Missing required environment variables: {string.Join(", ", missing)}. See .env.example.");
        }

        using var mail = new MailMessage
        {
            From = new MailAddress(options.FromAddress!, options.FromName),
            Subject = message.Subject,
            Body = message.HtmlBody,
            IsBodyHtml = true
        };
        mail.To.Add(new MailAddress(message.ToAddress));
        mail.Headers.Add("X-Correlation-Id", message.CorrelationId);

        if (!string.IsNullOrWhiteSpace(message.TextBody))
        {
            mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(message.TextBody, null, "text/plain"));
        }

        using var client = new SmtpClient(options.Host!.Trim(), options.Port)
        {
            EnableSsl = options.UseTls,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Timeout = 15_000
        };

        if (!string.IsNullOrWhiteSpace(options.Username))
        {
            string normalizedPassword = (options.Password ?? string.Empty).Replace(" ", string.Empty, StringComparison.Ordinal).Trim();
            client.Credentials = new NetworkCredential(options.Username.Trim(), normalizedPassword);
        }

        await client.SendMailAsync(mail, cancellationToken);
        return new MessageDispatchResult("smtp", message.CorrelationId, DateTimeOffset.UtcNow);
    }
}
