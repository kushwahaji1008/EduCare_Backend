using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Caching;
using EduCare.BuildingBlocks.Application.Security;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.Modules.Identity.Contracts;
using EduCare.Modules.Identity.Domain;
using EduCare.Modules.Identity.Persistence;
using EduCare.Modules.Identity.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Identity.Services;

public sealed class AuthorizationPolicyContext(IClock clock) : IAuthorizationPolicyContext
{
    public AuthenticatedSessionSnapshot? CurrentSession { get; private set; }

    public void SetSession(AuthenticatedSessionSnapshot? snapshot) => CurrentSession = snapshot;

    public bool HasPermission(string permissionCode)
    {
        if (CurrentSession is null)
        {
            return false;
        }

        if (CurrentSession.MustChangePassword || CurrentSession.MfaSetupRequired)
        {
            return false;
        }

        return CurrentSession.Permissions.Contains(permissionCode, StringComparer.Ordinal);
    }

    public bool HasBranchAccess(Guid branchId)
    {
        if (CurrentSession is null || CurrentSession.MustChangePassword || CurrentSession.MfaSetupRequired)
        {
            return false;
        }

        return CurrentSession.AllBranchesAllowed || CurrentSession.AllowedBranchIds.Contains(branchId);
    }

    public bool HasRecentStepUp(TimeSpan maxAge)
    {
        if (CurrentSession?.LastStepUpAtUtc is not { } lastStepUp)
        {
            return false;
        }

        return clock.UtcNow - lastStepUp <= maxAge;
    }
}

