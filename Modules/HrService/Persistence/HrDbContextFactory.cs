using EduCore.BuildingBlocks.Infrastructure.Context;
using EduCore.BuildingBlocks.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EduCore.Modules.Hr.Persistence;

public sealed class HrDbContextFactory : IDesignTimeDbContextFactory<HrDbContext>
{
    public HrDbContext CreateDbContext(string[] args)
    {
        string cs = Environment.GetEnvironmentVariable("ConnectionStrings__Migrations")
            ?? "Host=localhost;Port=5432;Database=educore;Username=educore_owner;Password=design_time_only";
        var options = new DbContextOptionsBuilder<HrDbContext>()
            .UseNpgsql(cs, n => n.MigrationsHistoryTable("__ef_migrations_hr", "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        return new HrDbContext(options, new SystemClock(), new ScopedCurrentActor());
    }
}
