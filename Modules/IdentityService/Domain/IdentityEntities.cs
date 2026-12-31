using System.Text.Json.Serialization;

namespace EduCare.Modules.Identity.Domain;

public sealed class User
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public string Email { get; set; } = string.Empty;
    public string NormalizedEmail { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string PasswordHash { get; set; } = string.Empty;
    public bool IsEmailVerified { get; set; }
    public DateTimeOffset? EmailVerifiedAtUtc { get; set; }
    public bool IsActive { get; set; } = true;
    public bool MustChangePassword { get; set; }
    public bool IsPlatformSuperAdmin { get; set; }
    public bool IsPlatformSupportAgent { get; set; }
    public string? PlatformRoleCode { get; set; }
    public int FailedLoginCount { get; set; }
    public DateTimeOffset? LockoutEndsAtUtc { get; set; }
    public DateTimeOffset? LastLoginAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class EmailVerificationToken
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid UserId { get; set; }
    public Guid? TenantId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public DateTimeOffset? UsedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

/// <summary>
/// Pre-tenant salted SHA-256 email OTP required before institution registration can create
/// a user account, tenant, or authenticated session (FR-PLT-001, SEC-IAM-006).
/// </summary>
public sealed class RegistrationEmailOtp
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public string NormalizedEmail { get; set; } = string.Empty;
    public string OtpSalt { get; set; } = string.Empty;
    public string OtpHash { get; set; } = string.Empty;
    public int AttemptCount { get; set; }
    public int MaxAttempts { get; set; } = 5;
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public DateTimeOffset? ConsumedAtUtc { get; set; }
    public DateTimeOffset? RevokedAtUtc { get; set; }
    public string? IpAddressHash { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class PasswordResetToken
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public DateTimeOffset? UsedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class UserMfaMethod
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid UserId { get; set; }
    public string MethodType { get; set; } = "Totp";
    public string EncryptedSecret { get; set; } = string.Empty;
    public bool IsVerified { get; set; }
    public bool IsEnabled { get; set; }
    public long? LastUsedTimeStep { get; set; }
    public DateTimeOffset? VerifiedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class UserMfaRecoveryCode
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid UserId { get; set; }
    public string CodeHash { get; set; } = string.Empty;
    public DateTimeOffset? UsedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class UserTenantMembership
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid UserId { get; set; }
    public Guid TenantId { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsDefault { get; set; }
    public DateTimeOffset JoinedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    [JsonIgnore]
    public User? User { get; set; }
    public ICollection<UserRole> Roles { get; init; } = [];
    public ICollection<UserBranchAccess> BranchAccesses { get; init; } = [];
}

public sealed class Role
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid? TenantId { get; set; } // NULL for global least-privilege system templates
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsSystem { get; set; }
    public bool IsPrivileged { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    public ICollection<RolePermission> RolePermissions { get; init; } = [];
}

#pragma warning disable CA1711 // Matches SRS §10.2 Permissions / RolePermissions entity catalogue
public sealed class Permission
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public string Code { get; set; } = string.Empty;
    public string Module { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

public sealed class RolePermission
{
    public Guid RoleId { get; set; }
    public Guid PermissionId { get; set; }

    [JsonIgnore]
    public Role? Role { get; set; }
    public Permission? Permission { get; set; }
}
#pragma warning restore CA1711

public sealed class UserRole
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid MembershipId { get; set; }
    public Guid RoleId { get; set; }
    public DateTimeOffset AssignedAtUtc { get; set; }
    public Guid? AssignedByUserId { get; set; }

    [JsonIgnore]
    public UserTenantMembership? Membership { get; set; }
    [JsonIgnore]
    public Role? Role { get; set; }
}

public sealed class UserBranchAccess
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid MembershipId { get; set; }
    public Guid? BranchId { get; set; }
    public bool IsAllBranches { get; set; }
    public DateTimeOffset GrantedAtUtc { get; set; }

    [JsonIgnore]
    public UserTenantMembership? Membership { get; set; }
}

/// <summary>
/// Tenant-scoped permission override on any role (including immutable global system role templates),
/// allowing a TenantOwner to decide exact feature/permission access for their own tenant only.
/// </summary>
public sealed class TenantRolePermissionOverride
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid RoleId { get; set; }
    public Guid PermissionId { get; set; }
    public string Effect { get; set; } = "Allow"; // "Allow" or "Deny"
    public Guid UpdatedByUserId { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    [JsonIgnore]
    public Role? Role { get; set; }
    public Permission? Permission { get; set; }
}

/// <summary>
/// Tenant-scoped per-user permission override (Allow/Deny) allowing a TenantOwner to grant
/// or revoke specific options for an individual member strictly within their own tenant.
/// Explicit Deny always overrides role grants; platform.* permissions are strictly blocked.
/// </summary>
public sealed class UserPermissionOverride
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid MembershipId { get; set; }
    public Guid PermissionId { get; set; }
    public string Effect { get; set; } = "Allow"; // "Allow" or "Deny"
    public Guid UpdatedByUserId { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    [JsonIgnore]
    public UserTenantMembership? Membership { get; set; }
    public Permission? Permission { get; set; }
}

/// <summary>
/// Tenant-scoped hashed API key for authorized external integrations (FR-IAM / API security).
/// Plaintext key is shown exactly once on creation and never persisted.
/// </summary>
public sealed class TenantApiKey
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string KeyPrefix { get; set; } = string.Empty;
    public string KeyHash { get; set; } = string.Empty;
    public string ScopesCsv { get; set; } = string.Empty;
    public DateTimeOffset? ExpiresAtUtc { get; set; }
    public DateTimeOffset? RevokedAtUtc { get; set; }
    public DateTimeOffset? LastUsedAtUtc { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class SecurityPolicy
{
    public Guid TenantId { get; init; }
    public bool RequireMfaForPrivilegedRoles { get; set; } = true;
    public bool RequireMfaForAllUsers { get; set; }
    public int SessionIdleTimeoutMinutes { get; set; } = 30;
    public int SessionMaxLifetimeHours { get; set; } = 24;
    public int MaxFailedLoginAttempts { get; set; } = 5;
    public int LockoutDurationMinutes { get; set; } = 15;
    public int StepUpWindowMinutes { get; set; } = 10;
    public int MinPasswordLength { get; set; } = 8;
    public string? IpAllowlistCidrs { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class UserSession
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid UserId { get; set; }
    public string SessionTokenHash { get; set; } = string.Empty;
    public Guid? ActiveTenantId { get; set; }
    public Guid? ActiveBranchId { get; set; }
    public bool IsPlatformMode { get; set; }
    public bool MfaVerified { get; set; }
    public bool MfaSetupRequired { get; set; }
    public DateTimeOffset? LastStepUpAtUtc { get; set; }
    public string DeviceLabel { get; set; } = "Web browser";
    public string? UserAgentHash { get; set; }
    public string? IpAddressHash { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset LastSeenAtUtc { get; set; }
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public DateTimeOffset? RevokedAtUtc { get; set; }
    public string? RevokedReason { get; set; }

    [JsonIgnore]
    public User? User { get; set; }
}

public sealed class RefreshToken
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid SessionId { get; set; }
    public Guid UserId { get; set; }
    public Guid FamilyId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public DateTimeOffset? ConsumedAtUtc { get; set; }
    public Guid? ReplacedByTokenId { get; set; }
    public DateTimeOffset? RevokedAtUtc { get; set; }
    public string? RevokedReason { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
