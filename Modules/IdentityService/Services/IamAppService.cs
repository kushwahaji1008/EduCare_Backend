using System.Net;
using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Ports;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Messaging;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Application.Security;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Identity.Domain;
using EduCare.Modules.Identity.Models;
using EduCare.Modules.Identity.Persistence;
using EduCare.Modules.Identity.Security;
using EduCare.Modules.System.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Identity.Services;

public sealed class IamAppService(
    IAuthorizationPolicyContext authz,
    IdentityDbContext db,
    FoundationDbContext foundationDb,
    IPlatformTenantPort platformService,
    IPasswordHasher passwordHasher,
    ITokenGenerator tokenGenerator,
    IEmailSender emailSender,
    SmtpOptions smtpOptions,
    IConfiguration configuration,
    IAuditEventRecorder audit,
    IClock clock,
    IServiceProvider serviceProvider,
    MfaFeatureOptions mfaOptions)
{
    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckAuthenticated(IAuthorizationPolicyContext ctx, bool allowDuringMfaSetup = false)
    {
        var session = ctx.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired && !allowDuringMfaSetup) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA enrollment required", "Your role requires MFA enrollment before accessing this resource.")); }
        return (session, null);
    }

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckPermission(IAuthorizationPolicyContext ctx, string permissionCode, bool requireTenantScope = false, bool requirePlatformScope = false)
    {
        var (session, err) = CheckAuthenticated(ctx);
        if (err is not null || session is null) { return (null, err); }
        if (requirePlatformScope && !session.IsPlatformMode) { return (null, ServiceOutcome.Fail(403, "PLATFORM_SCOPE_REQUIRED", "Platform scope required", "Switch to Platform Control Plane context to perform this action.")); }
        if (requireTenantScope && !session.ActiveTenantId.HasValue) { return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant scope required", "Select an active institution tenant to perform this action.")); }
        if (!ctx.HasPermission(permissionCode)) { return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'.")); }
        return (session, null);
    }

    public async Task<ServiceOutcome> ListMembersAsync(CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.UsersRead, requireTenantScope: true);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var members = await db.UserTenantMemberships
            .AsNoTracking()
            .Include(m => m.User)
            .Include(m => m.Roles).ThenInclude(ur => ur.Role)
            .Include(m => m.BranchAccesses)
            .Where(m => m.TenantId == tenantId)
            .OrderByDescending(m => m.IsActive)
            .ThenBy(m => m.JoinedAtUtc)
            .Take(100)
            .Select(m => new
            {
                membershipId = m.Id,
                userId = m.UserId,
                email = m.User!.Email,
                fullName = m.User.FullName,
                isActive = m.IsActive,
                mustChangePassword = m.User.MustChangePassword,
                joinedAtUtc = m.JoinedAtUtc,
                roles = m.Roles.Select(r => r.Role!.Code).ToList(),
                isAllBranches = m.BranchAccesses.Any(b => b.IsAllBranches),
                branchIds = m.BranchAccesses.Where(b => b.BranchId != null).Select(b => b.BranchId!.Value).ToList()
            })
            .ToListAsync(cancellationToken);

        return ServiceOutcome.Ok(members);
    }

    public async Task<ServiceOutcome> GetMemberAsync(Guid membershipOrUserId, CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.UsersRead, requireTenantScope: true);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var member = await db.UserTenantMemberships
            .AsNoTracking()
            .Include(m => m.User)
            .Include(m => m.Roles).ThenInclude(ur => ur.Role)
            .Include(m => m.BranchAccesses)
            .FirstOrDefaultAsync(m => m.TenantId == tenantId && (m.Id == membershipOrUserId || m.UserId == membershipOrUserId), cancellationToken);
        if (member is null)
        {
            return ServiceOutcome.Fail(404, "MEMBER_NOT_FOUND", "Not found", "Tenant member not found.");
        }

        return ServiceOutcome.Ok(new
        {
            membershipId = member.Id,
            userId = member.UserId,
            email = member.User!.Email,
            fullName = member.User.FullName,
            phone = member.User.Phone,
            isActive = member.IsActive,
            mustChangePassword = member.User.MustChangePassword,
            joinedAtUtc = member.JoinedAtUtc,
            roles = member.Roles.Select(r => r.Role!.Code).ToList(),
            isAllBranches = member.BranchAccesses.Any(b => b.IsAllBranches),
            branchIds = member.BranchAccesses.Where(b => b.BranchId != null).Select(b => b.BranchId!.Value).ToList()
        });
    }

    public async Task<ServiceOutcome> CreateMemberAccountAsync(CreateMemberAccountRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.UsersManage, requireTenantScope: true);
        if (authErr is not null || session is null) { return authErr!; }

        if (session.IsPlatformMode)
        {
            return ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant scope required", "Switch to an institution tenant to create user accounts.");
        }

        string fullName = (request.FullName ?? string.Empty).Trim();
        string email = (request.Email ?? string.Empty).Trim().ToLowerInvariant();
        string roleCode = (request.RoleCode ?? string.Empty).Trim();

        if (fullName.Length < 2 || fullName.Length > 160)
        {
            return ServiceOutcome.Fail(400, "INVALID_NAME", "Invalid name", "Full name must be between 2 and 160 characters.");
        }

        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@', StringComparison.Ordinal) || email.Length > 256)
        {
            return ServiceOutcome.Fail(400, "INVALID_EMAIL", "Invalid email", "Enter a valid email address.");
        }

        if (RoleCodes.IsPlatformRole(roleCode))
        {
            return ServiceOutcome.Fail(403, "PLATFORM_ROLE_FORBIDDEN", "Access denied", "Platform staff accounts cannot be created through the tenant portal.");
        }

        if (string.Equals(roleCode, RoleCodes.TenantOwner, StringComparison.OrdinalIgnoreCase))
        {
            return ServiceOutcome.Fail(403, "OWNER_ROLE_RESERVED", "Access denied", "TenantOwner accounts can only be created via institution owner registration.");
        }

        if (!smtpOptions.IsConfigured)
        {
            return ServiceOutcome.Fail(
                503,
                "CONFIGURATION_MISSING",
                "Email delivery unavailable",
                $"SMTP is required to email login credentials to newly created users. Missing required environment variables: {string.Join(", ", smtpOptions.GetMissingKeys())}.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        var branchIds = (request.BranchIds ?? []).Distinct().ToList();
        if (!request.IsAllBranches)
        {
            if (branchIds.Count == 0)
            {
                return ServiceOutcome.Fail(400, "BRANCH_REQUIRED", "Branch required", "Select at least one branch or grant access to all branches.");
            }

            foreach (Guid branchId in branchIds)
            {
                if (!await platformService.BranchBelongsToTenantAsync(tenantId, branchId, cancellationToken))
                {
                    return ServiceOutcome.Fail(400, "INVALID_BRANCH", "Invalid branch", "One or more selected branches do not belong to your institution.");
                }
            }
        }

        string normalizedEmail = email.ToUpperInvariant();
        var existingUser = await db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);
        if (existingUser is not null && SessionAuthService.IsPlatformAccount(existingUser))
        {
            return ServiceOutcome.Fail(409, "EMAIL_UNAVAILABLE", "Email unavailable", "This email address cannot be used for a tenant account.");
        }

        string tenantName = "your institution";
        var summaries = await platformService.GetTenantSummariesAsync([tenantId], cancellationToken);
        if (summaries.TryGetValue(tenantId, out var summary) && !string.IsNullOrWhiteSpace(summary.Name))
        {
            tenantName = summary.Name;
        }

        string loginUrl = (configuration["EDUCARE_PUBLIC_WEB_URL"] ?? "http://127.0.0.1:8080").TrimEnd('/');
        DateTimeOffset now = clock.UtcNow;
        bool isExistingAccount = existingUser is not null;
        string? temporaryPassword = null;

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        var role = await db.Roles
            .AsNoTracking()
            .FirstOrDefaultAsync(r =>
                r.Code == roleCode
                && (r.TenantId == tenantId
                    || (r.TenantId == null
                        && !RoleCodes.AllPlatformRoles.Contains(r.Code))),
                cancellationToken);
        if (role is null)
        {
            return ServiceOutcome.Fail(400, "ROLE_NOT_FOUND", "Invalid role", $"Role '{roleCode}' does not exist in your institution.");
        }

        User user;
        if (existingUser is not null)
        {
            bool alreadyMember = await db.UserTenantMemberships
                .AnyAsync(m => m.TenantId == tenantId && m.UserId == existingUser.Id, cancellationToken);
            if (alreadyMember)
            {
                return ServiceOutcome.Fail(409, "MEMBER_ALREADY_EXISTS", "Already exists", "A user with this email is already a member of your institution.");
            }

            user = existingUser;
        }
        else
        {
            temporaryPassword = PasswordPolicy.GenerateTemporaryPassword(16);
            user = new User
            {
                Email = email,
                NormalizedEmail = normalizedEmail,
                FullName = fullName,
                Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
                PasswordHash = passwordHasher.HashPassword(temporaryPassword),
                IsEmailVerified = true,
                EmailVerifiedAtUtc = now,
                IsActive = true,
                MustChangePassword = true,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            db.Users.Add(user);
            await db.SaveChangesAsync(cancellationToken);
        }

        var membership = new UserTenantMembership
        {
            UserId = user.Id,
            TenantId = tenantId,
            IsActive = true,
            IsDefault = !isExistingAccount,
            JoinedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.UserTenantMemberships.Add(membership);
        await db.SaveChangesAsync(cancellationToken);

        db.UserRoles.Add(new UserRole
        {
            TenantId = tenantId,
            MembershipId = membership.Id,
            RoleId = role.Id,
            AssignedAtUtc = now,
            AssignedByUserId = session.UserId
        });

        if (request.IsAllBranches)
        {
            db.UserBranchAccesses.Add(new UserBranchAccess
            {
                TenantId = tenantId,
                MembershipId = membership.Id,
                BranchId = null,
                IsAllBranches = true,
                GrantedAtUtc = now
            });
        }
        else
        {
            foreach (Guid branchId in branchIds)
            {
                db.UserBranchAccesses.Add(new UserBranchAccess
                {
                    TenantId = tenantId,
                    MembershipId = membership.Id,
                    BranchId = branchId,
                    IsAllBranches = false,
                    GrantedAtUtc = now
                });
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        // Send credentials before committing so SMTP failures never leave orphaned accounts
        string safeName = WebUtility.HtmlEncode(user.FullName);
        string safeTenant = WebUtility.HtmlEncode(tenantName);
        string safeEmail = WebUtility.HtmlEncode(user.Email);
        string safeRole = WebUtility.HtmlEncode(role.Name);
        string safeUrl = WebUtility.HtmlEncode(loginUrl);

        if (isExistingAccount)
        {
            await emailSender.SendAsync(new EmailMessage(
                user.Email,
                $"You were added to {tenantName} on EduCare",
                $"<p>Hello {safeName},</p><p>Your existing EduCare account has been granted the <strong>{safeRole}</strong> role at <strong>{safeTenant}</strong>.</p><p>Sign in at <a href=\"{safeUrl}\">{safeUrl}</a> using your email (<code>{safeEmail}</code>) and existing password.</p>",
                $"Hello {user.FullName},\nYou were granted the {role.Name} role at {tenantName}.\nSign in at {loginUrl} with your email ({user.Email}) and existing password.",
                tenantId,
                correlationId), cancellationToken);
        }
        else
        {
            string safePassword = WebUtility.HtmlEncode(temporaryPassword!);
            await emailSender.SendAsync(new EmailMessage(
                user.Email,
                $"Your EduCare account for {tenantName}",
                $"<p>Hello {safeName},</p><p>An account has been created for you at <strong>{safeTenant}</strong> with role <strong>{safeRole}</strong>.</p><p><strong>Login URL:</strong> <a href=\"{safeUrl}\">{safeUrl}</a><br/><strong>Username (Email):</strong> <code>{safeEmail}</code><br/><strong>Temporary Password:</strong> <code>{safePassword}</code></p><p>You will be required to change this temporary password immediately upon your first sign-in (minimum 8 characters with uppercase, lowercase, a digit, and a special character).</p>",
                $"Hello {user.FullName},\nAn account has been created for you at {tenantName} ({role.Name}).\nLogin URL: {loginUrl}\nUsername (Email): {user.Email}\nTemporary Password: {temporaryPassword}\nYou must change this password immediately on first sign-in (minimum 8 characters with uppercase, lowercase, digit, and special character).",
                tenantId,
                correlationId), cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(tenantId, null, session.UserId, "user",
            "iam.member_account_created", "membership", membership.Id.ToString("D"),
            "succeeded", role.Code, correlationId, null,
            JsonSerializer.Serialize(new { targetUserId = user.Id, isExistingAccount, roleCode = role.Code, mustChangePassword = user.MustChangePassword, deliveryStatus = "sent" }),
            cancellationToken: cancellationToken);

        return ServiceOutcome.Created($"/api/v1/users/{membership.Id}", new
        {
            membershipId = membership.Id,
            userId = user.Id,
            email = user.Email,
            fullName = user.FullName,
            roleCode = role.Code,
            isAllBranches = request.IsAllBranches,
            branchIds = request.IsAllBranches ? [] : branchIds,
            isExistingAccount,
            mustChangePassword = user.MustChangePassword,
            deliveryStatus = "sent"
        });
    }

    public async Task<ServiceOutcome> AssignMemberRolesAsync(Guid membershipId, AssignMemberRolesRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.UsersManage, requireTenantScope: true);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var membership = await db.UserTenantMemberships
            .Include(m => m.Roles)
            .FirstOrDefaultAsync(m => m.TenantId == tenantId && m.Id == membershipId, cancellationToken);
        if (membership is null)
        {
            return ServiceOutcome.Fail(404, "MEMBER_NOT_FOUND", "Not found", "Tenant membership not found.");
        }

        var allowedRoles = await db.Roles
            .Where(r => (r.TenantId == null || r.TenantId == tenantId)
                && request.RoleCodes.Contains(r.Code)
                && !RoleCodes.AllPlatformRoles.Contains(r.Code))
            .ToListAsync(cancellationToken);

        // Transactional last-owner protection: never strip TenantOwner from the sole active owner.
        var ownerRole = await db.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.TenantId == null && r.Code == RoleCodes.TenantOwner, cancellationToken);
        if (ownerRole is not null
            && membership.Roles.Any(ur => ur.RoleId == ownerRole.Id)
            && !allowedRoles.Any(r => r.Id == ownerRole.Id))
        {
            int activeOwnerCount = await db.UserRoles.CountAsync(
                ur => ur.TenantId == tenantId && ur.RoleId == ownerRole.Id && ur.Membership!.IsActive,
                cancellationToken);
            if (activeOwnerCount <= 1)
            {
                return ServiceOutcome.Fail(409, "LAST_TENANT_OWNER", "Operation rejected",
                    "Cannot remove the TenantOwner role from the last active owner of this institution.");
            }
        }

        db.UserRoles.RemoveRange(membership.Roles);
        DateTimeOffset now = clock.UtcNow;
        foreach (var role in allowedRoles)
        {
            db.UserRoles.Add(new UserRole
            {
                TenantId = tenantId,
                MembershipId = membership.Id,
                RoleId = role.Id,
                AssignedAtUtc = now,
                AssignedByUserId = session.UserId
            });
        }

        // Enforce immediate MFA requirement on active sessions if promoted to a privileged role without MFA (SEC-IAM-001)
        bool nowPrivileged = allowedRoles.Any(r => r.IsPrivileged);
        bool mfaEnforcedNow = false;
        if (nowPrivileged && mfaOptions.Enabled)
        {
            bool hasMfa = await db.UserMfaMethods.AnyAsync(m => m.UserId == membership.UserId && m.MethodType == "Totp" && m.IsEnabled, cancellationToken);
            if (!hasMfa)
            {
                mfaEnforcedNow = true;
                var activeSessions = await db.UserSessions
                    .Where(s => s.UserId == membership.UserId && s.ActiveTenantId == tenantId && s.RevokedAtUtc == null)
                    .ToListAsync(cancellationToken);
                foreach (var s in activeSessions)
                {
                    s.MfaSetupRequired = true;
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        var sessionAuth = serviceProvider.GetService<SessionAuthService>();
        if (sessionAuth is not null)
        {
            await sessionAuth.InvalidateUserPermissionsAsync(membership.UserId, tenantId, cancellationToken);
        }

        await audit.RecordAsync(tenantId, null, session.UserId, "user",
            "iam.member_roles_updated", "membership", membershipId.ToString("D"), "succeeded",
            null, correlationId, null,
            JsonSerializer.Serialize(new { roles = allowedRoles.Select(r => r.Code), mfaEnforcedNow }), cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new { membershipId, roles = allowedRoles.Select(r => r.Code), mfaSetupRequiredTriggered = mfaEnforcedNow });
    }

    public async Task<ServiceOutcome> AssignMemberBranchesAsync(Guid membershipId, AssignMemberBranchesRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.UsersManage, requireTenantScope: true);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var membership = await db.UserTenantMemberships
            .Include(m => m.BranchAccesses)
            .FirstOrDefaultAsync(m => m.TenantId == tenantId && m.Id == membershipId, cancellationToken);
        if (membership is null)
        {
            return ServiceOutcome.Fail(404, "MEMBER_NOT_FOUND", "Not found", "Tenant membership not found.");
        }

        db.UserBranchAccesses.RemoveRange(membership.BranchAccesses);
        DateTimeOffset now = clock.UtcNow;
        if (request.IsAllBranches)
        {
            db.UserBranchAccesses.Add(new UserBranchAccess
            {
                TenantId = tenantId,
                MembershipId = membership.Id,
                BranchId = null,
                IsAllBranches = true,
                GrantedAtUtc = now
            });
        }
        else
        {
            foreach (Guid branchId in request.BranchIds.Distinct())
            {
                db.UserBranchAccesses.Add(new UserBranchAccess
                {
                    TenantId = tenantId,
                    MembershipId = membership.Id,
                    BranchId = branchId,
                    IsAllBranches = false,
                    GrantedAtUtc = now
                });
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(tenantId, null, session.UserId, "user",
            "iam.member_branches_updated", "membership", membershipId.ToString("D"), "succeeded",
            null, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new { updated = true });
    }

    public async Task<ServiceOutcome> SetMemberStatusAsync(Guid membershipOrUserId, bool isActive, string correlationId, CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.UsersManage, requireTenantScope: true);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var membership = await db.UserTenantMemberships
            .FirstOrDefaultAsync(m => m.TenantId == tenantId && (m.Id == membershipOrUserId || m.UserId == membershipOrUserId), cancellationToken);
        if (membership is null)
        {
            return ServiceOutcome.Fail(404, "MEMBER_NOT_FOUND", "Not found", "Membership not found.");
        }

        if (!isActive && membership.UserId == session.UserId)
        {
            return ServiceOutcome.Fail(400, "CANNOT_DEACTIVATE_SELF", "Not allowed",
                "You cannot deactivate your own active membership.");
        }

        if (!isActive)
        {
            var ownerRole = await db.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.TenantId == null && r.Code == RoleCodes.TenantOwner, cancellationToken);
            if (ownerRole is not null && await db.UserRoles.AnyAsync(ur => ur.TenantId == tenantId && ur.MembershipId == membership.Id && ur.RoleId == ownerRole.Id, cancellationToken))
            {
                int activeOwnerCount = await db.UserRoles.CountAsync(
                    ur => ur.TenantId == tenantId && ur.RoleId == ownerRole.Id && ur.Membership!.IsActive,
                    cancellationToken);
                if (activeOwnerCount <= 1)
                {
                    return ServiceOutcome.Fail(409, "LAST_TENANT_OWNER", "Operation rejected",
                        "Cannot deactivate the last active TenantOwner of this institution.");
                }
            }
        }

        membership.IsActive = isActive;
        membership.UpdatedAtUtc = clock.UtcNow;

        if (!isActive)
        {
            var activeSessions = await db.UserSessions
                .Where(s => s.UserId == membership.UserId && s.ActiveTenantId == tenantId && s.RevokedAtUtc == null)
                .ToListAsync(cancellationToken);
            foreach (var s in activeSessions)
            {
                s.RevokedAtUtc = clock.UtcNow;
                s.RevokedReason = "membership_deactivated";
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        var sessionAuth = serviceProvider.GetService<SessionAuthService>();
        if (sessionAuth is not null)
        {
            await sessionAuth.InvalidateUserPermissionsAsync(membership.UserId, tenantId, cancellationToken);
        }

        await audit.RecordAsync(tenantId, null, session.UserId, "user",
            isActive ? "iam.member_activated" : "iam.member_deactivated",
            "membership", membership.Id.ToString("D"), "succeeded", null, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new { membershipId = membership.Id, isActive, deactivated = !isActive });
    }

    public Task<ServiceOutcome> DeactivateMemberAsync(Guid membershipId, string correlationId, CancellationToken cancellationToken)
        => SetMemberStatusAsync(membershipId, false, correlationId, cancellationToken);

    public async Task<ServiceOutcome> GetMemberPermissionsAsync(Guid membershipId, CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.RolesRead, requireTenantScope: true);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var membership = await db.UserTenantMemberships
            .AsNoTracking()
            .Include(m => m.Roles).ThenInclude(ur => ur.Role!).ThenInclude(r => r.RolePermissions).ThenInclude(rp => rp.Permission)
            .FirstOrDefaultAsync(m => m.TenantId == tenantId && m.Id == membershipId, cancellationToken);
        if (membership is null)
        {
            return ServiceOutcome.Fail(404, "MEMBER_NOT_FOUND", "Not found", "Tenant membership not found.");
        }

        var roleIds = membership.Roles.Where(ur => ur.Role is not null).Select(ur => ur.Role!.Id).ToList();
        var effective = new HashSet<string>(StringComparer.Ordinal);
        var roleBase = new HashSet<string>(StringComparer.Ordinal);

        foreach (var ur in membership.Roles)
        {
            if (ur.Role is null) { continue; }
            foreach (var rp in ur.Role.RolePermissions)
            {
                if (rp.Permission is not null && !rp.Permission.Code.StartsWith("platform.", StringComparison.Ordinal))
                {
                    roleBase.Add(rp.Permission.Code);
                    effective.Add(rp.Permission.Code);
                }
            }
        }

        var roleOverrides = await db.TenantRolePermissionOverrides
            .AsNoTracking()
            .Include(o => o.Permission)
            .Where(o => o.TenantId == tenantId && roleIds.Contains(o.RoleId))
            .ToListAsync(cancellationToken);
        foreach (var ov in roleOverrides)
        {
            if (ov.Permission is null || ov.Permission.Code.StartsWith("platform.", StringComparison.Ordinal)) { continue; }
            if (string.Equals(ov.Effect, "Allow", StringComparison.OrdinalIgnoreCase)) { effective.Add(ov.Permission.Code); }
            else { effective.Remove(ov.Permission.Code); }
        }

        var userOverrides = await db.UserPermissionOverrides
            .AsNoTracking()
            .Include(o => o.Permission)
            .Where(o => o.TenantId == tenantId && o.MembershipId == membershipId)
            .OrderBy(o => o.Permission!.Code)
            .ToListAsync(cancellationToken);

        foreach (var ov in userOverrides)
        {
            if (ov.Permission is null || ov.Permission.Code.StartsWith("platform.", StringComparison.Ordinal)) { continue; }
            if (string.Equals(ov.Effect, "Allow", StringComparison.OrdinalIgnoreCase)) { effective.Add(ov.Permission.Code); }
            else { effective.Remove(ov.Permission.Code); }
        }

        return ServiceOutcome.Ok(new
        {
            membershipId,
            roles = membership.Roles.Select(r => r.Role!.Code).OrderBy(c => c).ToList(),
            roleBasePermissions = roleBase.OrderBy(c => c).ToList(),
            tenantRoleOverrides = roleOverrides.Where(o => o.Permission is not null).Select(o => new { permissionCode = o.Permission!.Code, o.Effect }).ToList(),
            userOverrides = userOverrides.Where(o => o.Permission is not null).Select(o => new { permissionCode = o.Permission!.Code, o.Effect }).ToList(),
            effectivePermissions = effective.OrderBy(c => c).ToList()
        });
    }

    public async Task<ServiceOutcome> UpdateMemberPermissionsAsync(Guid membershipId, UpdateMemberPermissionsRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.RolesManage, requireTenantScope: true);
        if (authErr is not null || session is null) { return authErr!; }

        if (!authz.HasRecentStepUp(TimeSpan.FromMinutes(10)))
        {
            return ServiceOutcome.Fail(403, "STEP_UP_REQUIRED", "Step-up authentication required",
                "Confirm your password and MFA code via /api/v1/auth/step-up before modifying per-user permission overrides.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var membership = await db.UserTenantMemberships
            .Include(m => m.Roles).ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(m => m.TenantId == tenantId && m.Id == membershipId, cancellationToken);
        if (membership is null)
        {
            return ServiceOutcome.Fail(404, "MEMBER_NOT_FOUND", "Not found", "Tenant membership not found.");
        }

        var normalized = (request.Overrides ?? [])
            .Where(o => !string.IsNullOrWhiteSpace(o.PermissionCode))
            .Select(o => new { Code = o.PermissionCode.Trim(), Effect = string.Equals(o.Effect, "Deny", StringComparison.OrdinalIgnoreCase) ? "Deny" : "Allow" })
            .GroupBy(o => o.Code, StringComparer.Ordinal)
            .Select(g => g.Last())
            .ToList();

        if (normalized.Any(o => o.Code.StartsWith("platform.", StringComparison.Ordinal)))
        {
            return ServiceOutcome.Fail(403, "PLATFORM_PERMISSION_FORBIDDEN", "Access denied",
                "Platform control-plane permissions can never be granted or overridden inside a tenant.");
        }

        // Prevent a sole TenantOwner from accidentally locking themselves out of role management
        if (membership.UserId == session.UserId
            && normalized.Any(o => (o.Code == PermissionCodes.RolesManage || o.Code == PermissionCodes.SecurityPolicyManage) && o.Effect == "Deny"))
        {
            return ServiceOutcome.Fail(400, "SELF_LOCKOUT_PREVENTED", "Not allowed",
                "You cannot deny yourself role management or security policy permissions.");
        }

        var codes = normalized.Select(o => o.Code).ToList();
        var permsByCode = await db.Permissions
            .Where(p => codes.Contains(p.Code) && p.Module != "platform")
            .ToDictionaryAsync(p => p.Code, StringComparer.Ordinal, cancellationToken);

        var existing = await db.UserPermissionOverrides
            .Where(o => o.TenantId == tenantId && o.MembershipId == membershipId)
            .ToListAsync(cancellationToken);
        db.UserPermissionOverrides.RemoveRange(existing);

        DateTimeOffset now = clock.UtcNow;
        var saved = new List<object>();
        foreach (var item in normalized)
        {
            if (!permsByCode.TryGetValue(item.Code, out var perm))
            {
                return ServiceOutcome.Fail(400, "UNKNOWN_PERMISSION", "Invalid permission", $"Permission '{item.Code}' does not exist.");
            }

            db.UserPermissionOverrides.Add(new UserPermissionOverride
            {
                TenantId = tenantId,
                MembershipId = membershipId,
                PermissionId = perm.Id,
                Effect = item.Effect,
                UpdatedByUserId = session.UserId,
                UpdatedAtUtc = now
            });
            saved.Add(new { permissionCode = perm.Code, effect = item.Effect });
        }

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        var sessionAuth = serviceProvider.GetService<SessionAuthService>();
        if (sessionAuth is not null)
        {
            await sessionAuth.InvalidateUserPermissionsAsync(membership.UserId, tenantId, cancellationToken);
        }

        await audit.RecordAsync(tenantId, null, session.UserId, "user",
            "iam.member_permissions_overridden", "membership", membershipId.ToString("D"),
            "succeeded", "step_up_verified", correlationId, null,
            JsonSerializer.Serialize(new { overrides = saved }), cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new { membershipId, overrides = saved });
    }

    public async Task<ServiceOutcome> ListRolesAsync(CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.RolesRead, requireTenantScope: true);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var roles = await db.Roles
            .AsNoTracking()
            .Include(r => r.RolePermissions).ThenInclude(rp => rp.Permission)
            .Where(r => (r.TenantId == null && !RoleCodes.AllPlatformRoles.Contains(r.Code))
                || r.TenantId == tenantId)
            .OrderByDescending(r => r.IsSystem)
            .ThenBy(r => r.Name)
            .ToListAsync(cancellationToken);

        var overrides = await db.TenantRolePermissionOverrides
            .AsNoTracking()
            .Include(o => o.Permission)
            .Where(o => o.TenantId == tenantId)
            .ToListAsync(cancellationToken);
        var overridesByRole = overrides.GroupBy(o => o.RoleId).ToDictionary(g => g.Key, g => g.ToList());
        var memberCounts = await db.UserRoles.AsNoTracking()
            .Where(ur => ur.TenantId == tenantId)
            .GroupBy(ur => ur.RoleId)
            .Select(g => new { RoleId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.RoleId, x => x.Count, cancellationToken);

        var result = roles.Select(r =>
        {
            var basePerms = r.RolePermissions
                .Where(rp => rp.Permission is not null && !rp.Permission.Code.StartsWith("platform.", StringComparison.Ordinal))
                .Select(rp => rp.Permission!.Code)
                .ToHashSet(StringComparer.Ordinal);
            var effective = new HashSet<string>(basePerms, StringComparer.Ordinal);
            var roleOvs = overridesByRole.GetValueOrDefault(r.Id) ?? [];
            foreach (var ov in roleOvs)
            {
                if (ov.Permission is null || ov.Permission.Code.StartsWith("platform.", StringComparison.Ordinal)) { continue; }
                if (string.Equals(ov.Effect, "Allow", StringComparison.OrdinalIgnoreCase)) { effective.Add(ov.Permission.Code); }
                else { effective.Remove(ov.Permission.Code); }
            }

            return new
            {
                id = r.Id,
                tenantId = r.TenantId,
                code = r.Code,
                name = r.Name,
                description = r.Description,
                isSystem = r.IsSystem,
                isPrivileged = r.IsPrivileged,
                isCustomized = roleOvs.Count > 0,
                memberCount = memberCounts.GetValueOrDefault(r.Id, 0),
                defaultPermissions = basePerms.OrderBy(c => c).ToList(),
                overrides = roleOvs.Where(o => o.Permission is not null).Select(o => new { permissionCode = o.Permission!.Code, o.Effect }).ToList(),
                permissions = effective.OrderBy(c => c).ToList()
            };
        }).ToList();

        return ServiceOutcome.Ok(result);
    }

    public async Task<ServiceOutcome> ListPermissionsAsync(CancellationToken cancellationToken)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.RolesRead);
        if (authErr is not null) { return authErr; }

        var items = await db.Permissions.AsNoTracking()
            .Where(p => !p.Module.Equals("platform", StringComparison.Ordinal))
            .OrderBy(p => p.Module).ThenBy(p => p.Code)
            .ToListAsync(cancellationToken);

        return ServiceOutcome.Ok(items);
    }

    public async Task<ServiceOutcome> ListPermissionsGroupedAsync(CancellationToken cancellationToken)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.RolesRead);
        if (authErr is not null) { return authErr; }

        var items = await db.Permissions.AsNoTracking()
            .Where(p => !p.Module.Equals("platform", StringComparison.Ordinal))
            .OrderBy(p => p.Module).ThenBy(p => p.Code)
            .ToListAsync(cancellationToken);

        var grouped = items
            .GroupBy(p => p.Module, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => new
            {
                module = g.Key,
                permissions = g.Select(p => new { p.Id, p.Code, p.Description }).ToList()
            })
            .ToList();

        return ServiceOutcome.Ok(grouped);
    }

    public async Task<ServiceOutcome> CreateRoleAsync(CreateRoleRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.RolesManage, requireTenantScope: true);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        string code = (request.Code ?? string.Empty).Trim();
        if (!IdentityDomainRules.IsValidCustomRoleCode(code))
        {
            return ServiceOutcome.Fail(400, "INVALID_ROLE_CODE", "Invalid role code",
                "Custom role code must be 3-64 alphanumeric/underscore characters starting with a letter and cannot match any system role.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await db.Roles.AnyAsync(r => r.TenantId == tenantId && r.Code == code, cancellationToken))
        {
            return ServiceOutcome.Fail(409, "ROLE_EXISTS", "Duplicate role", "Role code already exists in this tenant.");
        }

        var perms = await db.Permissions
            .Where(p => request.PermissionCodes.Contains(p.Code) && p.Module != "platform")
            .ToListAsync(cancellationToken);

        var role = new Role
        {
            TenantId = tenantId,
            Code = code,
            Name = request.Name.Trim(),
            Description = request.Description.Trim(),
            IsSystem = false,
            IsPrivileged = request.IsPrivileged,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        db.Roles.Add(role);
        await db.SaveChangesAsync(cancellationToken);

        foreach (var p in perms)
        {
            db.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionId = p.Id });
        }

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(tenantId, null, session.UserId, "user",
            "iam.role_created", "role", role.Id.ToString("D"), "succeeded", role.Code, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Created("/api/v1/iam/roles", new { role.Id, role.Code, role.Name, permissions = perms.Select(p => p.Code) });
    }

    public async Task<ServiceOutcome> UpdateRoleAsync(Guid roleId, UpdateRoleRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.RolesManage, requireTenantScope: true);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var role = await db.Roles.FirstOrDefaultAsync(r => r.Id == roleId && r.TenantId == tenantId && !r.IsSystem, cancellationToken);
        if (role is null)
        {
            return ServiceOutcome.Fail(404, "ROLE_NOT_EDITABLE", "Not editable", "Custom tenant role not found. System role names are immutable.");
        }

        role.Name = request.Name.Trim();
        role.Description = request.Description.Trim();
        role.IsPrivileged = request.IsPrivileged;
        role.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "iam.role_updated", "role", role.Id.ToString("D"), "succeeded", null, correlationId, null, cancellationToken: cancellationToken);
        return ServiceOutcome.Ok(new { role.Id, role.Code, role.Name, role.Description, role.IsPrivileged });
    }

    public async Task<ServiceOutcome> DeleteRoleAsync(Guid roleId, string correlationId, CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.RolesManage, requireTenantScope: true);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var role = await db.Roles.FirstOrDefaultAsync(r => r.Id == roleId && r.TenantId == tenantId && !r.IsSystem, cancellationToken);
        if (role is null)
        {
            return ServiceOutcome.Fail(404, "ROLE_NOT_DELETABLE", "Not deletable", "Custom tenant role not found. System roles cannot be deleted.");
        }

        bool inUse = await db.UserRoles.AnyAsync(ur => ur.TenantId == tenantId && ur.RoleId == roleId, cancellationToken);
        if (inUse)
        {
            return ServiceOutcome.Fail(409, "ROLE_IN_USE", "Role assigned", "Unassign all members from this role before deleting it.");
        }

        db.Roles.Remove(role);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "iam.role_deleted", "role", roleId.ToString("D"), "succeeded", role.Code, correlationId, null, cancellationToken: cancellationToken);
        return ServiceOutcome.Ok(new { deleted = true, roleId });
    }

    /// <summary>
    /// Updates role permissions strictly inside the active tenant:
    /// - For custom tenant roles: replaces the custom role's RolePermissions.
    /// - For immutable global system tenant roles: writes TenantRolePermissionOverride diffs
    ///   scoped solely to this tenant so other tenants are completely unaffected!
    /// </summary>
    public async Task<ServiceOutcome> UpdateRolePermissionsAsync(Guid roleId, UpdateRolePermissionsRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.RolesManage, requireTenantScope: true);
        if (authErr is not null || session is null) { return authErr!; }

        if (!authz.HasRecentStepUp(TimeSpan.FromMinutes(10)))
        {
            return ServiceOutcome.Fail(403, "STEP_UP_REQUIRED", "Step-up authentication required",
                "Confirm your password and MFA code via /api/v1/auth/step-up before modifying role permissions.");
        }

        if ((request.PermissionCodes ?? []).Any(c => c.StartsWith("platform.", StringComparison.Ordinal)))
        {
            return ServiceOutcome.Fail(403, "PLATFORM_PERMISSION_FORBIDDEN", "Access denied",
                "Platform control-plane permissions can never be granted to a tenant role.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var role = await db.Roles
            .Include(r => r.RolePermissions).ThenInclude(rp => rp.Permission)
            .FirstOrDefaultAsync(r => r.Id == roleId && (r.TenantId == tenantId || (r.TenantId == null && !RoleCodes.AllPlatformRoles.Contains(r.Code))), cancellationToken);
        if (role is null)
        {
            return ServiceOutcome.Fail(404, "ROLE_NOT_EDITABLE", "Not found", "Tenant role not found.");
        }

        var desiredCodes = (request.PermissionCodes ?? []).Distinct(StringComparer.Ordinal).ToList();
        var desiredPerms = await db.Permissions
            .Where(p => desiredCodes.Contains(p.Code) && p.Module != "platform")
            .ToListAsync(cancellationToken);
        var desiredIds = desiredPerms.Select(p => p.Id).ToHashSet();

        if (!role.IsSystem && role.TenantId == tenantId)
        {
            db.RolePermissions.RemoveRange(role.RolePermissions);
            foreach (var p in desiredPerms)
            {
                db.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionId = p.Id });
            }

            role.UpdatedAtUtc = clock.UtcNow;
        }
        else
        {
            // Global system role: NEVER mutate global role_permissions — store tenant-scoped diff overrides only!
            if (role.Code == RoleCodes.TenantOwner
                && (!desiredPerms.Any(p => p.Code == PermissionCodes.RolesManage) || !desiredPerms.Any(p => p.Code == PermissionCodes.SecurityPolicyManage)))
            {
                return ServiceOutcome.Fail(400, "SELF_LOCKOUT_PREVENTED", "Not allowed",
                    "TenantOwner must retain iam.roles.manage and iam.security_policy.manage to prevent tenant lockout.");
            }

            var existingOvs = await db.TenantRolePermissionOverrides
                .Where(o => o.TenantId == tenantId && o.RoleId == role.Id)
                .ToListAsync(cancellationToken);
            db.TenantRolePermissionOverrides.RemoveRange(existingOvs);

            var defaultIds = role.RolePermissions
                .Where(rp => rp.Permission is not null && !rp.Permission.Code.StartsWith("platform.", StringComparison.Ordinal))
                .Select(rp => rp.PermissionId)
                .ToHashSet();

            DateTimeOffset now = clock.UtcNow;
            // Grants added beyond default
            foreach (Guid pid in desiredIds.Except(defaultIds))
            {
                db.TenantRolePermissionOverrides.Add(new TenantRolePermissionOverride
                {
                    TenantId = tenantId,
                    RoleId = role.Id,
                    PermissionId = pid,
                    Effect = "Allow",
                    UpdatedByUserId = session.UserId,
                    UpdatedAtUtc = now
                });
            }

            // Defaults removed for this tenant
            foreach (Guid pid in defaultIds.Except(desiredIds))
            {
                db.TenantRolePermissionOverrides.Add(new TenantRolePermissionOverride
                {
                    TenantId = tenantId,
                    RoleId = role.Id,
                    PermissionId = pid,
                    Effect = "Deny",
                    UpdatedByUserId = session.UserId,
                    UpdatedAtUtc = now
                });
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        var sessionAuth = serviceProvider.GetService<SessionAuthService>();
        if (sessionAuth is not null)
        {
            await sessionAuth.InvalidateTenantPermissionsAsync(tenantId, cancellationToken);
        }

        await audit.RecordAsync(tenantId, null, session.UserId, "user",
            role.IsSystem ? "iam.system_role_overridden_for_tenant" : "iam.role_permissions_updated",
            "role", role.Id.ToString("D"), "succeeded", "step_up_verified", correlationId, null,
            JsonSerializer.Serialize(new { role.Code, permissions = desiredPerms.Select(p => p.Code) }), cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new { roleId, role.Code, isTenantOverride = role.IsSystem, permissions = desiredPerms.Select(p => p.Code).OrderBy(c => c).ToList() });
    }

    public async Task<ServiceOutcome> ResetRoleOverridesAsync(Guid roleId, string correlationId, CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.RolesManage, requireTenantScope: true);
        if (authErr is not null || session is null) { return authErr!; }

        if (!authz.HasRecentStepUp(TimeSpan.FromMinutes(10)))
        {
            return ServiceOutcome.Fail(403, "STEP_UP_REQUIRED", "Step-up required", "Confirm your identity via /api/v1/auth/step-up first.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var overrides = await db.TenantRolePermissionOverrides
            .Where(o => o.TenantId == tenantId && o.RoleId == roleId)
            .ToListAsync(cancellationToken);
        db.TenantRolePermissionOverrides.RemoveRange(overrides);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        var sessionAuth = serviceProvider.GetService<SessionAuthService>();
        if (sessionAuth is not null)
        {
            await sessionAuth.InvalidateTenantPermissionsAsync(tenantId, cancellationToken);
        }

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "iam.role_overrides_reset", "role", roleId.ToString("D"), "succeeded", $"removed={overrides.Count}", correlationId, null, cancellationToken: cancellationToken);
        return ServiceOutcome.Ok(new { roleId, reset = true, removedOverrides = overrides.Count });
    }

    public async Task<ServiceOutcome> GetSecurityPolicyAsync(CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.SecurityPolicyManage, requireTenantScope: true);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var policy = await db.SecurityPolicies.AsNoTracking().FirstOrDefaultAsync(p => p.TenantId == tenantId, cancellationToken);
        return ServiceOutcome.Ok(policy);
    }

    public async Task<ServiceOutcome> UpdateSecurityPolicyAsync(UpdateSecurityPolicyRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.SecurityPolicyManage, requireTenantScope: true);
        if (authErr is not null || session is null) { return authErr!; }

        // ACC-012: Security-sensitive settings strictly require recent step-up authentication
        if (!authz.HasRecentStepUp(TimeSpan.FromMinutes(10)))
        {
            return ServiceOutcome.Fail(403, "STEP_UP_REQUIRED", "Step-up authentication required",
                "Confirm your password and MFA code via /api/v1/auth/step-up before modifying security policy.");
        }

        // SEC-IAM-001: Privileged tenant roles (6 roles) MUST always enforce MFA — cannot be disabled by tenant policy
        if (!request.RequireMfaForPrivilegedRoles)
        {
            return ServiceOutcome.Fail(400, "MFA_REQUIRED_FOR_PRIVILEGED_ROLES", "Policy rejected",
                "MFA cannot be disabled for privileged tenant roles (TenantOwner, TenantAdmin, Principal, BranchManager, Accountant, HrManager) per SEC-IAM-001.");
        }

        var (cidrOk, normalizedCidrs, cidrErr) = IdentityDomainRules.ValidateCidrAllowlist(request.IpAllowlistCidrs);
        if (!cidrOk)
        {
            return ServiceOutcome.Fail(400, "INVALID_IP_ALLOWLIST", "Invalid IP allowlist", cidrErr!);
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var policy = await db.SecurityPolicies.FirstOrDefaultAsync(p => p.TenantId == tenantId, cancellationToken);
        if (policy is null)
        {
            policy = new SecurityPolicy { TenantId = tenantId };
            db.SecurityPolicies.Add(policy);
        }

        policy.RequireMfaForPrivilegedRoles = true;
        policy.RequireMfaForAllUsers = request.RequireMfaForAllUsers;
        policy.SessionIdleTimeoutMinutes = Math.Clamp(request.SessionIdleTimeoutMinutes, 5, 240);
        policy.SessionMaxLifetimeHours = Math.Clamp(request.SessionMaxLifetimeHours, 1, 72);
        policy.MaxFailedLoginAttempts = Math.Clamp(request.MaxFailedLoginAttempts, 3, 15);
        policy.LockoutDurationMinutes = Math.Clamp(request.LockoutDurationMinutes, 5, 120);
        policy.StepUpWindowMinutes = Math.Clamp(request.StepUpWindowMinutes, 2, 30);
        policy.MinPasswordLength = Math.Clamp(request.MinPasswordLength, 8, 64);
        policy.IpAllowlistCidrs = normalizedCidrs;
        policy.UpdatedAtUtc = clock.UtcNow;

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        var sessionAuth = serviceProvider.GetService<SessionAuthService>();
        if (sessionAuth is not null)
        {
            await sessionAuth.InvalidateTenantPermissionsAsync(tenantId, cancellationToken);
        }

        await audit.RecordAsync(tenantId, null, session.UserId, "user",
            "iam.security_policy_updated", "security_policy", tenantId.ToString("D"),
            "succeeded", "step_up_verified", correlationId, null,
            JsonSerializer.Serialize(new
            {
                policy.RequireMfaForPrivilegedRoles,
                policy.RequireMfaForAllUsers,
                policy.SessionIdleTimeoutMinutes,
                policy.MinPasswordLength,
                hasIpAllowlist = !string.IsNullOrEmpty(policy.IpAllowlistCidrs)
            }),
            cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(policy);
    }

    public async Task<ServiceOutcome> ListApiKeysAsync(CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.SecurityPolicyManage, requireTenantScope: true);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var keys = await db.TenantApiKeys.AsNoTracking()
            .Where(k => k.TenantId == tenantId)
            .OrderByDescending(k => k.CreatedAtUtc)
            .Select(k => new { k.Id, k.Name, k.KeyPrefix, scopes = k.ScopesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries), k.ExpiresAtUtc, k.LastUsedAtUtc, k.RevokedAtUtc, k.CreatedAtUtc })
            .ToListAsync(cancellationToken);
        return ServiceOutcome.Ok(keys);
    }

    public async Task<ServiceOutcome> CreateApiKeyAsync(CreateApiKeyRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.SecurityPolicyManage, requireTenantScope: true);
        if (authErr is not null || session is null) { return authErr!; }

        if (!authz.HasRecentStepUp(TimeSpan.FromMinutes(10)))
        {
            return ServiceOutcome.Fail(403, "STEP_UP_REQUIRED", "Step-up required", "Confirm your identity via /api/v1/auth/step-up before creating an API key.");
        }

        string name = (request.Name ?? string.Empty).Trim();
        if (name.Length < 2 || name.Length > 120)
        {
            return ServiceOutcome.Fail(400, "INVALID_NAME", "Invalid API key name", "API key name must be between 2 and 120 characters.");
        }

        var requestedScopes = (request.Scopes ?? [])
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (requestedScopes.Count == 0)
        {
            return ServiceOutcome.Fail(400, "SCOPES_REQUIRED", "Scopes required", "Select at least one permission scope for this API key.");
        }

        if (requestedScopes.Any(s => s.StartsWith("platform.", StringComparison.Ordinal)))
        {
            return ServiceOutcome.Fail(403, "PLATFORM_PERMISSION_FORBIDDEN", "Access denied", "API keys cannot hold platform.* scopes.");
        }

        var validScopes = (await db.Permissions.AsNoTracking()
            .Where(p => requestedScopes.Contains(p.Code) && p.Module != "platform")
            .Select(p => p.Code)
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);
        string? unknownScope = requestedScopes.FirstOrDefault(s => !validScopes.Contains(s));
        if (unknownScope is not null)
        {
            return ServiceOutcome.Fail(400, "UNKNOWN_PERMISSION", "Invalid scope", $"Permission scope '{unknownScope}' does not exist in the catalog.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        string rawKey = "ec_live_" + tokenGenerator.GenerateOpaqueToken(32);
        string prefix = rawKey[..16];
        var key = new TenantApiKey
        {
            TenantId = tenantId,
            Name = name,
            KeyPrefix = prefix,
            KeyHash = tokenGenerator.HashTokenSha256(rawKey),
            ScopesCsv = string.Join(',', requestedScopes),
            ExpiresAtUtc = request.ExpiresAtUtc,
            CreatedByUserId = session.UserId,
            CreatedAtUtc = clock.UtcNow
        };

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        db.TenantApiKeys.Add(key);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "iam.api_key_created", "api_key", key.Id.ToString("D"), "succeeded", key.Name, correlationId, null, cancellationToken: cancellationToken);
        return ServiceOutcome.Created($"/api/v1/security/api-keys/{key.Id}", new { key.Id, key.Name, key.KeyPrefix, apiKeyShownOnce = rawKey, scopes = request.Scopes ?? [], key.ExpiresAtUtc });
    }

    public async Task<ServiceOutcome> RevokeApiKeyAsync(Guid keyId, string correlationId, CancellationToken cancellationToken)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.SecurityPolicyManage, requireTenantScope: true);
        if (authErr is not null || session is null) { return authErr!; }

        if (!authz.HasRecentStepUp(TimeSpan.FromMinutes(10)))
        {
            return ServiceOutcome.Fail(403, "STEP_UP_REQUIRED", "Step-up required", "Confirm your identity via /api/v1/auth/step-up before revoking an API key.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var key = await db.TenantApiKeys.FirstOrDefaultAsync(k => k.Id == keyId && k.TenantId == tenantId, cancellationToken);
        if (key is null) { return ServiceOutcome.Fail(404, "API_KEY_NOT_FOUND", "Not found", "API key not found."); }
        key.RevokedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "iam.api_key_revoked", "api_key", key.Id.ToString("D"), "succeeded", key.Name, correlationId, null, cancellationToken: cancellationToken);
        return ServiceOutcome.Ok(new { revoked = true, keyId });
    }

    public async Task<ServiceOutcome> ListDataAccessAuditLogsAsync(int? page, int? pageSize, CancellationToken cancellationToken)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.AuditRead);
        if (authErr is not null) { return authErr; }

        int clampedPage = Math.Max(1, page ?? 1);
        int clampedSize = Math.Clamp(pageSize ?? 25, 1, 100);
        await using var tx = await foundationDb.Database.BeginTransactionAsync(cancellationToken);
        var q = foundationDb.AuditLogs.AsNoTracking()
            .Where(a => a.Action.Contains("reveal") || a.Action.Contains("export") || a.Action.Contains("download") || a.Action.Contains("child_access") || a.Action.Contains("gps"));

        long total = await q.LongCountAsync(cancellationToken);
        var items = await q.OrderByDescending(a => a.OccurredAtUtc)
            .Skip((clampedPage - 1) * clampedSize)
            .Take(clampedSize)
            .Select(a => new { a.Id, a.TenantId, a.ActorUserId, a.Action, a.ResourceType, a.ResourceId, a.Outcome, a.Reason, a.CorrelationId, a.OccurredAtUtc })
            .ToListAsync(cancellationToken);
        return ServiceOutcome.Ok(new { items, page = clampedPage, pageSize = clampedSize, total });
    }
}
