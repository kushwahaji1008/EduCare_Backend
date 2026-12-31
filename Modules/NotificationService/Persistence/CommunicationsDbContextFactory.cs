using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.BuildingBlocks.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EduCare.Modules.Communications.Persistence;

public sealed class CommunicationsDbContextFactory : IDesignTimeDbContextFactory<CommunicationsDbContext>
{
    public CommunicationsDbContext CreateDbContext(string[] args)
    {
        string cs = Environment.GetEnvironmentVariable("ConnectionStrings__Migrations")
            ?? "Host=localhost;Port=5432;Database=educare;Username=educare_owner;Password=design_time_only";
        var options = new DbContextOptionsBuilder<CommunicationsDbContext>()
            .UseNpgsql(cs, n => n.MigrationsHistoryTable("__ef_migrations_communications", "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        return new CommunicationsDbContext(options, new SystemClock(), new ScopedCurrentActor());
    }
}
