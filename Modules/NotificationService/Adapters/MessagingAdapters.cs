using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using EduCare.BuildingBlocks.Application.Messaging;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Domain.Exceptions;
using EduCare.Modules.Communications.Contracts;

namespace EduCare.Modules.Communications.Adapters;

public sealed class SmsOptions
{
    public const string SectionName = "Sms";
    public string? Provider { get; set; }
    public string? AccountSid { get; set; }
    public string? ApiKey { get; set; }
    public string? SenderId { get; set; }

    public IReadOnlyList<string> GetMissingKeys()
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(Provider)) { missing.Add("Sms__Provider"); }
        if (string.IsNullOrWhiteSpace(AccountSid)) { missing.Add("Sms__AccountSid"); }
        if (string.IsNullOrWhiteSpace(ApiKey)) { missing.Add("Sms__ApiKey"); }
        if (string.IsNullOrWhiteSpace(SenderId)) { missing.Add("Sms__SenderId"); }
        return missing;
    }
}

public sealed class WhatsAppOptions
{
    public const string SectionName = "WhatsApp";
    public string? BaseUrl { get; set; }
    public string? PhoneNumberId { get; set; }
    public string? AccessToken { get; set; }

    public IReadOnlyList<string> GetMissingKeys()
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(BaseUrl)) { missing.Add("WhatsApp__BaseUrl"); }
        if (string.IsNullOrWhiteSpace(PhoneNumberId)) { missing.Add("WhatsApp__PhoneNumberId"); }
        if (string.IsNullOrWhiteSpace(AccessToken)) { missing.Add("WhatsApp__AccessToken"); }
        return missing;
    }
}

public sealed class PushOptions
{
    public const string SectionName = "Push";
    public string? EndpointUrl { get; set; }
    public string? AccessToken { get; set; }

    public IReadOnlyList<string> GetMissingKeys()
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(EndpointUrl)) { missing.Add("Push__EndpointUrl"); }
        if (string.IsNullOrWhiteSpace(AccessToken)) { missing.Add("Push__AccessToken"); }
        return missing;
    }
}

/// <summary>
/// Real HTTPS SMS adapter implementing BuildingBlocks ISmsSender via Twilio REST API (FR-COM-002).
/// Fails loudly with CONFIGURATION_MISSING when credentials are absent.
/// </summary>
public sealed class TwilioSmsSender(SmsOptions options, HttpClient httpClient, IClock clock) : ISmsSender
{
    public async Task<MessageDispatchResult> SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        var missing = options.GetMissingKeys();
        if (missing.Count > 0)
        {
            throw new ConfigurationMissingException(
                SmsOptions.SectionName,
                $"SMS provider is not configured. Missing required environment variables: {string.Join(", ", missing)}. See .env.example.");
        }

        string url = $"https://api.twilio.com/2010-04-01/Accounts/{Uri.EscapeDataString(options.AccountSid!)}/Messages.json";
        string basicAuth = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{options.AccountSid}:{options.ApiKey}"));

        using var req = new HttpRequestMessage(HttpMethod.Post, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Basic", basicAuth);
        req.Content = new FormUrlEncodedContent([
            new KeyValuePair<string, string>("To", message.ToPhoneE164),
            new KeyValuePair<string, string>("From", options.SenderId!),
            new KeyValuePair<string, string>("Body", message.Body)
        ]);

        using var resp = await httpClient.SendAsync(req, cancellationToken);
        string respBody = await resp.Content.ReadAsStringAsync(cancellationToken);
        if (!resp.IsSuccessStatusCode)
        {
            throw new DomainException("SMS_DELIVERY_FAILED", $"SMS provider returned HTTP {(int)resp.StatusCode}.");
        }

        using var doc = JsonDocument.Parse(respBody);
        string sid = doc.RootElement.TryGetProperty("sid", out var prop) ? prop.GetString() ?? string.Empty : string.Empty;
        return new MessageDispatchResult(options.Provider ?? "twilio", sid, clock.UtcNow);
    }
}

