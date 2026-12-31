using System.Collections.ObjectModel;
using System.Text.Json;

namespace EduCare.BuildingBlocks.Observability;

/// <summary>
/// Authoritative runtime snapshot parsed from the embedded repository versions.json manifest.
/// Fails loudly if missing or malformed so deployments never silently serve fake version numbers.
/// </summary>
public sealed record VersionManifestSnapshot(
    string Platform,
    string Frontend,
    string BuildingBlocks,
    IReadOnlyDictionary<string, string> Hosts,
    IReadOnlyDictionary<string, string> Modules,
    DateTimeOffset LastUpdatedUtc)
{
    public string GetHostVersion(string? hostName)
    {
        if (!string.IsNullOrWhiteSpace(hostName) && Hosts.TryGetValue(hostName, out string? version))
        {
            return version;
        }

        return Platform;
    }

    public string GetModuleVersion(string moduleName)
    {
        if (Modules.TryGetValue(moduleName, out string? version))
        {
            return version;
        }

        throw new KeyNotFoundException($"Module '{moduleName}' is not registered in versions.json.");
    }
}

public static class VersionManifest
{
    public const string HeaderName = "X-EduCare-Version";
    public const string EmbeddedResourceName = "EduCare.versions.json";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly Lazy<VersionManifestSnapshot> LazyCurrent = new(LoadFromEmbeddedResource);

    public static VersionManifestSnapshot Current => LazyCurrent.Value;

    public static VersionManifestSnapshot Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidOperationException("Version manifest JSON is empty.");
        }

        var dto = JsonSerializer.Deserialize<VersionManifestDto>(json, JsonOptions)
            ?? throw new InvalidOperationException("Unable to deserialize EduCare version manifest.");

        if (string.IsNullOrWhiteSpace(dto.Platform)
            || string.IsNullOrWhiteSpace(dto.Frontend)
            || string.IsNullOrWhiteSpace(dto.BuildingBlocks))
        {
            throw new InvalidOperationException("Version manifest must declare platform, frontend, and buildingBlocks versions.");
        }

        if (dto.Hosts is null || dto.Hosts.Count == 0 || dto.Modules is null || dto.Modules.Count == 0)
        {
            throw new InvalidOperationException("Version manifest must declare non-empty hosts and modules maps.");
        }

        var hosts = new SortedDictionary<string, string>(dto.Hosts, StringComparer.Ordinal);
        var modules = new SortedDictionary<string, string>(dto.Modules, StringComparer.Ordinal);

        return new VersionManifestSnapshot(
            Platform: dto.Platform,
            Frontend: dto.Frontend,
            BuildingBlocks: dto.BuildingBlocks,
            Hosts: new ReadOnlyDictionary<string, string>(hosts),
            Modules: new ReadOnlyDictionary<string, string>(modules),
            LastUpdatedUtc: dto.LastUpdatedUtc);
    }

    private static VersionManifestSnapshot LoadFromEmbeddedResource()
    {
        var assembly = typeof(VersionManifest).Assembly;
        using var stream = assembly.GetManifestResourceStream(EmbeddedResourceName)
            ?? throw new InvalidOperationException(
                $"Embedded resource '{EmbeddedResourceName}' was not found in '{assembly.GetName().Name}'. Ensure versions.json is embedded during build.");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }

    private sealed class VersionManifestDto
    {
        public string? Platform { get; set; }
        public string? Frontend { get; set; }
        public string? BuildingBlocks { get; set; }
        public Dictionary<string, string>? Hosts { get; set; }
        public Dictionary<string, string>? Modules { get; set; }
        public DateTimeOffset LastUpdatedUtc { get; set; }
    }
}
