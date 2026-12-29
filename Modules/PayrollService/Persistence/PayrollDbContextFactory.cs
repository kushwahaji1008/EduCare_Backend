using EduCore.BuildingBlocks.Infrastructure.Context;
using EduCore.BuildingBlocks.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EduCore.Modules.Payroll.Persistence;

public sealed class PayrollDbContextFactory : IDesignTimeDbContextFactory<PayrollDbContext>
{
    public PayrollDbContext CreateDbContext(string[] args)
    {
        string cs = Environment.GetEnvironmentVariable("ConnectionStrings__Migrations")
            ?? "Host=localhost;Port=5432;Database=educore;Username=educore_owner;Password=design_time_only";
        var options = new DbContextOptionsBuilder<PayrollDbContext>()
            .UseNpgsql(cs, n => n.MigrationsHistoryTable("__ef_migrations_payroll", "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        return new PayrollDbContext(options, new SystemClock(), new ScopedCurrentActor());
    }
}