public sealed class SessionAuthService(
    IdentityDbContext db,
    ScopedTenantContext tenantContext,
    ScopedCurrentActor currentActor,
    ITokenGenerator tokenGenerator,
    IClock clock,
    IServiceProvider serviceProvider,
    MfaFeatureOptions mfaOptions) : ISessionAuthenticator
{
    private static readonly TimeSpan PermissionCacheTtl = TimeSpan.FromMinutes(15);

    private sealed record CachedPermissionSnapshot(
        List<string> Roles,
        List<string> Permissions,
        bool AllBranchesAllowed,
        List<Guid> AllowedBranchIds,
        bool MfaSetupRequired);

    private static string TenantPermVersionKey(Guid tenantId) => $"perms-ver:{tenantId:D}";
    private static string UserPermCacheKey(Guid userId, Guid tenantId, string version) => $"perms:{userId:D}:{tenantId:D}:v{version}";

    public async Task InvalidateUserPermissionsAsync(Guid userId, Guid tenantId, CancellationToken cancellationToken = default)
    {
        var cache = serviceProvider.GetService<IDistributedCacheService>();
        if (cache is null) { return; }

        string ver = await cache.GetAsync<string>(TenantPermVersionKey(tenantId), cancellationToken) ?? "1";
        await cache.RemoveAsync(UserPermCacheKey(userId, tenantId, ver), cancellationToken);
        await cache.RemoveAsync($"perms:{userId:D}:{tenantId:D}", cancellationToken);
    }

    public async Task InvalidateTenantPermissionsAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        var cache = serviceProvider.GetService<IDistributedCacheService>();
        if (cache is null) { return; }

        string nextVer = Guid.NewGuid().ToString("N");
        await cache.SetAsync(TenantPermVersionKey(tenantId), nextVer, TimeSpan.FromDays(30), cancellationToken);
    }

    public Task<AuthenticatedSessionSnapshot?> AuthenticateSessionTokenAsync(
        string rawSessionToken,
        CancellationToken cancellationToken = default)
        => AuthenticateWithClientAsync(rawSessionToken, null, cancellationToken);

    public async Task<AuthenticatedSessionSnapshot?> AuthenticateWithClientAsync(
        string rawSessionToken,
        string? remoteIp,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawSessionToken))
        {
            return null;
        }

        string tokenHash = tokenGenerator.HashTokenSha256(rawSessionToken);
        DateTimeOffset now = clock.UtcNow;

        var session = await db.UserSessions
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.SessionTokenHash == tokenHash, cancellationToken);

        if (session is null
            || session.User is null
            || !session.User.IsActive
            || session.RevokedAtUtc is not null
            || session.ExpiresAtUtc <= now)
        {
            return null;
        }

        // Idle timeout enforcement
        int idleMinutes = 30;
        if (session.ActiveTenantId.HasValue)
        {
            tenantContext.SetVerifiedTenant(session.ActiveTenantId.Value, session.ActiveBranchId);
            currentActor.SetActor(session.UserId, "user", isAuthenticated: true);
        }
        else if (session.IsPlatformMode && IsPlatformAccount(session.User))
        {
            tenantContext.SetPlatformScope();
            currentActor.SetActor(session.UserId, "platform-admin", isAuthenticated: true);
        }
        else
        {
            tenantContext.Clear();
            currentActor.SetActor(session.UserId, "user", isAuthenticated: true);
        }

        var roles = new HashSet<string>(StringComparer.Ordinal);
        var permissions = new HashSet<string>(StringComparer.Ordinal);
        bool allBranchesAllowed = false;
        var allowedBranchIds = new HashSet<Guid>();

        bool mfaSetupRequired = session.MfaSetupRequired;

        if (session.ActiveTenantId.HasValue)
        {
            Guid tenantId = session.ActiveTenantId.Value;
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

            var policy = await db.SecurityPolicies.AsNoTracking()
                .FirstOrDefaultAsync(p => p.TenantId == tenantId, cancellationToken);
            if (policy is not null)
            {
                idleMinutes = Math.Clamp(policy.SessionIdleTimeoutMinutes, 5, 240);
                if (remoteIp is not null && !IdentityDomainRules.IsIpAllowed(remoteIp, policy.IpAllowlistCidrs))
                {
                    tenantContext.Clear();
                    currentActor.SetActor(null, "anonymous", isAuthenticated: false);
                    return null;
                }
            }

            if (now - session.LastSeenAtUtc > TimeSpan.FromMinutes(idleMinutes))
            {
                session.RevokedAtUtc = now;
                session.RevokedReason = "idle_timeout";
                await db.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);
                tenantContext.Clear();
                currentActor.SetActor(null, "anonymous", isAuthenticated: false);
                return null;
            }

            var cache = serviceProvider.GetService<IDistributedCacheService>();
            string cacheVer = "1";
            CachedPermissionSnapshot? cachedPerms = null;
            if (cache is not null)
            {
                cacheVer = await cache.GetAsync<string>(TenantPermVersionKey(tenantId), cancellationToken) ?? "1";
                cachedPerms = await cache.GetAsync<CachedPermissionSnapshot>(UserPermCacheKey(session.UserId, tenantId, cacheVer), cancellationToken);
            }

            if (cachedPerms is not null)
            {
                foreach (string r in cachedPerms.Roles) { roles.Add(r); }
                foreach (string p in cachedPerms.Permissions) { permissions.Add(p); }
                allBranchesAllowed = cachedPerms.AllBranchesAllowed;
                foreach (Guid bid in cachedPerms.AllowedBranchIds) { allowedBranchIds.Add(bid); }
                mfaSetupRequired = mfaOptions.Enabled && cachedPerms.MfaSetupRequired;
                session.MfaSetupRequired = mfaSetupRequired;
            }
            else
            {
                var membership = await db.UserTenantMemberships
                    .AsNoTracking()
                    .Include(m => m.Roles)
                        .ThenInclude(ur => ur.Role!)
                            .ThenInclude(r => r.RolePermissions)
                                .ThenInclude(rp => rp.Permission)
                    .Include(m => m.BranchAccesses)
                    .FirstOrDefaultAsync(m =>
                        m.UserId == session.UserId
                        && m.TenantId == tenantId
                        && m.IsActive,
                        cancellationToken);

                if (membership is null)
                {
                    // Membership revoked since session creation: fail closed immediately
                    tenantContext.Clear();
                    currentActor.SetActor(null, "anonymous", isAuthenticated: false);
                    return null;
                }

                bool hasPrivilegedRole = false;
                var roleIds = new List<Guid>(membership.Roles.Count);
                foreach (var ur in membership.Roles)
                {
                    if (ur.Role is null) { continue; }
                    roleIds.Add(ur.Role.Id);
                    roles.Add(ur.Role.Code);
                    if (ur.Role.IsPrivileged) { hasPrivilegedRole = true; }
                    foreach (var rp in ur.Role.RolePermissions)
                    {
                        if (rp.Permission is not null && !rp.Permission.Code.StartsWith("platform.", StringComparison.Ordinal))
                        {
                            permissions.Add(rp.Permission.Code);
                        }
                    }
                }

                if (roleIds.Count > 0)
                {
                    var roleOverrides = await db.TenantRolePermissionOverrides
                        .AsNoTracking()
                        .Include(o => o.Permission)
                        .Where(o => o.TenantId == tenantId && roleIds.Contains(o.RoleId))
                        .ToListAsync(cancellationToken);

                    foreach (var ov in roleOverrides)
                    {
                        if (ov.Permission is null || ov.Permission.Code.StartsWith("platform.", StringComparison.Ordinal)) { continue; }
                        if (string.Equals(ov.Effect, "Allow", StringComparison.OrdinalIgnoreCase)) { permissions.Add(ov.Permission.Code); }
                        else if (string.Equals(ov.Effect, "Deny", StringComparison.OrdinalIgnoreCase)) { permissions.Remove(ov.Permission.Code); }
                    }
                }

                var userOverrides = await db.UserPermissionOverrides
                    .AsNoTracking()
                    .Include(o => o.Permission)
                    .Where(o => o.TenantId == tenantId && o.MembershipId == membership.Id)
                    .ToListAsync(cancellationToken);

                foreach (var ov in userOverrides)
                {
                    if (ov.Permission is null || ov.Permission.Code.StartsWith("platform.", StringComparison.Ordinal)) { continue; }
                    if (string.Equals(ov.Effect, "Allow", StringComparison.OrdinalIgnoreCase)) { permissions.Add(ov.Permission.Code); }
                    else if (string.Equals(ov.Effect, "Deny", StringComparison.OrdinalIgnoreCase)) { permissions.Remove(ov.Permission.Code); }
                }

                bool hasMfa = await db.UserMfaMethods.AsNoTracking()
                    .AnyAsync(m => m.UserId == session.UserId && m.MethodType == "Totp" && m.IsEnabled, cancellationToken);
                bool policyRequiresAll = policy?.RequireMfaForAllUsers ?? false;
                mfaSetupRequired = mfaOptions.Enabled && !hasMfa && (hasPrivilegedRole || policyRequiresAll);
                session.MfaSetupRequired = mfaSetupRequired;

                foreach (var ba in membership.BranchAccesses)
                {
                    if (ba.IsAllBranches) { allBranchesAllowed = true; }
                    else if (ba.BranchId.HasValue) { allowedBranchIds.Add(ba.BranchId.Value); }
                }

                if (cache is not null)
                {
                    await cache.SetAsync(
                        UserPermCacheKey(session.UserId, tenantId, cacheVer),
                        new CachedPermissionSnapshot(roles.ToList(), permissions.ToList(), allBranchesAllowed, allowedBranchIds.ToList(), mfaSetupRequired),
                        PermissionCacheTtl,
                        cancellationToken);
                }
            }

            session.LastSeenAtUtc = now;
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        else
        {
            if (now - session.LastSeenAtUtc > TimeSpan.FromMinutes(idleMinutes))
            {
                session.RevokedAtUtc = now;
                session.RevokedReason = "idle_timeout";
                await db.SaveChangesAsync(cancellationToken);
                tenantContext.Clear();
                currentActor.SetActor(null, "anonymous", isAuthenticated: false);
                return null;
            }

            session.LastSeenAtUtc = now;
            await db.SaveChangesAsync(cancellationToken);

            if (session.IsPlatformMode && IsPlatformAccount(session.User))
            {
                string platformRoleCode = ResolvePlatformRoleCode(session.User)!;
                roles.Add(platformRoleCode);

                var platformRole = await db.Roles
                    .AsNoTracking()
                    .Include(r => r.RolePermissions).ThenInclude(rp => rp.Permission)
                    .FirstOrDefaultAsync(r => r.TenantId == null && r.Code == platformRoleCode, cancellationToken);

                if (platformRole is not null)
                {
                    foreach (var rp in platformRole.RolePermissions)
                    {
                        if (rp.Permission is not null)
                        {
                            permissions.Add(rp.Permission.Code);
                        }
                    }

                    bool hasMfa = await db.UserMfaMethods.AsNoTracking()
                        .AnyAsync(m => m.UserId == session.UserId && m.MethodType == "Totp" && m.IsEnabled, cancellationToken);
                    mfaSetupRequired = mfaOptions.Enabled && !hasMfa && platformRole.IsPrivileged;
                    if (session.MfaSetupRequired != mfaSetupRequired)
                    {
                        session.MfaSetupRequired = mfaSetupRequired;
                        await db.SaveChangesAsync(cancellationToken);
                    }
                }

                allBranchesAllowed = true;
            }
        }

        return new AuthenticatedSessionSnapshot(
            SessionId: session.Id,
            UserId: session.UserId,
            Email: session.User.Email,
            FullName: session.User.FullName,
            IsPlatformSuperAdmin: session.User.IsPlatformSuperAdmin || string.Equals(session.User.PlatformRoleCode, RoleCodes.PlatformSuperAdmin, StringComparison.OrdinalIgnoreCase),
            IsPlatformSupportAgent: session.User.IsPlatformSupportAgent || string.Equals(session.User.PlatformRoleCode, RoleCodes.PlatformSupport, StringComparison.OrdinalIgnoreCase),
            IsPlatformMode: session.IsPlatformMode,
            ActiveTenantId: session.ActiveTenantId,
            ActiveBranchId: session.ActiveBranchId,
            MfaVerified: session.MfaVerified,
            MfaSetupRequired: mfaSetupRequired,
            LastStepUpAtUtc: session.LastStepUpAtUtc,
            Roles: roles,
            Permissions: permissions,
            AllBranchesAllowed: allBranchesAllowed,
            AllowedBranchIds: allowedBranchIds,
            MustChangePassword: session.User.MustChangePassword,
            PlatformRoleCode: ResolvePlatformRoleCode(session.User));
    }

    public static bool IsPlatformAccount(User user) =>
        user.IsPlatformSuperAdmin
        || user.IsPlatformSupportAgent
        || RoleCodes.IsPlatformRole(user.PlatformRoleCode);

    public static string? ResolvePlatformRoleCode(User user)
    {
        if (RoleCodes.IsPlatformRole(user.PlatformRoleCode))
        {
            return user.PlatformRoleCode;
        }

        if (user.IsPlatformSuperAdmin)
        {
            return RoleCodes.PlatformSuperAdmin;
        }

        if (user.IsPlatformSupportAgent)
        {
            return RoleCodes.PlatformSupport;
        }

        return null;
    }

    public async Task<(string RawSessionToken, string RawRefreshToken, UserSession Session)> IssueSessionAsync(
        User user,
        Guid? activeTenantId,
        Guid? activeBranchId,
        bool isPlatformMode,
        bool mfaVerified,
        bool mfaSetupRequired,
        string deviceLabel,
        string? userAgent,
        string? remoteIp,
        TimeSpan lifetime,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = clock.UtcNow;
        string rawSession = tokenGenerator.GenerateOpaqueToken(32);
        string rawRefresh = tokenGenerator.GenerateOpaqueToken(48);

        var session = new UserSession
        {
            UserId = user.Id,
            SessionTokenHash = tokenGenerator.HashTokenSha256(rawSession),
            ActiveTenantId = activeTenantId,
            ActiveBranchId = activeBranchId,
            IsPlatformMode = isPlatformMode,
            MfaVerified = mfaVerified,
            MfaSetupRequired = mfaSetupRequired,
            LastStepUpAtUtc = mfaVerified ? now : null,
            DeviceLabel = string.IsNullOrWhiteSpace(deviceLabel) ? "Web browser" : deviceLabel[..Math.Min(160, deviceLabel.Length)],
            UserAgentHash = string.IsNullOrWhiteSpace(userAgent) ? null : tokenGenerator.HashValueSha256(userAgent),
            IpAddressHash = string.IsNullOrWhiteSpace(remoteIp) ? null : tokenGenerator.HashValueSha256(remoteIp),
            CreatedAtUtc = now,
            LastSeenAtUtc = now,
            ExpiresAtUtc = now.Add(lifetime)
        };
        db.UserSessions.Add(session);

        var refresh = new RefreshToken
        {
            SessionId = session.Id,
            UserId = user.Id,
            FamilyId = Guid.CreateVersion7(),
            TokenHash = tokenGenerator.HashTokenSha256(rawRefresh),
            ExpiresAtUtc = now.AddDays(14),
            CreatedAtUtc = now
        };
        db.RefreshTokens.Add(refresh);

        await db.SaveChangesAsync(cancellationToken);
        return (rawSession, rawRefresh, session);
    }

    /// <summary>
    /// Rotates refresh token and implements reuse detection (SEC-IAM-005):
    /// presenting an already-consumed refresh token immediately revokes the entire token
    /// family and its backing session.
    /// </summary>
    public async Task<(bool Ok, bool ReuseDetected, string? NewSessionToken, string? NewRefreshToken, Guid? UserId, Guid? TenantId)>
        RotateRefreshTokenAsync(string rawRefreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            return (false, false, null, null, null, null);
        }

        string hash = tokenGenerator.HashTokenSha256(rawRefreshToken);
        DateTimeOffset now = clock.UtcNow;

        var token = await db.RefreshTokens.FirstOrDefaultAsync(rt => rt.TokenHash == hash, cancellationToken);
        if (token is null)
        {
            return (false, false, null, null, null, null);
        }

        // Reuse detection: token already consumed -> revoke entire family & backing session!
        if (token.ConsumedAtUtc is not null)
        {
            await RevokeFamilyAndSessionAsync(token.FamilyId, token.SessionId, "refresh_token_reuse_detected", now, cancellationToken);
            return (false, true, null, null, token.UserId, null);
        }

        if (token.RevokedAtUtc is not null || token.ExpiresAtUtc <= now)
        {
            return (false, false, null, null, token.UserId, null);
        }

        var session = await db.UserSessions
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.Id == token.SessionId, cancellationToken);

        if (session is null || session.RevokedAtUtc is not null || session.User is null || !session.User.IsActive)
        {
            return (false, false, null, null, token.UserId, null);
        }

        string newRawSession = tokenGenerator.GenerateOpaqueToken(32);
        string newRawRefresh = tokenGenerator.GenerateOpaqueToken(48);

        var replacement = new RefreshToken
        {
            SessionId = session.Id,
            UserId = session.UserId,
            FamilyId = token.FamilyId,
            TokenHash = tokenGenerator.HashTokenSha256(newRawRefresh),
            ExpiresAtUtc = now.AddDays(14),
            CreatedAtUtc = now
        };
        db.RefreshTokens.Add(replacement);

        token.ConsumedAtUtc = now;
        token.ReplacedByTokenId = replacement.Id;

        session.SessionTokenHash = tokenGenerator.HashTokenSha256(newRawSession);
        session.LastSeenAtUtc = now;
        session.ExpiresAtUtc = now.AddHours(24);

        await db.SaveChangesAsync(cancellationToken);
        return (true, false, newRawSession, newRawRefresh, session.UserId, session.ActiveTenantId);
    }

    public async Task RevokeSessionAsync(Guid sessionId, string reason, CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = clock.UtcNow;
        var session = await db.UserSessions.FirstOrDefaultAsync(s => s.Id == sessionId, cancellationToken);
        if (session is not null && session.RevokedAtUtc is null)
        {
            session.RevokedAtUtc = now;
            session.RevokedReason = reason;
        }

        var tokens = await db.RefreshTokens
            .Where(rt => rt.SessionId == sessionId && rt.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);
        foreach (var rt in tokens)
        {
            rt.RevokedAtUtc = now;
            rt.RevokedReason = reason;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RevokeAllUserSessionsAsync(Guid userId, string reason, CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = clock.UtcNow;
        var sessions = await db.UserSessions
            .Where(s => s.UserId == userId && s.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);
        foreach (var s in sessions)
        {
            s.RevokedAtUtc = now;
            s.RevokedReason = reason;
        }

        var tokens = await db.RefreshTokens
            .Where(rt => rt.UserId == userId && rt.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);
        foreach (var rt in tokens)
        {
            rt.RevokedAtUtc = now;
            rt.RevokedReason = reason;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task RevokeFamilyAndSessionAsync(
        Guid familyId,
        Guid sessionId,
        string reason,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var familyTokens = await db.RefreshTokens
            .Where(rt => rt.FamilyId == familyId && rt.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);
        foreach (var rt in familyTokens)
        {
            rt.RevokedAtUtc = now;
            rt.RevokedReason = reason;
        }

        var session = await db.UserSessions.FirstOrDefaultAsync(s => s.Id == sessionId, cancellationToken);
        if (session is not null && session.RevokedAtUtc is null)
        {
            session.RevokedAtUtc = now;
            session.RevokedReason = reason;
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
