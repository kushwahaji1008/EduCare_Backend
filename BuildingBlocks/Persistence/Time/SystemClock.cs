using EduCore.BuildingBlocks.Domain.Abstractions;

namespace EduCore.BuildingBlocks.Infrastructure.Time;

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;

    public DateTimeOffset ToLocalTime(DateTimeOffset utcInstant, string timeZoneId)
    {
        DateTimeOffset normalizedUtc = utcInstant.ToUniversalTime();
        if (string.IsNullOrWhiteSpace(timeZoneId) || string.Equals(timeZoneId, "UTC", StringComparison.OrdinalIgnoreCase))
        {
            return normalizedUtc;
        }

        TimeZoneInfo tz = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        return TimeZoneInfo.ConvertTime(normalizedUtc, tz);
    }
}
