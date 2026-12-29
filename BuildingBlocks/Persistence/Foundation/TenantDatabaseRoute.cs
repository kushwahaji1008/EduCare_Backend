using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EduCore.BuildingBlocks.Infrastructure.Persistence.MultiTenancy;

/// <summary>
/// Global control-plane routing table mapping each (tenant_id, workload) pair to its own
/// dedicated PostgreSQL database. Connection strings are stored encrypted at rest via
/// ISecretProtector (ASP.NET Core DataProtection backed by data_protection_keys).
/// </summary>
public sealed class TenantDatabaseRoute
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Workload { get; set; } = string.Empty;
    public string DatabaseName { get; set; } = string.Empty;
    public string HostSummary { get; set; } = string.Empty;
    public string EncryptedConnectionString { get; set; } = string.Empty;
    public string? EncryptedMigrationsConnectionString { get; set; }
    public string IsolationMode { get; set; } = "Dedicated";
    public string ProvisioningMode { get; set; } = "AutoProvisioned";
    public string Status { get; set; } = "Pending";
    public string? SchemaVersion { get; set; }
    public DateTimeOffset? LastVerifiedAtUtc { get; set; }
    public string? LastErrorCode { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class TenantDatabaseRouteConfiguration : IEntityTypeConfiguration<TenantDatabaseRoute>
{
    public void Configure(EntityTypeBuilder<TenantDatabaseRoute> builder)
    {
        builder.ToTable("tenant_database_routes");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Workload).HasMaxLength(32).IsRequired();
        builder.Property(x => x.DatabaseName).HasMaxLength(128).IsRequired();
        builder.Property(x => x.HostSummary).HasMaxLength(200).IsRequired();
        builder.Property(x => x.EncryptedConnectionString).IsRequired();
        builder.Property(x => x.IsolationMode).HasMaxLength(24).IsRequired();
        builder.Property(x => x.ProvisioningMode).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Status).HasMaxLength(24).IsRequired();
        builder.Property(x => x.SchemaVersion).HasMaxLength(64);
        builder.Property(x => x.LastErrorCode).HasMaxLength(64);
        builder.HasIndex(x => new { x.TenantId, x.Workload }).IsUnique();
        builder.HasIndex(x => x.Status);
    }
}
