namespace EduCare.Modules.Identity.Models;

public sealed record CreateMemberAccountRequest(
    string FullName,
    string Email,
    string RoleCode,
    string? Phone = null,
    bool IsAllBranches = false,
    IReadOnlyList<Guid>? BranchIds = null);

public sealed record CreateRoleRequest(string Code, string Name, string Description, bool IsPrivileged, IReadOnlyList<string> PermissionCodes);

public sealed record UpdateRoleRequest(string Name, string Description, bool IsPrivileged);

public sealed record UpdateRolePermissionsRequest(IReadOnlyList<string> PermissionCodes);

public sealed record UserPermissionOverrideItem(string PermissionCode, string Effect);

public sealed record UpdateMemberPermissionsRequest(IReadOnlyList<UserPermissionOverrideItem> Overrides);

public sealed record AssignMemberRolesRequest(IReadOnlyList<string> RoleCodes);

public sealed record AssignMemberBranchesRequest(bool IsAllBranches, IReadOnlyList<Guid> BranchIds);

public sealed record SetMemberStatusRequest(bool IsActive);

public sealed record CreateApiKeyRequest(string Name, IReadOnlyList<string> Scopes, DateTimeOffset? ExpiresAtUtc);

public sealed record UpdateSecurityPolicyRequest(
    bool RequireMfaForPrivilegedRoles,
    bool RequireMfaForAllUsers,
    int SessionIdleTimeoutMinutes,
    int SessionMaxLifetimeHours,
    int MaxFailedLoginAttempts,
    int LockoutDurationMinutes,
    int StepUpWindowMinutes,
    int MinPasswordLength = 8,
    string? IpAllowlistCidrs = null);
