using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using EduCare.Modules.Attendance.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Attendance.Persistence;

public sealed class AttendanceDbContext(
    DbContextOptions<AttendanceDbContext> options,
    IClock clock,
    ICurrentActor currentActor) : EduCareDbContextBase(options, clock, currentActor)
{
    public DbSet<AttendancePolicy> AttendancePolicies => Set<AttendancePolicy>();
    public DbSet<AttendanceSession> AttendanceSessions => Set<AttendanceSession>();
    public DbSet<StudentAttendance> StudentAttendances => Set<StudentAttendance>();
    public DbSet<AttendanceCorrection> AttendanceCorrections => Set<AttendanceCorrection>();
    public DbSet<EmployeeAttendance> EmployeeAttendances => Set<EmployeeAttendance>();
    public DbSet<AttendanceDevice> AttendanceDevices => Set<AttendanceDevice>();
    public DbSet<AttendanceSyncLog> AttendanceSyncLogs => Set<AttendanceSyncLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AttendancePolicy>(b =>
        {
            b.ToTable("attendance_policies");
            b.HasKey(x => x.TenantId);
        });

        modelBuilder.Entity<AttendanceSession>(b =>
        {
            b.ToTable("attendance_sessions");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_attendance_sessions_tenant_id");
            b.Property(x => x.SessionType).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.ScopeType).HasMaxLength(20).IsRequired();
            b.Property(x => x.Status).HasMaxLength(20).IsRequired();
            b.Property(x => x.EventName).HasMaxLength(160);
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.SessionDate, x.BranchId });
            b.HasIndex(x => new { x.TenantId, x.ScopeId, x.Status });
        });

        modelBuilder.Entity<StudentAttendance>(b =>
        {
            b.ToTable("student_attendance");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_student_attendance_tenant_id");
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.Remarks).HasMaxLength(500);
            b.Property(x => x.Source).HasMaxLength(24).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.AttendanceSessionId, x.StudentId })
                .IsUnique()
                .HasDatabaseName("ux_student_attendance_session_student");
            b.HasIndex(x => new { x.TenantId, x.StudentId });
            b.HasOne(x => x.Session)
                .WithMany(x => x.Entries)
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.AttendanceSessionId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AttendanceCorrection>(b =>
        {
            b.ToTable("attendance_corrections");
            b.HasKey(x => x.Id);
            b.Property(x => x.BeforeStatus).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.AfterStatus).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.BeforeRemarks).HasMaxLength(500);
            b.Property(x => x.AfterRemarks).HasMaxLength(500);
            b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
            b.Property(x => x.Status).HasMaxLength(24).IsRequired();
            b.Property(x => x.ApproverRemarks).HasMaxLength(500);
            b.HasIndex(x => new { x.TenantId, x.Status });
            b.HasIndex(x => new { x.TenantId, x.StudentId });
            b.HasOne(x => x.StudentAttendance)
                .WithMany()
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.StudentAttendanceId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EmployeeAttendance>(b =>
        {
            b.ToTable("employee_attendance");
            b.HasKey(x => x.Id);
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.Source).HasMaxLength(24).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.EmployeeId, x.WorkDate }).IsUnique();
        });

        modelBuilder.Entity<AttendanceDevice>(b =>
        {
            b.ToTable("attendance_devices");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_attendance_devices_tenant_id");
            b.Property(x => x.DeviceCode).HasMaxLength(80).IsRequired();
            b.Property(x => x.DeviceType).HasMaxLength(24).IsRequired();
            b.Property(x => x.Label).HasMaxLength(120).IsRequired();
            b.Property(x => x.EncryptedSharedSecret).HasMaxLength(1024).IsRequired();
            b.Property(x => x.ApiKeyHash).HasMaxLength(128);
            b.HasIndex(x => new { x.TenantId, x.DeviceCode }).IsUnique();
            b.HasIndex(x => x.ApiKeyHash).HasDatabaseName("ix_attendance_devices_api_key_hash");
        });

        modelBuilder.Entity<AttendanceSyncLog>(b =>
        {
            b.ToTable("attendance_sync_logs");
            b.HasKey(x => x.Id);
            b.Property(x => x.Status).HasMaxLength(32).IsRequired();
            b.Property(x => x.ErrorSummary).HasMaxLength(1000);
            b.Property(x => x.ErrorSummaryJson).HasColumnType("jsonb");
            b.HasIndex(x => new { x.TenantId, x.DeviceId, x.SyncedAtUtc });
            b.HasOne<AttendanceDevice>()
                .WithMany()
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .HasForeignKey(x => new { x.TenantId, x.DeviceId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        base.OnModelCreating(modelBuilder);
    }
}
