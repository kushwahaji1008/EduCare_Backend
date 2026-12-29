using EduCore.BuildingBlocks.Infrastructure.Context;
using EduCore.BuildingBlocks.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EduCore.Modules.Campus.Persistence;

public sealed class CampusDbContextFactory : IDesignTimeDbContextFactory<CampusDbContext>
{
    public CampusDbContext CreateDbContext(string[] args)
    {
        string cs = Environment.GetEnvironmentVariable("ConnectionStrings__Migrations")
            ?? "Host=localhost;Port=5432;Database=educore;Username=educore_owner;Password=design_time_only";
        var options = new DbContextOptionsBuilder<CampusDbContext>()
            .UseNpgsql(cs, n => n.MigrationsHistoryTable("__ef_migrations_campus", "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        return new CampusDbContext(options, new SystemClock(), new ScopedCurrentActor());
    }
}
