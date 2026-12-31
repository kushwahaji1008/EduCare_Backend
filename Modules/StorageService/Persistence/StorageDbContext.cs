using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using EduCare.Modules.Storage.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Storage.Persistence;

public sealed class StorageDbContext(
    DbContextOptions<StorageDbContext> options,
    IClock clock,
    ICurrentActor currentActor) : EduCareDbContextBase(options, clock, currentActor)
{
    public DbSet<StoredFile> StoredFiles => Set<StoredFile>();
    public DbSet<TenantStorageUsage> TenantStorageUsages => Set<TenantStorageUsage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<StoredFile>(b =>
        {
            b.ToTable("stored_files", t => t.HasCheckConstraint("ck_stored_files_size_positive", "size_bytes > 0"));
            b.HasKey(x => x.Id);
            b.Property(x => x.OwnerModule).HasMaxLength(60).IsRequired();
            b.Property(x => x.OwnerEntityType).HasMaxLength(60).IsRequired();
            b.Property(x => x.OriginalFileName).HasMaxLength(255).IsRequired();
            b.Property(x => x.StorageKey).HasMaxLength(500).IsRequired();
            b.Property(x => x.ContentType).HasMaxLength(120).IsRequired();
            b.Property(x => x.Sha256Checksum).HasColumnType("char(64)").HasMaxLength(64).IsRequired();
            b.Property(x => x.ScanStatus).HasMaxLength(30).IsRequired().HasDefaultValue(FileScanStatuses.PendingScan);
            b.Property(x => x.ScanEngine).HasMaxLength(60);
            b.Property(x => x.ScanDetails).HasColumnType("text");
            b.Property(x => x.ScanRetryCount).HasDefaultValue(0);
            b.Property(x => x.IsDeleted).HasDefaultValue(false);
            b.Property(x => x.CreatedAtUtc).HasDefaultValueSql("NOW()");

            b.HasIndex(x => x.StorageKey).IsUnique();
            b.HasIndex(x => x.TenantId);
            b.HasIndex(x => x.BranchId);
            b.HasIndex(x => x.ScanStatus);
            b.HasIndex(x => x.OwnerModule);
            b.HasIndex(x => new { x.OwnerEntityType, x.OwnerEntityId });
            b.HasIndex(x => x.CreatedAtUtc);
            b.HasIndex(x => new { x.TenantId, x.ScanStatus, x.IsDeleted });
        });

        modelBuilder.Entity<TenantStorageUsage>(b =>
        {
            b.ToTable("tenant_storage_usage", t =>
            {
                t.HasCheckConstraint("ck_tenant_storage_usage_non_negative", "used_bytes >= 0");
                t.HasCheckConstraint("ck_tenant_storage_usage_file_count_non_negative", "file_count >= 0");
            });
            b.HasKey(x => x.TenantId);
            b.Property(x => x.UsedBytes).HasDefaultValue(0L);
            b.Property(x => x.FileCount).HasDefaultValue(0);
            b.Property(x => x.UpdatedAtUtc).HasDefaultValueSql("NOW()");
        });

        base.OnModelCreating(modelBuilder);
    }
}
