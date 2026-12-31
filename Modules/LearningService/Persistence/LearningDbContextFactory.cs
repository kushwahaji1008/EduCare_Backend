using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.BuildingBlocks.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EduCare.Modules.Learning.Persistence;

public sealed class LearningDbContextFactory : IDesignTimeDbContextFactory<LearningDbContext>
{
    public LearningDbContext CreateDbContext(string[] args)
    {
        string cs = Environment.GetEnvironmentVariable("ConnectionStrings__Migrations")
            ?? "Host=localhost;Port=5432;Database=educare;Username=educare_owner;Password=design_time_only";
        var options = new DbContextOptionsBuilder<LearningDbContext>()
            .UseNpgsql(cs, n => n.MigrationsHistoryTable("__ef_migrations_learning", "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        return new LearningDbContext(options, new SystemClock(), new ScopedCurrentActor());
    }
}
