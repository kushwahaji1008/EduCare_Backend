using System.Net.Http.Headers;
using System.Text.Json;
using EduCare.BuildingBlocks.Domain.Exceptions;
using EduCare.Modules.Campus.Contracts;

namespace EduCare.Modules.Campus.Adapters;

public sealed class GpsOptions
{
    public const string SectionName = "Gps";
    public string? EndpointUrl { get; set; }
    public string? ApiKey { get; set; }

    public IReadOnlyList<string> GetMissingKeys()
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(EndpointUrl)) { missing.Add("Gps__EndpointUrl"); }
        if (string.IsNullOrWhiteSpace(ApiKey)) { missing.Add("Gps__ApiKey"); }
        return missing;
    }
}

/// <summary>
/// Real HTTPS adapter for authorized fleet GPS telemetry providers (FR-CAMP-002).
/// Fails loudly with CONFIGURATION_MISSING when credentials are absent — zero fake coordinates.
/// </summary>
public sealed class HttpGpsTelemetryProvider(GpsOptions options, HttpClient httpClient) : IGpsTelemetryProvider
{
    public string ProviderName => "http-gps";

    public async Task<VehicleGpsLocation> GetLatestLocationAsync(string gpsDeviceId, CancellationToken ct = default)
    {
        var missing = options.GetMissingKeys();
        if (missing.Count > 0)
        {
            throw new ConfigurationMissingException(
                GpsOptions.SectionName,
                $"GPS telemetry provider is not configured. Missing required environment variables: {string.Join(", ", missing)}. See .env.example.");
        }

        string url = $"{options.EndpointUrl!.TrimEnd('/')}/devices/{Uri.EscapeDataString(gpsDeviceId)}/latest";
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);

        using var resp = await httpClient.SendAsync(req, ct);
        string body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
        {
            throw new DomainException("GPS_PROVIDER_ERROR", $"GPS telemetry provider returned HTTP {(int)resp.StatusCode}.");
        }

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        return new VehicleGpsLocation(
            gpsDeviceId,
            root.GetProperty("latitude").GetDecimal(),
            root.GetProperty("longitude").GetDecimal(),
            root.GetProperty("speedKph").GetDecimal(),
            root.GetProperty("recordedAtUtc").GetDateTimeOffset(),
            ProviderName);
    }
}
