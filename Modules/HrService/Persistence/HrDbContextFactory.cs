using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.BuildingBlocks.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EduCare.Modules.Hr.Persistence;

public sealed class HrDbContextFactory : IDesignTimeDbContextFactory<HrDbContext>
{
    public HrDbContext CreateDbContext(string[] args)
    {
        string cs = Environment.GetEnvironmentVariable("ConnectionStrings__Migrations")
            ?? "Host=localhost;Port=5432;Database=educare;Username=educare_owner;Password=design_time_only";
        var options = new DbContextOptionsBuilder<HrDbContext>()
            .UseNpgsql(cs, n => n.MigrationsHistoryTable("__ef_migrations_hr", "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        return new HrDbContext(options, new SystemClock(), new ScopedCurrentActor());
    }
}
