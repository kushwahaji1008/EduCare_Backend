using EduCore.BuildingBlocks.Infrastructure.Context;
using EduCore.BuildingBlocks.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EduCore.Modules.System.Persistence;

/// <summary>
/// Design-time factory for `dotnet ef migrations` targeting the migration/owner connection string.
/// </summary>
public sealed class FoundationDbContextFactory : IDesignTimeDbContextFactory<FoundationDbContext>
{
    public FoundationDbContext CreateDbContext(string[] args)
    {
        string connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__Migrations")
            ?? Environment.GetEnvironmentVariable("EDUCORE_MIGRATIONS_CONNECTION")
            ?? "Host=localhost;Port=5432;Database=educore;Username=educore_owner;Password=design_time_only";

        var optionsBuilder = new DbContextOptionsBuilder<FoundationDbContext>();
        optionsBuilder
            .UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MigrationsHistoryTable("__ef_migrations_foundation", "public");
            })
            .UseSnakeCaseNamingConvention();

        return new FoundationDbContext(optionsBuilder.Options, new SystemClock(), new ScopedCurrentActor());
    }
}
