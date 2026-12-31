using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using EduCare.Modules.Payroll.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Payroll.Persistence;

public sealed class PayrollDbContext(
    DbContextOptions<PayrollDbContext> options,
    IClock clock,
    ICurrentActor currentActor) : EduCareDbContextBase(options, clock, currentActor)
{
    public DbSet<SalaryComponent> SalaryComponents => Set<SalaryComponent>();
    public DbSet<SalaryStructure> SalaryStructures => Set<SalaryStructure>();
    public DbSet<SalaryStructureItem> SalaryStructureItems => Set<SalaryStructureItem>();
    public DbSet<EmployeeSalaryAssignment> EmployeeSalaryAssignments => Set<EmployeeSalaryAssignment>();
    public DbSet<StatutoryRuleConfig> StatutoryRuleConfigs => Set<StatutoryRuleConfig>();
    public DbSet<PayrollRun> PayrollRuns => Set<PayrollRun>();
    public DbSet<PayrollItem> PayrollItems => Set<PayrollItem>();
    public DbSet<PayrollRunAdjustment> PayrollRunAdjustments => Set<PayrollRunAdjustment>();
    public DbSet<PayrollBankExportLog> PayrollBankExportLogs => Set<PayrollBankExportLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SalaryComponent>(b =>
        {
            b.ToTable("salary_components");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_salary_components_tenant_id");
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.Property(x => x.ComponentType).HasMaxLength(24).IsRequired();
            b.Property(x => x.CalculationType).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.FormulaExpression).HasMaxLength(400);
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        });

        modelBuilder.Entity<SalaryStructure>(b =>
        {
            b.ToTable("salary_structures");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_salary_structures_tenant_id");
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(160).IsRequired();
            b.Property(x => x.Description).HasMaxLength(500);
            b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        });

        modelBuilder.Entity<SalaryStructureItem>(b =>
        {
            b.ToTable("salary_structure_items");
            b.HasKey(x => x.Id);
            b.Property(x => x.FormulaExpression).HasMaxLength(400);
            b.HasIndex(x => new { x.TenantId, x.SalaryStructureId, x.SalaryComponentId }).IsUnique();
            b.HasOne<SalaryStructure>().WithMany(x => x.Items).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.SalaryStructureId }).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<SalaryComponent>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.SalaryComponentId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<EmployeeSalaryAssignment>(b =>
        {
            b.ToTable("employee_salary_assignments");
            b.HasKey(x => x.Id);
            b.Property(x => x.ComponentOverridesJson).HasColumnType("jsonb");
            b.HasIndex(x => new { x.TenantId, x.EmployeeId, x.EffectiveFrom });
            b.HasOne<SalaryStructure>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.SalaryStructureId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StatutoryRuleConfig>(b =>
        {
            b.ToTable("statutory_rule_configs");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(160).IsRequired();
            b.Property(x => x.Jurisdiction).HasMaxLength(32).IsRequired();
            b.Property(x => x.ContributionSide).HasMaxLength(24).IsRequired();
            b.Property(x => x.RatePercent).HasPrecision(7, 4);
            b.HasIndex(x => new { x.TenantId, x.Code, x.EffectiveFrom });
        });

        modelBuilder.Entity<PayrollRun>(b =>
        {
            b.ToTable("payroll_runs");
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_payroll_runs_tenant_id");
            b.Property(x => x.RunCode).HasMaxLength(48).IsRequired();
            b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.PaymentReference).HasMaxLength(128);
            b.Property(x => x.DecisionNotes).HasMaxLength(1000);
            b.HasIndex(x => new { x.TenantId, x.Year, x.Month });
        });

        modelBuilder.Entity<PayrollItem>(b =>
        {
            b.ToTable("payroll_items");
            b.HasKey(x => x.Id);
            b.Property(x => x.EmployeeCode).HasMaxLength(40).IsRequired();
            b.Property(x => x.EmployeeName).HasMaxLength(160).IsRequired();
            b.Property(x => x.DepartmentName).HasMaxLength(120);
            b.Property(x => x.DesignationName).HasMaxLength(120);
            b.Property(x => x.BankAccountLast4).HasMaxLength(4);
            b.Property(x => x.HoldReason).HasMaxLength(400);
            b.Property(x => x.SnapshotJson).HasColumnType("jsonb");
            b.Property(x => x.PayslipReference).HasMaxLength(64);
            b.Property(x => x.PayslipObjectKey).HasMaxLength(500);
            b.HasIndex(x => new { x.TenantId, x.PayrollRunId, x.EmployeeId }).IsUnique();
            b.HasOne<PayrollRun>().WithMany(x => x.Items).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.PayrollRunId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PayrollRunAdjustment>(b =>
        {
            b.ToTable("payroll_run_adjustments");
            b.HasKey(x => x.Id);
            b.Property(x => x.AdjustmentType).HasMaxLength(32).IsRequired();
            b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.PayrollRunId, x.PayrollItemId });
        });

        modelBuilder.Entity<PayrollBankExportLog>(b =>
        {
            b.ToTable("payroll_bank_export_logs");
            b.HasKey(x => x.Id);
            b.Property(x => x.Format).HasMaxLength(32).IsRequired();
            b.Property(x => x.StorageObjectKey).HasMaxLength(500);
            b.Property(x => x.CorrelationId).HasMaxLength(128);
            b.HasIndex(x => new { x.TenantId, x.PayrollRunId, x.ExportedAtUtc });
        });

        base.OnModelCreating(modelBuilder);
    }
}
