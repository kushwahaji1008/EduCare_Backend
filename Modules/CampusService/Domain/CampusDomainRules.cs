using System.Security.Cryptography;
using System.Text;

namespace EduCare.Modules.Campus.Domain;

public sealed record CachedGpsPing(
    Guid TenantId,
    Guid VehicleId,
    string DeviceId,
    decimal Latitude,
    decimal Longitude,
    decimal SpeedKph,
    decimal HeadingDegrees,
    decimal AccuracyMeters,
    DateTimeOffset RecordedAtUtc,
    DateTimeOffset IngestedAtUtc);

public static class CampusDomainRules
{
    public const int DefaultGpsTtlSeconds = 300;
    public const int GpsFreshThresholdSeconds = 180;

    public static string BuildGpsCacheKey(Guid tenantId, Guid vehicleId) =>
        $"campus:gps:{tenantId:D}:{vehicleId:D}";

    public static bool IsValidCoordinate(decimal latitude, decimal longitude) =>
        latitude >= -90m && latitude <= 90m && longitude >= -180m && longitude <= 180m;

    public static bool ShouldAcceptGpsPing(DateTimeOffset? existingRecordedAtUtc, DateTimeOffset incomingRecordedAtUtc, DateTimeOffset nowUtc)
    {
        if (incomingRecordedAtUtc > nowUtc.AddMinutes(2)) { return false; }
        if (incomingRecordedAtUtc < nowUtc.AddHours(-1)) { return false; }
        if (existingRecordedAtUtc.HasValue && incomingRecordedAtUtc <= existingRecordedAtUtc.Value) { return false; }
        return true;
    }

    public static string ClassifyGpsFreshness(DateTimeOffset? recordedAtUtc, DateTimeOffset nowUtc)
    {
        if (!recordedAtUtc.HasValue) { return "Unavailable"; }
        double ageSeconds = (nowUtc - recordedAtUtc.Value).TotalSeconds;
        return ageSeconds <= GpsFreshThresholdSeconds ? "Live" : "Stale";
    }

    public static bool HasVehicleCapacity(int activeAssignments, int vehicleCapacity) =>
        activeAssignments < vehicleCapacity;

    public static (bool Allowed, int NewBalance, string? ErrorCode) EvaluateStockTransaction(
        int currentQuantity,
        string transactionType,
        int quantity)
    {
        if (quantity <= 0) { return (false, currentQuantity, "INVALID_QUANTITY"); }
        string kind = transactionType.Trim().ToLowerInvariant();
        return kind switch
        {
            "stock_in" => (true, currentQuantity + quantity, null),
            "stock_out" or "damage" => currentQuantity >= quantity
                ? (true, currentQuantity - quantity, null)
                : (false, currentQuantity, "INSUFFICIENT_STOCK"),
            "adjustment" => (true, quantity, null),
            _ => (false, currentQuantity, "INVALID_TRANSACTION_TYPE")
        };
    }

    public static (string OpaqueToken, string TokenHash) GenerateOpaqueGatePassToken()
    {
        byte[] bytes = RandomNumberGenerator.GetBytes(24);
        string opaque = Convert.ToHexStringLower(bytes);
        string hash = HashToken(opaque);
        return (opaque, hash);
    }

    public static string HashToken(string raw) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(raw.Trim())));

    public static string MaskPhone(string phone)
    {
        string trimmed = phone.Trim();
        return trimmed.Length <= 4 ? "****" : $"{new string('*', trimmed.Length - 4)}{trimmed[^4..]}";
    }
}
