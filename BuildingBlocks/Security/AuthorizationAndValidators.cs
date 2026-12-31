using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Domain.Exceptions;

namespace EduCare.BuildingBlocks.Security;

public sealed class PermissionAuthorizer : IPermissionAuthorizer
{
    public bool IsAuthorized(ICurrentUser user, string permissionCode, Guid? branchId = null)
    {
        if (!user.IsAuthenticated || !user.HasPermission(permissionCode))
        {
            return false;
        }

        return !branchId.HasValue || user.HasBranchAccess(branchId.Value);
    }
}

public sealed class SecretConfigurationValidator : ISecretConfigurationValidator
{
    public void ValidateRequired(string sectionName, params (string EnvKey, string? Value)[] keys)
    {
        var missing = keys.Where(k => string.IsNullOrWhiteSpace(k.Value)).Select(k => k.EnvKey).ToList();
        if (missing.Count > 0)
        {
            throw new ConfigurationMissingException(
                sectionName,
                $"Section '{sectionName}' is missing required environment variable(s): {string.Join(", ", missing)}. See .env.example.");
        }
    }
}

public sealed class TenantOwnershipResourceAuthorizer : IResourceAuthorizer<Guid>
{
    public Task<bool> CanAccessAsync(ICurrentUser user, Guid resourceTenantId, string action, CancellationToken cancellationToken = default) =>
        Task.FromResult(user.IsAuthenticated && (user.IsPlatformMode || user.ActiveTenantId == resourceTenantId));
}
