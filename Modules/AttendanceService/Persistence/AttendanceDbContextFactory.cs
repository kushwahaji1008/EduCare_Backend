using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.BuildingBlocks.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EduCare.Modules.Attendance.Persistence;

public sealed class AttendanceDbContextFactory : IDesignTimeDbContextFactory<AttendanceDbContext>
{
    public AttendanceDbContext CreateDbContext(string[] args)
    {
        string cs = Environment.GetEnvironmentVariable("ConnectionStrings__Migrations")
            ?? "Host=localhost;Port=5432;Database=educare;Username=educare_owner;Password=design_time_only";
        var options = new DbContextOptionsBuilder<AttendanceDbContext>()
            .UseNpgsql(cs, n => n.MigrationsHistoryTable("__ef_migrations_attendance", "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        return new AttendanceDbContext(options, new SystemClock(), new ScopedCurrentActor());
    }
}
