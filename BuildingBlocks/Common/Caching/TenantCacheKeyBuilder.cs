using System.Text.RegularExpressions;
using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.BuildingBlocks.Domain.Exceptions;

namespace EduCore.BuildingBlocks.Application.Caching;

public sealed partial class TenantCacheKeyBuilder(ITenantContext tenantContext, string globalPrefix = "educore:") : ITenantCacheKeyBuilder
{
    [GeneratedRegex("^[a-zA-Z0-9._-]+$", RegexOptions.Compiled)]
    private static partial Regex SafeSegmentRegex();

    public string BuildTenantKey(string scope, string key)
    {
        Guid tenantId = tenantContext.RequireTenantId();
        string safeScope = ValidateSegment(scope, nameof(scope));
        string safeKey = ValidateSegment(key, nameof(key));
        return $"{globalPrefix}t:{tenantId:N}:{safeScope}:{safeKey}";
    }

    public string BuildPlatformKey(string scope, string key)
    {
        string safeScope = ValidateSegment(scope, nameof(scope));
        string safeKey = ValidateSegment(key, nameof(key));
        return $"{globalPrefix}platform:{safeScope}:{safeKey}";
    }

    private static string ValidateSegment(string value, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value) || !SafeSegmentRegex().IsMatch(value))
        {
            throw new DomainException("CACHE_KEY_INVALID", $"Cache key segment '{paramName}' contains disallowed characters.");
        }

        return value;
    }
}
