using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using EduCare.Modules.Identity.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Identity.Persistence;

public sealed class IdentityDbContext(
    DbContextOptions<IdentityDbContext> options,
    IClock clock,
    ICurrentActor currentActor) : EduCareDbContextBase(options, clock, currentActor)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<EmailVerificationToken> EmailVerificationTokens => Set<EmailVerificationToken>();
    public DbSet<RegistrationEmailOtp> RegistrationEmailOtps => Set<RegistrationEmailOtp>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<UserMfaMethod> UserMfaMethods => Set<UserMfaMethod>();
    public DbSet<UserMfaRecoveryCode> UserMfaRecoveryCodes => Set<UserMfaRecoveryCode>();
    public DbSet<UserTenantMembership> UserTenantMemberships => Set<UserTenantMembership>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<UserBranchAccess> UserBranchAccesses => Set<UserBranchAccess>();
    public DbSet<TenantRolePermissionOverride> TenantRolePermissionOverrides => Set<TenantRolePermissionOverride>();
    public DbSet<UserPermissionOverride> UserPermissionOverrides => Set<UserPermissionOverride>();
    public DbSet<TenantApiKey> TenantApiKeys => Set<TenantApiKey>();
    public DbSet<SecurityPolicy> SecurityPolicies => Set<SecurityPolicy>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(b =>
        {
            b.ToTable("users");
            b.HasKey(x => x.Id);
            b.Property(x => x.Email).HasMaxLength(256).IsRequired();
            b.Property(x => x.NormalizedEmail).HasMaxLength(256).IsRequired();
            b.Property(x => x.FullName).HasMaxLength(160).IsRequired();
            b.Property(x => x.Phone).HasMaxLength(32);
            b.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
            b.Property(x => x.PlatformRoleCode).HasMaxLength(64);
            b.HasIndex(x => x.NormalizedEmail).IsUnique();
        });

        modelBuilder.Entity<EmailVerificationToken>(b =>
        {
            b.ToTable("email_verification_tokens");
            b.HasKey(x => x.Id);
            b.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            b.HasIndex(x => x.TokenHash).IsUnique();
            b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RegistrationEmailOtp>(b =>
        {
            b.ToTable("registration_email_otps");
            b.HasKey(x => x.Id);
            b.Property(x => x.NormalizedEmail).HasMaxLength(256).IsRequired();
            b.Property(x => x.OtpSalt).HasMaxLength(64).IsRequired();
            b.Property(x => x.OtpHash).HasMaxLength(128).IsRequired();
            b.Property(x => x.IpAddressHash).HasMaxLength(128);
            b.HasIndex(x => new { x.NormalizedEmail, x.CreatedAtUtc });
        });

        modelBuilder.Entity<PasswordResetToken>(b =>
        {
            b.ToTable("password_reset_tokens");
            b.HasKey(x => x.Id);
            b.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            b.HasIndex(x => x.TokenHash).IsUnique();
            b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserMfaMethod>(b =>
        {
            b.ToTable("user_mfa_methods");
            b.HasKey(x => x.Id);
            b.Property(x => x.MethodType).HasMaxLength(32).IsRequired();
            b.Property(x => x.EncryptedSecret).HasMaxLength(1024).IsRequired();
            b.HasIndex(x => new { x.UserId, x.MethodType }).IsUnique();
            b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserMfaRecoveryCode>(b =>
        {
            b.ToTable("user_mfa_recovery_codes");
            b.HasKey(x => x.Id);
            b.Property(x => x.CodeHash).HasMaxLength(128).IsRequired();
            b.HasIndex(x => new { x.UserId, x.CodeHash }).IsUnique();
            b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserTenantMembership>(b =>
        {
            b.ToTable("user_tenant_memberships");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_memberships_tenant_id");
            b.HasIndex(x => new { x.UserId, x.TenantId }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.IsActive });
            b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Role>(b =>
        {
            b.ToTable("roles");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(64).IsRequired();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.Property(x => x.Description).HasMaxLength(400).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            // Partial unique index for global system role templates (tenant_id IS NULL)
            b.HasIndex(x => x.Code)
                .IsUnique()
                .HasFilter("tenant_id IS NULL")
                .HasDatabaseName("ux_roles_system_code");
        });

        modelBuilder.Entity<Permission>(b =>
        {
            b.ToTable("permissions");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(120).IsRequired();
            b.Property(x => x.Module).HasMaxLength(64).IsRequired();
            b.Property(x => x.Description).HasMaxLength(400).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
        });

        modelBuilder.Entity<RolePermission>(b =>
        {
            b.ToTable("role_permissions");
            b.HasKey(x => new { x.RoleId, x.PermissionId });
            b.HasOne(x => x.Role).WithMany(x => x.RolePermissions).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Permission).WithMany().HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserRole>(b =>
        {
            b.ToTable("user_roles");
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.TenantId, x.MembershipId, x.RoleId }).IsUnique();
            // Composite tenant-aware FK guarantees role assignments cannot cross tenant boundaries (SEC-TEN-003)
            b.HasOne(x => x.Membership)
                .WithMany(x => x.Roles)
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.MembershipId })
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Role).WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<UserBranchAccess>(b =>
        {
            b.ToTable("user_branch_access");
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.TenantId, x.MembershipId, x.BranchId });
            b.HasOne(x => x.Membership)
                .WithMany(x => x.BranchAccesses)
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.MembershipId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TenantRolePermissionOverride>(b =>
        {
            b.ToTable("tenant_role_permission_overrides");
            b.HasKey(x => x.Id);
            b.Property(x => x.Effect).HasMaxLength(16).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.RoleId, x.PermissionId }).IsUnique();
            b.HasOne(x => x.Role).WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Permission).WithMany().HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserPermissionOverride>(b =>
        {
            b.ToTable("user_permission_overrides");
            b.HasKey(x => x.Id);
            b.Property(x => x.Effect).HasMaxLength(16).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.MembershipId, x.PermissionId }).IsUnique();
            b.HasOne(x => x.Membership)
                .WithMany()
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.MembershipId })
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Permission).WithMany().HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TenantApiKey>(b =>
        {
            b.ToTable("tenant_api_keys");
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.Property(x => x.KeyPrefix).HasMaxLength(24).IsRequired();
            b.Property(x => x.KeyHash).HasMaxLength(128).IsRequired();
            b.Property(x => x.ScopesCsv).HasMaxLength(1000).IsRequired();
            b.HasIndex(x => x.KeyHash).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.RevokedAtUtc });
        });

        modelBuilder.Entity<SecurityPolicy>(b =>
        {
            b.ToTable("security_policies");
            b.HasKey(x => x.TenantId);
            b.Property(x => x.MinPasswordLength).HasDefaultValue(8);
            b.Property(x => x.IpAllowlistCidrs).HasMaxLength(2000);
        });

        modelBuilder.Entity<UserSession>(b =>
        {
            b.ToTable("user_sessions");
            b.HasKey(x => x.Id);
            b.Property(x => x.SessionTokenHash).HasMaxLength(128).IsRequired();
            b.Property(x => x.DeviceLabel).HasMaxLength(160).IsRequired();
            b.Property(x => x.UserAgentHash).HasMaxLength(128);
            b.Property(x => x.IpAddressHash).HasMaxLength(128);
            b.Property(x => x.RevokedReason).HasMaxLength(200);
            b.HasIndex(x => x.SessionTokenHash).IsUnique();
            b.HasIndex(x => new { x.UserId, x.RevokedAtUtc });
            b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RefreshToken>(b =>
        {
            b.ToTable("refresh_tokens");
            b.HasKey(x => x.Id);
            b.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            b.Property(x => x.RevokedReason).HasMaxLength(200);
            b.HasIndex(x => x.TokenHash).IsUnique();
            b.HasIndex(x => x.FamilyId);
            b.HasOne<UserSession>().WithMany().HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        base.OnModelCreating(modelBuilder);
    }
}
