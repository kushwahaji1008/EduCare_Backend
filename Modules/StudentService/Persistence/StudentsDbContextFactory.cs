using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.BuildingBlocks.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EduCare.Modules.Students.Persistence;

public sealed class StudentsDbContextFactory : IDesignTimeDbContextFactory<StudentsDbContext>
{
    public StudentsDbContext CreateDbContext(string[] args)
    {
        string cs = Environment.GetEnvironmentVariable("ConnectionStrings__Migrations")
            ?? "Host=localhost;Port=5432;Database=educare;Username=educare_owner;Password=design_time_only";
        var options = new DbContextOptionsBuilder<StudentsDbContext>()
            .UseNpgsql(cs, n => n.MigrationsHistoryTable("__ef_migrations_students", "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        return new StudentsDbContext(options, new SystemClock(), new ScopedCurrentActor());
    }
}
