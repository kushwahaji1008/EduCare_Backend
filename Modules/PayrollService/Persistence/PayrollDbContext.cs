using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.BuildingBlocks.Infrastructure.Persistence;
using EduCore.Modules.Payroll.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Modules.Payroll.Persistence;

public sealed class PayrollDbContext(
    DbContextOptions<PayrollDbContext> options,
    IClock clock,
    ICurrentActor currentActor) : EduCoreDbContextBase(options, clock, currentActor)
{
    public DbSet<SalaryComponent> SalaryComponents => Set<SalaryComponent>();
    public DbSet<PayrollRun> PayrollRuns => Set<PayrollRun>();
    public DbSet<PayrollItem> PayrollItems => Set<PayrollItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SalaryComponent>(b =>
        {
            b.ToTable("salary_components"); b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.Property(x => x.ComponentType).HasMaxLength(24).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        });

        modelBuilder.Entity<PayrollRun>(b =>
        {
            b.ToTable("payroll_runs"); b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_payroll_runs_tenant_id");
            b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.PaymentReference).HasMaxLength(128);
            b.HasIndex(x => new { x.TenantId, x.Year, x.Month }).IsUnique();
        });

        modelBuilder.Entity<PayrollItem>(b =>
        {
            b.ToTable("payroll_items"); b.HasKey(x => x.Id);
            b.Property(x => x.PayslipReference).HasMaxLength(64);
            b.HasOne<PayrollRun>().WithMany(x => x.Items).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.PayrollRunId }).OnDelete(DeleteBehavior.Restrict);
        });

        base.OnModelCreating(modelBuilder);
    }
}
