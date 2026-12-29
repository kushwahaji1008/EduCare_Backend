namespace EduCore.BuildingBlocks.Domain.Exceptions;

public class DomainException : Exception
{
    public string ErrorCode { get; }

    public DomainException(string errorCode, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        ErrorCode = errorCode;
    }
}

public sealed class TenantContextMissingException : DomainException
{
    public TenantContextMissingException(string message = "An active verified tenant context is required for this operation.")
        : base("TENANT_CONTEXT_MISSING", message)
    {
    }
}

public sealed class ConfigurationMissingException : DomainException
{
    public string ConfigurationKey { get; }

    public ConfigurationMissingException(string configurationKey, string message)
        : base("CONFIGURATION_MISSING", message)
    {
        ConfigurationKey = configurationKey;
    }
}