/// <summary>
/// Real Meta WhatsApp Business Cloud API adapter implementing BuildingBlocks IWhatsAppSender (FR-COM-002).
/// Fails loudly with CONFIGURATION_MISSING when credentials are absent.
/// </summary>
public sealed class MetaWhatsAppSender(WhatsAppOptions options, HttpClient httpClient, IClock clock) : IWhatsAppSender
{
    public async Task<MessageDispatchResult> SendAsync(WhatsAppMessage message, CancellationToken cancellationToken = default)
    {
        var missing = options.GetMissingKeys();
        if (missing.Count > 0)
        {
            throw new ConfigurationMissingException(
                WhatsAppOptions.SectionName,
                $"WhatsApp provider is not configured. Missing required environment variables: {string.Join(", ", missing)}. See .env.example.");
        }

        string baseUrl = options.BaseUrl!.TrimEnd('/');
        string url = $"{baseUrl}/{Uri.EscapeDataString(options.PhoneNumberId!)}/messages";

        var payload = new
        {
            messaging_product = "whatsapp",
            to = message.ToPhoneE164,
            type = "template",
            template = new
            {
                name = message.TemplateName,
                language = new { code = message.LanguageCode },
                components = message.TemplateParameters.Count == 0
                    ? null
                    : new[]
                    {
                        new
                        {
                            type = "body",
                            parameters = message.TemplateParameters.Select(p => new { type = "text", text = p }).ToArray()
                        }
                    }
            }
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.AccessToken);
        req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        using var resp = await httpClient.SendAsync(req, cancellationToken);
        string respBody = await resp.Content.ReadAsStringAsync(cancellationToken);
        if (!resp.IsSuccessStatusCode)
        {
            throw new DomainException("WHATSAPP_DELIVERY_FAILED", $"WhatsApp provider returned HTTP {(int)resp.StatusCode}.");
        }

        using var doc = JsonDocument.Parse(respBody);
        string id = string.Empty;
        if (doc.RootElement.TryGetProperty("messages", out var msgs) && msgs.GetArrayLength() > 0)
        {
            id = msgs[0].TryGetProperty("id", out var idProp) ? idProp.GetString() ?? string.Empty : string.Empty;
        }
        return new MessageDispatchResult("meta-whatsapp", id, clock.UtcNow);
    }
}

/// <summary>
/// Real FCM HTTP v1 push notification adapter (FR-COM-002).
/// Fails loudly with CONFIGURATION_MISSING when credentials are absent.
/// </summary>
public sealed class FcmPushSender(PushOptions options, HttpClient httpClient, IClock clock) : IPushSender
{
    public async Task<PushDispatchResult> SendAsync(string deviceToken, string title, string body, CancellationToken ct = default)
    {
        var missing = options.GetMissingKeys();
        if (missing.Count > 0)
        {
            throw new ConfigurationMissingException(
                PushOptions.SectionName,
                $"Push notification provider is not configured. Missing required environment variables: {string.Join(", ", missing)}. See .env.example.");
        }

        using var req = new HttpRequestMessage(HttpMethod.Post, options.EndpointUrl);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.AccessToken);
        req.Content = new StringContent(JsonSerializer.Serialize(new
        {
            message = new
            {
                token = deviceToken,
                notification = new { title, body }
            }
        }), Encoding.UTF8, "application/json");

        using var resp = await httpClient.SendAsync(req, ct);
        string respBody = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
        {
            throw new DomainException("PUSH_DELIVERY_FAILED", $"Push provider returned HTTP {(int)resp.StatusCode}.");
        }

        using var doc = JsonDocument.Parse(respBody);
        string name = doc.RootElement.TryGetProperty("name", out var prop) ? prop.GetString() ?? string.Empty : string.Empty;
        return new PushDispatchResult("fcm", name, clock.UtcNow);
    }
}
