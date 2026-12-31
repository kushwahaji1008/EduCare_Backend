using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using EduCare.BuildingBlocks.Domain.Exceptions;
using EduCare.Modules.Automation.Contracts;

namespace EduCare.Modules.Automation.Adapters;

public sealed class AiProviderOptions
{
    public const string SectionName = "Ai";
    public string? EndpointUrl { get; set; }
    public string? ApiKey { get; set; }
    public string? Model { get; set; }

    public IReadOnlyList<string> GetMissingKeys()
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(EndpointUrl)) { missing.Add("Ai__EndpointUrl"); }
        if (string.IsNullOrWhiteSpace(ApiKey)) { missing.Add("Ai__ApiKey"); }
        if (string.IsNullOrWhiteSpace(Model)) { missing.Add("Ai__Model"); }
        return missing;
    }
}

/// <summary>
/// Real HTTPS OpenAI-compatible LLM adapter (FR-AI-001/002).
/// Fails loudly with CONFIGURATION_MISSING when credentials are absent — zero canned AI responses.
/// </summary>
public sealed class OpenAiCompatibleLlmClient(AiProviderOptions options, HttpClient httpClient) : ILlmClient
{
    public async Task<LlmCompletionResult> GenerateDraftAsync(string systemPrompt, string userPrompt, CancellationToken ct = default)
    {
        var missing = options.GetMissingKeys();
        if (missing.Count > 0)
        {
            throw new ConfigurationMissingException(
                AiProviderOptions.SectionName,
                $"AI provider is not configured. Missing required environment variables: {string.Join(", ", missing)}. See .env.example.");
        }

        using var req = new HttpRequestMessage(HttpMethod.Post, options.EndpointUrl);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        req.Content = new StringContent(JsonSerializer.Serialize(new
        {
            model = options.Model,
            messages = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userPrompt }
            }
        }), Encoding.UTF8, "application/json");

        using var resp = await httpClient.SendAsync(req, ct);
        string body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
        {
            throw new DomainException("AI_PROVIDER_ERROR", $"AI provider returned HTTP {(int)resp.StatusCode}.");
        }

        using var doc = JsonDocument.Parse(body);
        string content = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? string.Empty;
        return new LlmCompletionResult(options.Model!, content);
    }
}
