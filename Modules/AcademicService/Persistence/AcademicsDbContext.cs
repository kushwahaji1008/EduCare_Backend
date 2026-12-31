using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using EduCare.Modules.Academics.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Academics.Persistence;

public sealed class AcademicsDbContext(
    DbContextOptions<AcademicsDbContext> options,
    IClock clock,
    ICurrentActor currentActor) : EduCareDbContextBase(options, clock, currentActor)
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
    public DbSet<SubstituteAssignment> SubstituteAssignments => Set<SubstituteAssignment>();
    public DbSet<SyllabusUnit> SyllabusUnits => Set<SyllabusUnit>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AcademicSession>(b =>
        {
            b.ToTable("academic_sessions", t =>
            {
                t.HasCheckConstraint("ck_academic_sessions_dates", "end_date > start_date");
            });
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_academic_sessions_tenant_id");
            b.Property(x => x.Name).HasMaxLength(64).IsRequired();
            b.Property(x => x.StructureType).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Name, x.StructureType }).IsUnique();
            b.HasIndex(x => x.TenantId)
                .HasDatabaseName("ix_academic_sessions_one_active_per_tenant")
                .HasFilter("is_current = true")
                .IsUnique();
        });

        modelBuilder.Entity<SchoolClass>(b =>
        {
            b.ToTable("classes");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_classes_tenant_id");
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.AcademicSessionId, x.Code }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.IsActive });
            b.HasOne<AcademicSession>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.AcademicSessionId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Section>(b =>
        {
            b.ToTable("sections", t =>
            {
                t.HasCheckConstraint("ck_sections_capacity_positive", "capacity > 0");
            });
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_sections_tenant_id");
            b.Property(x => x.Name).HasMaxLength(40).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.ClassId, x.Name }).IsUnique();
            b.HasOne(x => x.Class).WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.ClassId }).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<Room>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.RoomId }).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Course>(b =>
        {
            b.ToTable("courses");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_courses_tenant_id");
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(160).IsRequired();
            b.Property(x => x.Description).HasMaxLength(500);
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.AcademicSessionId, x.Code }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.IsActive });
            b.HasOne<AcademicSession>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.AcademicSessionId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Batch>(b =>
        {
            b.ToTable("batches", t =>
            {
                t.HasCheckConstraint("ck_batches_capacity_bounds", "capacity > 0 AND enrolled_count >= 0 AND enrolled_count <= capacity");
                t.HasCheckConstraint("ck_batches_dates", "end_date IS NULL OR end_date > start_date");
            });
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_batches_tenant_id");
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(160).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.CourseId, x.Code }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.Status, x.IsActive });
            b.HasOne(x => x.Course).WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.CourseId }).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<Room>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.RoomId }).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Subject>(b =>
        {
            b.ToTable("subjects");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_subjects_tenant_id");
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.Property(x => x.SubjectType).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.Description).HasMaxLength(500);
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.SubjectType, x.IsActive });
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
            b.ToTable("teacher_assignments", t =>
            {
                t.HasCheckConstraint("ck_teacher_assignments_weekly_periods", "weekly_periods >= 0 AND weekly_periods <= 60");
                t.HasCheckConstraint("ck_teacher_assignments_scope_xor", "(section_id IS NULL) <> (batch_id IS NULL)");
            });
            b.HasKey(x => x.Id);
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.TeacherEmployeeId });
            b.HasIndex(x => new { x.TenantId, x.TeacherUserId });
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.AcademicSessionId });
            b.HasOne<AcademicSession>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.AcademicSessionId }).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Section>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.SectionId }).IsRequired(false).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<Batch>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.BatchId }).IsRequired(false).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<Subject>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.SubjectId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Room>(b =>
        {
            b.ToTable("rooms", t =>
            {
                t.HasCheckConstraint("ck_rooms_capacity_positive", "capacity > 0");
            });
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_rooms_tenant_id");
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.Property(x => x.RoomType).HasMaxLength(40).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.Code }).IsUnique();
        });

        modelBuilder.Entity<TimetablePeriod>(b =>
        {
            b.ToTable("timetable_periods", t =>
            {
                t.HasCheckConstraint("ck_timetable_periods_time_range", "end_time > start_time");
            });
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_timetable_periods_tenant_id");
            b.Property(x => x.Name).HasMaxLength(80).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.SortOrder }).IsUnique();
        });

        modelBuilder.Entity<TimetableEntry>(b =>
        {
            b.ToTable("timetable_entries", t =>
            {
                t.HasCheckConstraint("ck_timetable_entries_time_range", "end_time > start_time");
                t.HasCheckConstraint("ck_timetable_entries_scope_xor", "(section_id IS NULL) OR (batch_id IS NULL)");
            });
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_timetable_entries_tenant_id");
            b.Property(x => x.Status).HasMaxLength(24).IsRequired();
            b.Property(x => x.DayOfWeek).HasConversion<string>().HasMaxLength(16);
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.AcademicSessionId, x.Status });
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.SectionId, x.Status });
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.BatchId, x.Status });
            b.HasIndex(x => new { x.TenantId, x.TeacherEmployeeId });
            b.HasOne<AcademicSession>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.AcademicSessionId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<TimetablePeriod>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.PeriodId }).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Section>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.SectionId }).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Batch>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.BatchId }).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Subject>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.SubjectId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Room>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.RoomId }).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SubstituteAssignment>(b =>
        {
            b.ToTable("substitute_assignments", t =>
            {
                t.HasCheckConstraint("ck_substitute_assignments_time_range", "end_time > start_time");
            });
            b.HasKey(x => x.Id);
            b.Property(x => x.Reason).HasMaxLength(500);
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.SubstitutionDate, x.SubstituteTeacherEmployeeId });
            b.HasIndex(x => new { x.TenantId, x.TimetableEntryId, x.SubstitutionDate });
            b.HasOne<TimetableEntry>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.TimetableEntryId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<AcademicSession>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.AcademicSessionId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Subject>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.SubjectId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SyllabusUnit>(b =>
        {
            b.ToTable("syllabus_units", t =>
            {
                t.HasCheckConstraint("ck_syllabus_units_completion_bounds", "completion_percentage >= 0 AND completion_percentage <= 100");
                t.HasCheckConstraint("ck_syllabus_units_unit_number_positive", "unit_number > 0");
            });
            b.HasKey(x => x.Id);
            b.Property(x => x.ScopeType).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.UnitTitle).HasMaxLength(200).IsRequired();
            b.Property(x => x.Description).HasMaxLength(1000);
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.SubjectId, x.ScopeType, x.ScopeId, x.UnitNumber }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.ScopeType, x.ScopeId });
            b.HasOne<AcademicSession>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.AcademicSessionId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Subject>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.SubjectId }).OnDelete(DeleteBehavior.Restrict);
        });

        base.OnModelCreating(modelBuilder);
    }
}
