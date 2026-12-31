using System.Text.RegularExpressions;
using EduCare.Modules.Platform.Contracts;

namespace EduCare.Modules.Platform.Domain;

/// <summary>
/// Pure domain rules for tenant lifecycle transitions, support-access grant validity,
/// branding validation, and usage limit threshold calculations.
/// </summary>
public static partial class PlatformLifecycleRules
{
    [GeneratedRegex("^#[0-9a-fA-F]{6}$", RegexOptions.Compiled)]
    private static partial Regex HexColorRegex();

    [GeneratedRegex(@"^(?=.{4,253}$)([a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}$", RegexOptions.Compiled)]
    private static partial Regex HostnameRegex();

    public static readonly string[] ValidHolidayCategories = ["Public", "Institutional", "Vacation"];

    public static bool IsValidTenantTransition(TenantStatus from, TenantStatus to)
    {
        if (from == to)
        {
            return true;
        }

        if (from == TenantStatus.Closed)
        {
            return false; // Archived/Closed is terminal.
        }

        return (from, to) switch
        {
            (TenantStatus.PendingVerification, TenantStatus.Active) => true,
            (TenantStatus.PendingVerification, TenantStatus.Suspended) => true,
            (TenantStatus.PendingVerification, TenantStatus.Closed) => true,
            (TenantStatus.Active, TenantStatus.GracePeriod) => true,
            (TenantStatus.Active, TenantStatus.RestrictedReadOnly) => true,
            (TenantStatus.Active, TenantStatus.Suspended) => true,
            (TenantStatus.Active, TenantStatus.Offboarding) => true,
            (TenantStatus.GracePeriod, TenantStatus.Active) => true,
            (TenantStatus.GracePeriod, TenantStatus.RestrictedReadOnly) => true,
            (TenantStatus.GracePeriod, TenantStatus.Suspended) => true,
            (TenantStatus.GracePeriod, TenantStatus.Offboarding) => true,
            (TenantStatus.RestrictedReadOnly, TenantStatus.Active) => true,
            (TenantStatus.RestrictedReadOnly, TenantStatus.Suspended) => true,
            (TenantStatus.RestrictedReadOnly, TenantStatus.Offboarding) => true,
            (TenantStatus.Suspended, TenantStatus.Active) => true,
            (TenantStatus.Suspended, TenantStatus.GracePeriod) => true,
            (TenantStatus.Suspended, TenantStatus.Offboarding) => true,
            (TenantStatus.Suspended, TenantStatus.Closed) => true,
            (TenantStatus.Offboarding, TenantStatus.Active) => true,
            (TenantStatus.Offboarding, TenantStatus.Suspended) => true,
            (TenantStatus.Offboarding, TenantStatus.Closed) => true,
            _ => false
        };
    }

    public static bool IsTenantWriteAllowed(TenantStatus status)
        => status is TenantStatus.PendingVerification or TenantStatus.Active or TenantStatus.GracePeriod;

    public static bool IsValidSupportGrant(
        Guid grantPlatformUserId,
        Guid grantTenantId,
        Guid requestPlatformUserId,
        Guid requestTenantId,
        string grantStatus,
        DateTimeOffset? startsAtUtc,
        DateTimeOffset? expiresAtUtc,
        DateTimeOffset? revokedAtUtc,
        DateTimeOffset utcNow)
    {
        if (grantPlatformUserId != requestPlatformUserId || grantTenantId != requestTenantId)
        {
            return false;
        }

        if (!string.Equals(grantStatus, "Approved", StringComparison.Ordinal))
        {
            return false;
        }

        if (revokedAtUtc.HasValue)
        {
            return false;
        }

        if (startsAtUtc.HasValue && startsAtUtc.Value > utcNow)
        {
            return false;
        }

        return expiresAtUtc.HasValue && expiresAtUtc.Value > utcNow;
    }

    public static bool IsValidHexColor(string? value)
        => string.IsNullOrWhiteSpace(value) || HexColorRegex().IsMatch(value.Trim());

    public static bool IsValidHostname(string? hostname)
        => !string.IsNullOrWhiteSpace(hostname) && HostnameRegex().IsMatch(hostname.Trim().ToLowerInvariant());

    public static string GetUsageSeverity(long currentValue, long limitValue)
    {
        if (limitValue <= 0)
        {
            return "normal";
        }

        double pct = currentValue * 100.0 / limitValue;
        if (pct >= 100.0) { return "critical"; }
        if (pct >= 80.0) { return "warning"; }
        return "normal";
    }
}
