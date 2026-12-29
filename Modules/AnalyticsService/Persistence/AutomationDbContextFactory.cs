using EduCore.BuildingBlocks.Infrastructure.Context;
using EduCore.BuildingBlocks.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EduCore.Modules.Automation.Persistence;

public sealed class AutomationDbContextFactory : IDesignTimeDbContextFactory<AutomationDbContext>
{
    public AutomationDbContext CreateDbContext(string[] args)
    {
        string cs = Environment.GetEnvironmentVariable("ConnectionStrings__Migrations")
            ?? "Host=localhost;Port=5432;Database=educore;Username=educore_owner;Password=design_time_only";
        var options = new DbContextOptionsBuilder<AutomationDbContext>()
            .UseNpgsql(cs, n => n.MigrationsHistoryTable("__ef_migrations_automation", "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        return new AutomationDbContext(options, new SystemClock(), new ScopedCurrentActor());
    }
}
