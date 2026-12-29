using EduCore.BuildingBlocks.Infrastructure.Context;
using EduCore.BuildingBlocks.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EduCore.Modules.Learning.Persistence;

public sealed class LearningDbContextFactory : IDesignTimeDbContextFactory<LearningDbContext>
{
    public LearningDbContext CreateDbContext(string[] args)
    {
        string cs = Environment.GetEnvironmentVariable("ConnectionStrings__Migrations")
            ?? "Host=localhost;Port=5432;Database=educore;Username=educore_owner;Password=design_time_only";
        var options = new DbContextOptionsBuilder<LearningDbContext>()
            .UseNpgsql(cs, n => n.MigrationsHistoryTable("__ef_migrations_learning", "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        return new LearningDbContext(options, new SystemClock(), new ScopedCurrentActor());
    }
}
