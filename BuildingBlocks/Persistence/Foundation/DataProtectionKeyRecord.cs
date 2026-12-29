using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EduCore.BuildingBlocks.Infrastructure.Persistence.Security;

/// <summary>
/// Persists ASP.NET Core DataProtection key ring XML elements in PostgreSQL so encrypted
/// TOTP MFA secrets, session challenges, and HR bank details survive IIS app-pool recycles
/// on MonsterASP.NET and container recreations in Docker.
/// Global infrastructure table (not tenant-scoped).
/// </summary>
public sealed class DataProtectionKeyRecord
{
    public int Id { get; set; }
    public string FriendlyName { get; set; } = string.Empty;
    public string Xml { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class DataProtectionKeyRecordConfiguration : IEntityTypeConfiguration<DataProtectionKeyRecord>
{
    public void Configure(EntityTypeBuilder<DataProtectionKeyRecord> builder)
    {
        builder.ToTable("data_protection_keys");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.FriendlyName).HasMaxLength(256).IsRequired();
        builder.Property(x => x.Xml).IsRequired();
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.HasIndex(x => x.FriendlyName).IsUnique();
    }
}
