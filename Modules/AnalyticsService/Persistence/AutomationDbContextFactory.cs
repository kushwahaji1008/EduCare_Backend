using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.BuildingBlocks.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EduCare.Modules.Automation.Persistence;

public sealed class AutomationDbContextFactory : IDesignTimeDbContextFactory<AutomationDbContext>
{
    public AutomationDbContext CreateDbContext(string[] args)
    {
        string cs = Environment.GetEnvironmentVariable("ConnectionStrings__Migrations")
            ?? "Host=localhost;Port=5432;Database=educare;Username=educare_owner;Password=design_time_only";
        var options = new DbContextOptionsBuilder<AutomationDbContext>()
            .UseNpgsql(cs, n => n.MigrationsHistoryTable("__ef_migrations_automation", "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        return new AutomationDbContext(options, new SystemClock(), new ScopedCurrentActor());
    }
}
