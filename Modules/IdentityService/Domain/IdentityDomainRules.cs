using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using EduCare.BuildingBlocks.Abstractions.Security;

namespace EduCare.Modules.Identity.Domain;

/// <summary>
/// Pure domain rules for IdentityService security policies, CIDR IP allowlists,
/// mandatory MFA protection, custom role codes, and audit secret redaction.
/// </summary>
public static partial class IdentityDomainRules
{
    [GeneratedRegex("^[A-Za-z][A-Za-z0-9_]{2,63}$", RegexOptions.Compiled)]
    private static partial Regex CustomRoleCodeRegex();

    private static readonly string[] SensitiveFieldFragments =
    [
        "password",
        "secret",
        "otp",
        "totp",
        "apikey",
        "api_key",
        "token",
        "cookie",
        "recoverycode",
        "recovery_code",
        "authorization"
    ];

    public static bool IsValidCustomRoleCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        string trimmed = code.Trim();
        if (!CustomRoleCodeRegex().IsMatch(trimmed))
        {
            return false;
        }

        if (RoleCodes.IsPlatformRole(trimmed))
        {
            return false;
        }

        return !RoleCodes.PrivilegedTenantRoles.Contains(trimmed, StringComparer.OrdinalIgnoreCase)
            && !string.Equals(trimmed, RoleCodes.Teacher, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(trimmed, RoleCodes.Receptionist, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(trimmed, RoleCodes.Parent, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(trimmed, RoleCodes.Student, StringComparison.OrdinalIgnoreCase);
    }

    public static (bool IsValid, string? NormalizedCidrs, string? Error) ValidateCidrAllowlist(string? rawCidrs)
    {
        if (string.IsNullOrWhiteSpace(rawCidrs))
        {
            return (true, null, null);
        }

        var parts = rawCidrs
            .Split([',', '\n', '\r', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (parts.Count > 50)
        {
            return (false, null, "A maximum of 50 CIDR entries is supported per tenant policy.");
        }

        var normalized = new List<string>(parts.Count);
        foreach (string entry in parts)
        {
            if (entry.Contains('/', StringComparison.Ordinal))
            {
                if (!IPNetwork.TryParse(entry, out var network))
                {
                    return (false, null, $"Invalid CIDR block '{entry}'. Use valid IPv4/IPv6 CIDR notation (e.g. 203.0.113.0/24).");
                }

                normalized.Add(network.ToString());
            }
            else
            {
                if (!IPAddress.TryParse(entry, out var addr))
                {
                    return (false, null, $"Invalid IP address '{entry}'. Use a valid IPv4/IPv6 address or CIDR block.");
                }

                int prefix = addr.AddressFamily == global::System.Net.Sockets.AddressFamily.InterNetwork ? 32 : 128;
                normalized.Add(new IPNetwork(addr, prefix).ToString());
            }
        }

        return (true, string.Join(",", normalized), null);
    }

    public static bool IsIpAllowed(string? remoteIp, string? allowlistCidrs)
    {
        if (string.IsNullOrWhiteSpace(allowlistCidrs))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(remoteIp) || !IPAddress.TryParse(remoteIp.Trim(), out var ip))
        {
            return false;
        }

        if (ip.IsIPv4MappedToIPv6)
        {
            ip = ip.MapToIPv4();
        }

        foreach (string entry in allowlistCidrs.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (IPNetwork.TryParse(entry, out var network) && network.Contains(ip))
            {
                return true;
            }
        }

        return false;
    }

    public static bool CanDisableMfa(
        bool isPlatformAccount,
        string? platformRoleCode,
        bool hasPrivilegedTenantRole,
        bool requireMfaForAllUsers)
    {
        if (isPlatformAccount && RoleCodes.RequiresMfaForPlatformRole(platformRoleCode))
        {
            return false;
        }

        return !hasPrivilegedTenantRole && !requireMfaForAllUsers;
    }

    public static string? RedactSensitiveJson(string? rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return rawJson;
        }

        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            using var ms = new MemoryStream();
            using (var writer = new Utf8JsonWriter(ms))
            {
                WriteRedacted(doc.RootElement, writer);
            }

            return global::System.Text.Encoding.UTF8.GetString(ms.ToArray());
        }
        catch
        {
            return rawJson;
        }
    }

    private static void WriteRedacted(JsonElement element, Utf8JsonWriter writer)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var prop in element.EnumerateObject())
                {
                    writer.WritePropertyName(prop.Name);
                    if (IsSensitivePropertyName(prop.Name))
                    {
                        writer.WriteStringValue("[REDACTED]");
                    }
                    else
                    {
                        WriteRedacted(prop.Value, writer);
                    }
                }

                writer.WriteEndObject();
                break;

            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                {
                    WriteRedacted(item, writer);
                }

                writer.WriteEndArray();
                break;

            default:
                element.WriteTo(writer);
                break;
        }
    }

    private static bool IsSensitivePropertyName(string name)
    {
        string lower = name.ToLowerInvariant();
        return SensitiveFieldFragments.Any(f => lower.Contains(f, StringComparison.Ordinal));
    }
}
