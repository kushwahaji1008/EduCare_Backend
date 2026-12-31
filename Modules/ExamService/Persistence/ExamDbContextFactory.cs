using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.BuildingBlocks.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EduCare.Modules.Exam.Persistence;

public sealed class ExamDbContextFactory : IDesignTimeDbContextFactory<ExamDbContext>
{
    public ExamDbContext CreateDbContext(string[] args)
    {
        string cs = Environment.GetEnvironmentVariable("ConnectionStrings__Migrations")
            ?? "Host=localhost;Port=5432;Database=educare;Username=educare_owner;Password=design_time_only";
        var options = new DbContextOptionsBuilder<ExamDbContext>()
            .UseNpgsql(cs, n => n.MigrationsHistoryTable("__ef_migrations_exam", "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        return new ExamDbContext(options, new SystemClock(), new ScopedCurrentActor());
    }
}
