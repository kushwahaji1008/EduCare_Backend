using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using EduCare.Modules.Hr.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Hr.Persistence;

public sealed class HrDbContext(
    DbContextOptions<HrDbContext> options,
    IClock clock,
    ICurrentActor currentActor) : EduCareDbContextBase(options, clock, currentActor)
{
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Designation> Designations => Set<Designation>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<TeacherProfile> TeacherProfiles => Set<TeacherProfile>();
    public DbSet<EmployeeContract> EmployeeContracts => Set<EmployeeContract>();
    public DbSet<EmployeeDocument> EmployeeDocuments => Set<EmployeeDocument>();
    public DbSet<EmployeeCompensationRecord> EmployeeCompensationRecords => Set<EmployeeCompensationRecord>();
    public DbSet<EmployeeSeparation> EmployeeSeparations => Set<EmployeeSeparation>();
    public DbSet<LeaveType> LeaveTypes => Set<LeaveType>();
    public DbSet<LeaveBalance> LeaveBalances => Set<LeaveBalance>();
    public DbSet<EmployeeLeave> EmployeeLeaves => Set<EmployeeLeave>();
    public DbSet<EmployeeShift> EmployeeShifts => Set<EmployeeShift>();
    public DbSet<EmployeeShiftAssignment> EmployeeShiftAssignments => Set<EmployeeShiftAssignment>();
    public DbSet<HrDataAccessLog> DataAccessLogs => Set<HrDataAccessLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Department>(b =>
        {
            b.ToTable("departments");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_departments_tenant_id");
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.Property(x => x.Description).HasMaxLength(500);
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        });

        modelBuilder.Entity<Designation>(b =>
        {
            b.ToTable("designations");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_designations_tenant_id");
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.Property(x => x.Description).HasMaxLength(500);
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        });

        modelBuilder.Entity<Employee>(b =>
        {
            b.ToTable("employees");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_employees_tenant_id");
            b.Property(x => x.EmployeeCode).HasMaxLength(40).IsRequired();
            b.Property(x => x.FullName).HasMaxLength(160).IsRequired();
            b.Property(x => x.Email).HasMaxLength(256).IsRequired();
            b.Property(x => x.Phone).HasMaxLength(32).IsRequired();
            b.Property(x => x.Gender).HasMaxLength(24);
            b.Property(x => x.Address).HasMaxLength(500);
            b.Property(x => x.EmergencyContactName).HasMaxLength(120);
            b.Property(x => x.EmergencyContactPhone).HasMaxLength(32);
            b.Property(x => x.PhotoObjectKey).HasMaxLength(500);
            b.Property(x => x.QualificationsJson).HasColumnType("jsonb");
            b.Property(x => x.EmploymentType).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(120).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.EmployeeCode }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.BranchId, x.Status });
            b.HasIndex(x => new { x.TenantId, x.DepartmentId });
            b.HasOne(x => x.Department).WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.DepartmentId }).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Designation).WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.DesignationId }).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TeacherProfile>(b =>
        {
            b.ToTable("teacher_profiles");
            b.HasKey(x => new { x.TenantId, x.EmployeeId });
            b.Property(x => x.Qualifications).HasMaxLength(400);
            b.Property(x => x.SubjectSpecializations).HasMaxLength(400);
            b.HasOne(x => x.Employee).WithOne(x => x.TeacherProfile).HasPrincipalKey<Employee>(x => new { x.TenantId, x.Id }).HasForeignKey<TeacherProfile>(x => new { x.TenantId, x.EmployeeId }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EmployeeContract>(b =>
        {
            b.ToTable("employee_contracts");
            b.HasKey(x => x.Id);
            b.Property(x => x.ContractType).HasMaxLength(40).IsRequired();
            b.Property(x => x.Status).HasMaxLength(32).IsRequired();
            b.HasOne<Employee>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.EmployeeId }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EmployeeDocument>(b =>
        {
            b.ToTable("employee_documents");
            b.HasKey(x => x.Id);
            b.Property(x => x.DocumentType).HasMaxLength(64).IsRequired();
            b.Property(x => x.OriginalFileName).HasMaxLength(160).IsRequired();
            b.Property(x => x.StorageObjectKey).HasMaxLength(512).IsRequired();
            b.Property(x => x.Notes).HasMaxLength(500);
            b.HasIndex(x => new { x.TenantId, x.ExpiresOn });
            b.HasIndex(x => new { x.TenantId, x.EmployeeId });
            b.HasOne<Employee>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.EmployeeId }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EmployeeCompensationRecord>(b =>
        {
            b.ToTable("employee_compensation_records");
            b.HasKey(x => new { x.TenantId, x.EmployeeId });
            b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            b.Property(x => x.AccountHolderName).HasMaxLength(160);
            b.Property(x => x.EncryptedBankAccountNumber).HasMaxLength(1024);
            b.Property(x => x.BankAccountLast4).HasMaxLength(4);
            b.Property(x => x.EncryptedIfscCode).HasMaxLength(1024);
            b.Property(x => x.IfscLast4).HasMaxLength(4);
            b.Property(x => x.EncryptedPan).HasMaxLength(1024);
            b.Property(x => x.PanLast4).HasMaxLength(4);
            b.Property(x => x.BankName).HasMaxLength(120);
            b.HasOne(x => x.Employee).WithOne(x => x.Compensation).HasPrincipalKey<Employee>(x => new { x.TenantId, x.Id }).HasForeignKey<EmployeeCompensationRecord>(x => new { x.TenantId, x.EmployeeId }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EmployeeSeparation>(b =>
        {
            b.ToTable("employee_separations");
            b.HasKey(x => x.Id);
            b.Property(x => x.SeparationType).HasMaxLength(40).IsRequired();
            b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
            b.Property(x => x.Notes).HasMaxLength(1000);
            b.Property(x => x.Status).HasMaxLength(32).IsRequired();
            b.HasOne<Employee>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.EmployeeId }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LeaveType>(b =>
        {
            b.ToTable("leave_types");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_leave_types_tenant_id");
            b.Property(x => x.Code).HasMaxLength(32).IsRequired();
            b.Property(x => x.Name).HasMaxLength(100).IsRequired();
            b.Property(x => x.Description).HasMaxLength(400);
            b.Property(x => x.AnnualQuotaDays).HasPrecision(6, 2);
            b.Property(x => x.CarryForwardLimitDays).HasPrecision(6, 2);
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        });

        modelBuilder.Entity<LeaveBalance>(b =>
        {
            b.ToTable("leave_balances", t => t.HasCheckConstraint("ck_leave_balances_non_negative", "allocated_days >= 0 AND used_days >= 0 AND pending_days >= 0"));
            b.HasKey(x => x.Id);
            b.Property(x => x.AllocatedDays).HasPrecision(6, 2);
            b.Property(x => x.CarryForwardDays).HasPrecision(6, 2);
            b.Property(x => x.UsedDays).HasPrecision(6, 2);
            b.Property(x => x.PendingDays).HasPrecision(6, 2);
            b.HasIndex(x => new { x.TenantId, x.EmployeeId, x.LeaveTypeId, x.Year }).IsUnique();
            b.HasOne<Employee>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.EmployeeId }).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<LeaveType>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.LeaveTypeId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<EmployeeLeave>(b =>
        {
            b.ToTable("employee_leaves", t => t.HasCheckConstraint("ck_employee_leaves_total_positive", "total_days > 0"));
            b.HasKey(x => x.Id);
            b.Property(x => x.TotalDays).HasPrecision(6, 2);
            b.Property(x => x.HalfDaySession).HasMaxLength(20);
            b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
            b.Property(x => x.SupportingDocumentKey).HasMaxLength(500);
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.ApproverRemarks).HasMaxLength(500);
            b.HasIndex(x => new { x.TenantId, x.Status, x.StartDate });
            b.HasIndex(x => new { x.TenantId, x.EmployeeId, x.StartDate, x.EndDate });
            b.HasOne(x => x.Employee).WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.EmployeeId }).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.LeaveType).WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.LeaveTypeId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<EmployeeShift>(b =>
        {
            b.ToTable("employee_shifts");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_employee_shifts_tenant_id");
            b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        });

        modelBuilder.Entity<EmployeeShiftAssignment>(b =>
        {
            b.ToTable("employee_shift_assignments");
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.TenantId, x.EmployeeId, x.EffectiveFrom });
            b.HasOne<Employee>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.EmployeeId }).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<EmployeeShift>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.ShiftId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<HrDataAccessLog>(b =>
        {
            b.ToTable("hr_data_access_logs");
            b.HasKey(x => x.Id);
            b.Property(x => x.Action).HasMaxLength(80).IsRequired();
            b.Property(x => x.IpAddress).HasMaxLength(64);
            b.Property(x => x.CorrelationId).HasMaxLength(128);
            b.HasIndex(x => new { x.TenantId, x.EmployeeId, x.OccurredAtUtc });
        });

        base.OnModelCreating(modelBuilder);
    }
}
