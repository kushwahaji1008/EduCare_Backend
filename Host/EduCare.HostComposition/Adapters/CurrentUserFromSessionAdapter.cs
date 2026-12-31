using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.Modules.Identity.Contracts;

namespace EduCare.HostComposition.Adapters;

/// <summary>
/// Cross-module adapter bridging IdentityService's IAuthorizationPolicyContext to
/// BuildingBlocks.Abstractions.Security.ICurrentUser so zero module references IdentityService.
/// </summary>
public sealed class CurrentUserFromSessionAdapter(IAuthorizationPolicyContext authz) : ICurrentUser
{
    public bool IsAuthenticated => authz.CurrentSession is not null;
    public Guid? UserId => authz.CurrentSession?.UserId;
    public string? Email => authz.CurrentSession?.Email;
    public Guid? ActiveTenantId => authz.CurrentSession?.ActiveTenantId;
    public Guid? ActiveBranchId => authz.CurrentSession?.ActiveBranchId;
    public bool IsPlatformMode => authz.CurrentSession?.IsPlatformMode ?? false;
    public IReadOnlyCollection<string> Roles => authz.CurrentSession?.Roles ?? [];
    public IReadOnlyCollection<string> Permissions => authz.CurrentSession?.Permissions ?? [];
    public bool HasPermission(string permissionCode) => authz.HasPermission(permissionCode);
    public bool HasBranchAccess(Guid branchId) => authz.HasBranchAccess(branchId);
    public bool HasRecentStepUp(TimeSpan maxAge) => authz.HasRecentStepUp(maxAge);
}
