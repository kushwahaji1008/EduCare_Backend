using EduCore.BuildingBlocks.Infrastructure.Context;
using EduCore.BuildingBlocks.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EduCore.Modules.Attendance.Persistence;

public sealed class AttendanceDbContextFactory : IDesignTimeDbContextFactory<AttendanceDbContext>
{
    public AttendanceDbContext CreateDbContext(string[] args)
    {
        string cs = Environment.GetEnvironmentVariable("ConnectionStrings__Migrations")
            ?? "Host=localhost;Port=5432;Database=educore;Username=educore_owner;Password=design_time_only";
        var options = new DbContextOptionsBuilder<AttendanceDbContext>()
            .UseNpgsql(cs, n => n.MigrationsHistoryTable("__ef_migrations_attendance", "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        return new AttendanceDbContext(options, new SystemClock(), new ScopedCurrentActor());
    }
}
