namespace EduCore.Modules.Campus.Contracts;

public enum CopyStatus
{
    Available = 1,
    Issued = 2,
    Lost = 3,
    AuditMissing = 4
}

public enum BedStatus
{
    Available = 1,
    Occupied = 2,
    Maintenance = 3
}

public enum GatePassStatus
{
    Pending = 1,
    Approved = 2,
    Used = 3,
    Rejected = 4
}

public sealed record VehicleGpsLocation(
    string GpsDeviceId,
    decimal Latitude,
    decimal Longitude,
    decimal SpeedKph,
    DateTimeOffset RecordedAtUtc,
    string ProviderName);

/// <summary>
/// Authorized GPS provider contract for school/coaching transport vehicles (FR-CAMP-002).
/// </summary>
public interface IGpsTelemetryProvider
{
    string ProviderName { get; }
    Task<VehicleGpsLocation> GetLatestLocationAsync(string gpsDeviceId, CancellationToken ct = default);
}

public static class CampusModuleInfo
{
    public const string Name = "Campus";
    public const string TargetRelease = "R8";
}
