using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.BuildingBlocks.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EduCare.Modules.Finance.Persistence;

public sealed class FinanceDbContextFactory : IDesignTimeDbContextFactory<FinanceDbContext>
{
    public FinanceDbContext CreateDbContext(string[] args)
    {
        string cs = Environment.GetEnvironmentVariable("ConnectionStrings__Migrations")
            ?? "Host=localhost;Port=5432;Database=educare;Username=educare_owner;Password=design_time_only";
        var options = new DbContextOptionsBuilder<FinanceDbContext>()
            .UseNpgsql(cs, n => n.MigrationsHistoryTable("__ef_migrations_finance", "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        return new FinanceDbContext(options, new SystemClock(), new ScopedCurrentActor());
    }
}
