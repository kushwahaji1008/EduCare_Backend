namespace EduCore.BuildingBlocks.Common.Guards;

public static class Guard
{
    public static string AgainstNullOrWhiteSpace(string? value, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException($"Value '{paramName}' cannot be null or whitespace.", paramName);
        }

        return value.Trim();
    }

    public static Guid AgainstEmptyGuid(Guid value, string paramName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException($"Identifier '{paramName}' cannot be empty.", paramName);
        }

        return value;
    }

    public static decimal AgainstNegative(decimal value, string paramName)
    {
        if (value < 0m)
        {
            throw new ArgumentOutOfRangeException(paramName, value, $"Monetary/numeric value '{paramName}' cannot be negative.");
        }

        return value;
    }

    public static decimal AgainstNonPositive(decimal value, string paramName)
    {
        if (value <= 0m)
        {
            throw new ArgumentOutOfRangeException(paramName, value, $"Monetary/numeric value '{paramName}' must be positive.");
        }

        return value;
    }
}

public static class TelemetryNames
{
    public const string ActivitySourceName = "EduCore.Platform";
    public const string MeterName = "EduCore.Metrics";
    public const string CorrelationIdHeader = "X-Correlation-Id";
    public const string CorrelationIdTag = "educore.correlation_id";
    public const string TenantIdTag = "educore.tenant_id";
}
