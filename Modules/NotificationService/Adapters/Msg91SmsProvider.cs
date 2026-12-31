using System.Text;
using System.Text.Json;
using EduCare.BuildingBlocks.Application.Messaging;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Domain.Exceptions;

namespace EduCare.Modules.Communications.Adapters;

public sealed class Msg91Options
{
    public const string SectionName = "Msg91";
    public string? AuthKey { get; set; }
    public string? SenderId { get; set; }
    public string BaseUrl { get; set; } = "https://control.msg91.com/api/v5/flow/";

    public IReadOnlyList<string> GetMissingKeys()
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(AuthKey)) { missing.Add("Msg91__AuthKey"); }
        if (string.IsNullOrWhiteSpace(SenderId)) { missing.Add("Msg91__SenderId"); }
        return missing;
    }
}

/// <summary>
/// Real HTTPS MSG91 v5 Flow API SMS provider adapter (India DLT-compatible).
/// Fails loudly with CONFIGURATION_MISSING when credentials are absent — never fakes delivery success.
/// </summary>
public sealed class Msg91SmsProvider(Msg91Options options, HttpClient httpClient, IClock clock)
{
    public async Task<MessageDispatchResult> SendFlowAsync(
        string toPhoneE164,
        string? providerTemplateId,
        string body,
        CancellationToken cancellationToken = default)
    {
        var missing = options.GetMissingKeys();
        if (missing.Count > 0)
        {
            throw new ConfigurationMissingException(
                Msg91Options.SectionName,
                $"MSG91 SMS provider is not configured. Missing required environment variables: {string.Join(", ", missing)}. See .env.example.");
        }
        if (string.IsNullOrWhiteSpace(providerTemplateId))
        {
            throw new DomainException("MISSING_PROVIDER_TEMPLATE_ID", "MSG91 DLT flow delivery requires an approved provider template ID.");
        }

        string mobile = toPhoneE164.Trim().TrimStart('+');
        var payload = new
        {
            template_id = providerTemplateId.Trim(),
            sender = options.SenderId!.Trim(),
            recipients = new[] { new { mobiles = mobile, message = body } }
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, options.BaseUrl);
        req.Headers.Add("authkey", options.AuthKey);
        req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        using var resp = await httpClient.SendAsync(req, cancellationToken);
        string respBody = await resp.Content.ReadAsStringAsync(cancellationToken);
        if (!resp.IsSuccessStatusCode)
        {
            throw new DomainException("SMS_DELIVERY_FAILED", $"MSG91 SMS provider returned HTTP {(int)resp.StatusCode}.");
        }

        using var doc = JsonDocument.Parse(respBody);
        string requestId = doc.RootElement.TryGetProperty("request_id", out var prop) ? prop.GetString() ?? string.Empty : string.Empty;
        return new MessageDispatchResult("msg91", requestId, clock.UtcNow);
    }
}
