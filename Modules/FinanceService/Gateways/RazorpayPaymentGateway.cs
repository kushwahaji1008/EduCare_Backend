using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EduCare.BuildingBlocks.Domain.Exceptions;
using EduCare.Modules.Finance.Contracts;

namespace EduCare.Modules.Finance.Gateways;

public sealed class RazorpayOptions
{
    public const string SectionName = "Razorpay";

    public string? KeyId { get; set; }
    public string? KeySecret { get; set; }
    public string? WebhookSecret { get; set; }

    public IReadOnlyList<string> GetMissingOrderKeys()
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(KeyId)) { missing.Add("Razorpay__KeyId"); }
        if (string.IsNullOrWhiteSpace(KeySecret)) { missing.Add("Razorpay__KeySecret"); }
        return missing;
    }
}

/// <summary>
/// Real Razorpay server-side payment adapter (FR-PAY-001, SEC-API-005, SEC-FIN-003).
/// Fails loudly with CONFIGURATION_MISSING when credentials are absent — zero fake success responses.
/// Never handles card CVV, UPI PIN, or online banking passwords.
/// </summary>
public sealed class RazorpayPaymentGateway(RazorpayOptions options, HttpClient httpClient) : IPaymentGatewayAdapter
{
    public string ProviderName => "razorpay";

    public async Task<GatewayOrderResult> CreateOrderAsync(
        decimal amount, string currency, string receiptNumber, string idempotencyKey, CancellationToken ct = default)
    {
        var missing = options.GetMissingOrderKeys();
        if (missing.Count > 0)
        {
            throw new ConfigurationMissingException(
                RazorpayOptions.SectionName,
                $"Razorpay payment gateway is not configured. Missing required environment variables: {string.Join(", ", missing)}. See .env.example.");
        }

        long amountMinorUnits = checked((long)decimal.Round(amount * 100m, 0, MidpointRounding.ToEven));
        string basicAuth = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{options.KeyId}:{options.KeySecret}"));

        using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.razorpay.com/v1/orders");
        req.Headers.Authorization = new AuthenticationHeaderValue("Basic", basicAuth);
        req.Content = new StringContent(JsonSerializer.Serialize(new
        {
            amount = amountMinorUnits,
            currency = currency.Trim().ToUpperInvariant(),
            receipt = receiptNumber,
            notes = new { idempotencyKey }
        }), Encoding.UTF8, "application/json");

        using var resp = await httpClient.SendAsync(req, ct);
        string body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
        {
            throw new DomainException("PAYMENT_GATEWAY_ERROR", $"Razorpay order creation failed with HTTP {(int)resp.StatusCode}.");
        }

        using var doc = JsonDocument.Parse(body);
        string orderId = doc.RootElement.GetProperty("id").GetString()
            ?? throw new DomainException("PAYMENT_GATEWAY_ERROR", "Razorpay response did not include an order id.");

        return new GatewayOrderResult(ProviderName, orderId, amountMinorUnits, currency.ToUpperInvariant());
    }

    public bool VerifyWebhookSignature(string rawPayload, string providedSignature)
    {
        if (string.IsNullOrWhiteSpace(options.WebhookSecret))
        {
            throw new ConfigurationMissingException(
                "Razorpay:WebhookSecret",
                "Razorpay webhook verification requires 'Razorpay__WebhookSecret' in environment configuration.");
        }

        if (string.IsNullOrWhiteSpace(providedSignature))
        {
            return false;
        }

        byte[] expected = HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(options.WebhookSecret),
            Encoding.UTF8.GetBytes(rawPayload));
        string expectedHex = Convert.ToHexStringLower(expected);

        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(expectedHex),
            Encoding.ASCII.GetBytes(providedSignature.Trim().ToLowerInvariant()));
    }

    public bool VerifyPaymentSignature(string providerOrderId, string providerPaymentId, string providedSignature)
    {
        if (string.IsNullOrWhiteSpace(options.KeySecret))
        {
            throw new ConfigurationMissingException(
                "Razorpay:KeySecret",
                "Razorpay payment verification requires 'Razorpay__KeySecret' in environment configuration.");
        }

        if (string.IsNullOrWhiteSpace(providerOrderId) ||
            string.IsNullOrWhiteSpace(providerPaymentId) ||
            string.IsNullOrWhiteSpace(providedSignature))
        {
            return false;
        }

        string payload = $"{providerOrderId.Trim()}|{providerPaymentId.Trim()}";
        byte[] expected = HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(options.KeySecret),
            Encoding.UTF8.GetBytes(payload));
        string expectedHex = Convert.ToHexStringLower(expected);

        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(expectedHex),
            Encoding.ASCII.GetBytes(providedSignature.Trim().ToLowerInvariant()));
    }
}
