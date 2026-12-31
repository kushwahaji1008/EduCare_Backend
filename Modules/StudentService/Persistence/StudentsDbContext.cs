using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using EduCare.Modules.Students.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Students.Persistence;

public sealed class StudentsDbContext(
    DbContextOptions<StudentsDbContext> options,
    IClock clock,
    ICurrentActor currentActor) : EduCareDbContextBase(options, clock, currentActor)
{
    public DbSet<Student> Students => Set<Student>();
    public DbSet<StudentProfile> StudentProfiles => Set<StudentProfile>();
    public DbSet<Guardian> Guardians => Set<Guardian>();
    public DbSet<StudentGuardian> StudentGuardians => Set<StudentGuardian>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<StudentTransfer> StudentTransfers => Set<StudentTransfer>();
    public DbSet<StudentNote> StudentNotes => Set<StudentNote>();
    public DbSet<StudentDocument> StudentDocuments => Set<StudentDocument>();
    public DbSet<StudentLifecycleHistory> StudentLifecycleHistories => Set<StudentLifecycleHistory>();
    public DbSet<StudentImportJob> StudentImportJobs => Set<StudentImportJob>();
    public DbSet<StudentImportError> StudentImportErrors => Set<StudentImportError>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Student>(b =>
        {
            b.ToTable("students");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_students_tenant_id");
            b.Property(x => x.AdmissionNumber).HasMaxLength(64).IsRequired();
            b.Property(x => x.FirstName).HasMaxLength(100).IsRequired();
            b.Property(x => x.LastName).HasMaxLength(100).IsRequired();
            b.Property(x => x.Email).HasMaxLength(256);
            b.Property(x => x.Phone).HasMaxLength(32);
            b.Property(x => x.PhotoObjectKey).HasMaxLength(512);
            b.Property(x => x.RollNumber).HasMaxLength(32);
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.AdmissionNumber }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.Status });
            b.HasIndex(x => new { x.TenantId, x.LinkedUserId });
        });

        modelBuilder.Entity<StudentProfile>(b =>
        {
            b.ToTable("student_profiles");
            b.HasKey(x => new { x.TenantId, x.StudentId });
            b.Property(x => x.Gender).HasMaxLength(24);
            b.Property(x => x.BloodGroup).HasMaxLength(12);
            b.Property(x => x.AddressLine).HasMaxLength(300);
            b.Property(x => x.City).HasMaxLength(100);
            b.Property(x => x.State).HasMaxLength(100);
            b.Property(x => x.PostalCode).HasMaxLength(16);
            b.Property(x => x.EmergencyContactName).HasMaxLength(160);
            b.Property(x => x.EmergencyContactPhone).HasMaxLength(32);
            b.Property(x => x.MedicalNotes).HasMaxLength(1000);
            b.HasOne(x => x.Student)
                .WithOne(x => x.Profile)
                .HasPrincipalKey<Student>(x => new { x.TenantId, x.Id })
                .HasForeignKey<StudentProfile>(x => new { x.TenantId, x.StudentId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Guardian>(b =>
        {
            b.ToTable("guardians");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_guardians_tenant_id");
            b.Property(x => x.FullName).HasMaxLength(160).IsRequired();
            b.Property(x => x.Phone).HasMaxLength(32).IsRequired();
            b.Property(x => x.Email).HasMaxLength(256);
            b.Property(x => x.Occupation).HasMaxLength(120);
            b.Property(x => x.AddressLine).HasMaxLength(300);
            b.HasIndex(x => new { x.TenantId, x.Phone });
            b.HasIndex(x => new { x.TenantId, x.LinkedUserId });
        });

        modelBuilder.Entity<StudentGuardian>(b =>
        {
            b.ToTable("student_guardians");
            b.HasKey(x => x.Id);
            b.Property(x => x.RelationshipType).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.StudentId, x.GuardianId }).IsUnique();
            b.HasOne(x => x.Student)
                .WithMany(x => x.Guardians)
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.StudentId })
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Guardian)
                .WithMany()
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.GuardianId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Enrollment>(b =>
        {
            b.ToTable("enrollments");
            b.HasKey(x => x.Id);
            b.Property(x => x.AcademicSessionName).HasMaxLength(64).IsRequired();
            b.Property(x => x.ClassName).HasMaxLength(80);
            b.Property(x => x.SectionName).HasMaxLength(40);
            b.Property(x => x.CourseName).HasMaxLength(120);
            b.Property(x => x.BatchName).HasMaxLength(80);
            b.Property(x => x.RollNumber).HasMaxLength(32);
            b.HasIndex(x => new { x.TenantId, x.StudentId, x.IsCurrent });
            b.HasOne(x => x.Student)
                .WithMany(x => x.Enrollments)
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.StudentId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StudentTransfer>(b =>
        {
            b.ToTable("student_transfers");
            b.HasKey(x => x.Id);
            b.Property(x => x.TransferType).HasMaxLength(40).IsRequired();
            b.Property(x => x.FromGroup).HasMaxLength(160);
            b.Property(x => x.ToGroup).HasMaxLength(160);
            b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.StudentId, x.EffectiveAtUtc });
            b.HasOne(x => x.Student)
                .WithMany(x => x.Transfers)
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.StudentId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StudentNote>(b =>
        {
            b.ToTable("student_notes");
            b.HasKey(x => x.Id);
            b.Property(x => x.Category).HasMaxLength(40).IsRequired();
            b.Property(x => x.Content).HasMaxLength(2000).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.StudentId, x.CreatedAtUtc });
            b.HasOne(x => x.Student)
                .WithMany(x => x.Notes)
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.StudentId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StudentDocument>(b =>
        {
            b.ToTable("student_documents");
            b.HasKey(x => x.Id);
            b.Property(x => x.DocumentType).HasMaxLength(64).IsRequired();
            b.Property(x => x.OriginalFileName).HasMaxLength(160).IsRequired();
            b.Property(x => x.StorageObjectKey).HasMaxLength(512).IsRequired();
            b.Property(x => x.ContentType).HasMaxLength(120).IsRequired();
            b.Property(x => x.Sha256Checksum).HasMaxLength(64).IsRequired();
            b.Property(x => x.ScanStatus).HasMaxLength(32).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.StudentId });
            b.HasOne(x => x.Student)
                .WithMany(x => x.Documents)
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.StudentId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StudentLifecycleHistory>(b =>
        {
            b.ToTable("student_lifecycle_history");
            b.HasKey(x => x.Id);
            b.Property(x => x.PreviousStatus).HasMaxLength(32).IsRequired();
            b.Property(x => x.NewStatus).HasMaxLength(32).IsRequired();
            b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
            b.Property(x => x.CorrelationId).HasMaxLength(128).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.StudentId, x.CreatedAtUtc });
            b.HasOne(x => x.Student)
                .WithMany()
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.StudentId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StudentImportJob>(b =>
        {
            b.ToTable("student_import_jobs");
            b.HasKey(x => x.Id);
            b.Property(x => x.FileName).HasMaxLength(255).IsRequired();
            b.Property(x => x.Status).HasMaxLength(32).IsRequired();
            b.Property(x => x.StagedRowsJson).HasColumnType("jsonb");
            b.HasIndex(x => new { x.TenantId, x.CreatedAtUtc });
        });

        modelBuilder.Entity<StudentImportError>(b =>
        {
            b.ToTable("student_import_errors");
            b.HasKey(x => x.Id);
            b.Property(x => x.ColumnName).HasMaxLength(80).IsRequired();
            b.Property(x => x.ErrorCode).HasMaxLength(64).IsRequired();
            b.Property(x => x.ErrorMessage).HasMaxLength(500).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.ImportJobId, x.RowNumber });
        });

        base.OnModelCreating(modelBuilder);
    }
}
