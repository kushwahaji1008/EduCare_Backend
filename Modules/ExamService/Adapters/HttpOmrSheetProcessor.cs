using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using EduCare.BuildingBlocks.Domain.Exceptions;
using EduCare.Modules.Exam.Contracts;

namespace EduCare.Modules.Exam.Adapters;

public sealed class OmrOptions
{
    public const string SectionName = "Omr";

    public string? EndpointUrl { get; set; }
    public string? ApiKey { get; set; }

    public IReadOnlyList<string> GetMissingKeys()
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(EndpointUrl)) { missing.Add("Omr__EndpointUrl"); }
        if (string.IsNullOrWhiteSpace(ApiKey)) { missing.Add("Omr__ApiKey"); }
        return missing;
    }
}

/// <summary>
/// Real HTTP adapter for external OMR grading engines (FR-EXM-003).
/// Fails loudly with CONFIGURATION_MISSING when credentials are absent — zero fake OMR results.
/// </summary>
public sealed class HttpOmrSheetProcessor(OmrOptions options, HttpClient httpClient) : IOmrSheetProcessor
{
    public string ProviderName => "http-omr";

    public async Task<OmrAnswerSheetResult> ProcessSheetAsync(
        Guid examId,
        Guid studentId,
        string sheetObjectKey,
        string answerKeyJson,
        CancellationToken ct = default)
    {
        var missing = options.GetMissingKeys();
        if (missing.Count > 0)
        {
            throw new ConfigurationMissingException(
                OmrOptions.SectionName,
                $"OMR scanner integration is not configured. Missing required environment variables: {string.Join(", ", missing)}. See .env.example.");
        }

        if (!Uri.TryCreate(options.EndpointUrl, UriKind.Absolute, out var endpoint)
            || !string.Equals(endpoint.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            throw new ConfigurationMissingException("Omr:EndpointUrl", "Omr__EndpointUrl must be a valid HTTPS URL.");
        }

        using var answerKeyDoc = JsonDocument.Parse(answerKeyJson);
        using var req = new HttpRequestMessage(HttpMethod.Post, endpoint);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        req.Content = new StringContent(JsonSerializer.Serialize(new
        {
            examId,
            studentId,
            sheetObjectKey,
            answerKey = answerKeyDoc.RootElement
        }), Encoding.UTF8, "application/json");

        using var resp = await httpClient.SendAsync(req, ct);
        string body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
        {
            throw new DomainException("OMR_PROVIDER_ERROR", $"OMR processing failed with HTTP {(int)resp.StatusCode}.");
        }

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        return new OmrAnswerSheetResult(
            root.GetProperty("sheetReference").GetString() ?? sheetObjectKey,
            studentId,
            root.GetProperty("rawScore").GetDecimal(),
            root.GetProperty("correctCount").GetInt32(),
            root.GetProperty("incorrectCount").GetInt32(),
            root.GetProperty("unansweredCount").GetInt32(),
            root.GetProperty("providerReference").GetString() ?? string.Empty);
    }
}
