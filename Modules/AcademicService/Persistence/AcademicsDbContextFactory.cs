using EduCore.BuildingBlocks.Infrastructure.Context;
using EduCore.BuildingBlocks.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EduCore.Modules.Academics.Persistence;

public sealed class AcademicsDbContextFactory : IDesignTimeDbContextFactory<AcademicsDbContext>
{
    public AcademicsDbContext CreateDbContext(string[] args)
    {
        string cs = Environment.GetEnvironmentVariable("ConnectionStrings__Migrations")
            ?? "Host=localhost;Port=5432;Database=educore;Username=educore_owner;Password=design_time_only";
        var options = new DbContextOptionsBuilder<AcademicsDbContext>()
            .UseNpgsql(cs, n => n.MigrationsHistoryTable("__ef_migrations_academics", "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        return new AcademicsDbContext(options, new SystemClock(), new ScopedCurrentActor());
    }
}
