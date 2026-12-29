using EduCore.BuildingBlocks.Infrastructure.Context;
using EduCore.BuildingBlocks.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EduCore.Modules.Crm.Persistence;

public sealed class CrmDbContextFactory : IDesignTimeDbContextFactory<CrmDbContext>
{
    public CrmDbContext CreateDbContext(string[] args)
    {
        string cs = Environment.GetEnvironmentVariable("ConnectionStrings__Migrations")
            ?? "Host=localhost;Port=5432;Database=educore;Username=educore_owner;Password=design_time_only";
        var options = new DbContextOptionsBuilder<CrmDbContext>()
            .UseNpgsql(cs, n => n.MigrationsHistoryTable("__ef_migrations_crm", "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        return new CrmDbContext(options, new SystemClock(), new ScopedCurrentActor());
    }
}
