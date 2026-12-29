using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.BuildingBlocks.Infrastructure.Persistence;
using EduCore.Modules.Academics.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Modules.Academics.Persistence;

public sealed class AcademicsDbContext(
    DbContextOptions<AcademicsDbContext> options,
    IClock clock,
    ICurrentActor currentActor) : EduCoreDbContextBase(options, clock, currentActor)
{
    public DbSet<AcademicSession> AcademicSessions => Set<AcademicSession>();
    public DbSet<SchoolClass> Classes => Set<SchoolClass>();
    public DbSet<Section> Sections => Set<Section>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Batch> Batches => Set<Batch>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<ClassSubject> ClassSubjects => Set<ClassSubject>();
    public DbSet<BatchSubject> BatchSubjects => Set<BatchSubject>();
    public DbSet<TeacherAssignment> TeacherAssignments => Set<TeacherAssignment>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<TimetablePeriod> TimetablePeriods => Set<TimetablePeriod>();
    public DbSet<TimetableEntry> TimetableEntries => Set<TimetableEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AcademicSession>(b =>
        {
            b.ToTable("academic_sessions");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_academic_sessions_tenant_id");
            b.Property(x => x.Name).HasMaxLength(64).IsRequired();
            b.Property(x => x.StructureType).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Name, x.StructureType }).IsUnique();
        });

        modelBuilder.Entity<SchoolClass>(b =>
        {
            b.ToTable("classes");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_classes_tenant_id");
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.AcademicSessionId, x.Code }).IsUnique();
            b.HasOne<AcademicSession>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.AcademicSessionId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Section>(b =>
        {
            b.ToTable("sections");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_sections_tenant_id");
            b.Property(x => x.Name).HasMaxLength(40).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.ClassId, x.Name }).IsUnique();
            b.HasOne(x => x.Class).WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.ClassId }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Course>(b =>
        {
            b.ToTable("courses");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_courses_tenant_id");
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(160).IsRequired();
            b.Property(x => x.Description).HasMaxLength(500);
            b.HasIndex(x => new { x.TenantId, x.AcademicSessionId, x.Code }).IsUnique();
            b.HasOne<AcademicSession>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.AcademicSessionId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Batch>(b =>
        {
            b.ToTable("batches");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_batches_tenant_id");
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(160).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.CourseId, x.Code }).IsUnique();
            b.HasOne(x => x.Course).WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.CourseId }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Subject>(b =>
        {
            b.ToTable("subjects");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_subjects_tenant_id");
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        });

        modelBuilder.Entity<ClassSubject>(b =>
        {
            b.ToTable("class_subjects");
            b.HasKey(x => new { x.TenantId, x.ClassId, x.SubjectId });
            b.HasOne<SchoolClass>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.ClassId }).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<Subject>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.SubjectId }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<BatchSubject>(b =>
        {
            b.ToTable("batch_subjects");
            b.HasKey(x => new { x.TenantId, x.BatchId, x.SubjectId });
            b.HasOne<Batch>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.BatchId }).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<Subject>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.SubjectId }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TeacherAssignment>(b =>
        {
            b.ToTable("teacher_assignments");
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.TenantId, x.TeacherEmployeeId });
            b.HasIndex(x => new { x.TenantId, x.TeacherUserId });
            b.HasOne<Section>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.SectionId }).IsRequired(false).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<Batch>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.BatchId }).IsRequired(false).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<Subject>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.SubjectId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Room>(b =>
        {
            b.ToTable("rooms");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_rooms_tenant_id");
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.Code }).IsUnique();
        });

        modelBuilder.Entity<TimetablePeriod>(b =>
        {
            b.ToTable("timetable_periods");
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(80).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.SortOrder });
        });

        modelBuilder.Entity<TimetableEntry>(b =>
        {
            b.ToTable("timetable_entries");
            b.HasKey(x => x.Id);
            b.Property(x => x.Status).HasMaxLength(24).IsRequired();
            b.Property(x => x.DayOfWeek).HasConversion<string>().HasMaxLength(16);
            b.HasIndex(x => new { x.TenantId, x.AcademicSessionId, x.Status });
            b.HasIndex(x => new { x.TenantId, x.TeacherEmployeeId });
            b.HasOne<AcademicSession>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.AcademicSessionId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Subject>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.SubjectId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Room>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.RoomId }).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
        });

        base.OnModelCreating(modelBuilder);
    }
}
