using EduCore.BuildingBlocks.Infrastructure.Context;
using EduCore.BuildingBlocks.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EduCore.Modules.Students.Persistence;

public sealed class StudentsDbContextFactory : IDesignTimeDbContextFactory<StudentsDbContext>
{
    public StudentsDbContext CreateDbContext(string[] args)
    {
        string cs = Environment.GetEnvironmentVariable("ConnectionStrings__Migrations")
            ?? "Host=localhost;Port=5432;Database=educore;Username=educore_owner;Password=design_time_only";
        var options = new DbContextOptionsBuilder<StudentsDbContext>()
            .UseNpgsql(cs, n => n.MigrationsHistoryTable("__ef_migrations_students", "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        return new StudentsDbContext(options, new SystemClock(), new ScopedCurrentActor());
    }
}
