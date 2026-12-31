using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.BuildingBlocks.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EduCare.Modules.Storage.Persistence;

public sealed class StorageDbContextFactory : IDesignTimeDbContextFactory<StorageDbContext>
{
    public StorageDbContext CreateDbContext(string[] args)
    {
        string cs = Environment.GetEnvironmentVariable("ConnectionStrings__Migrations")
            ?? "Host=127.0.0.1;Port=5432;Database=educare;Username=educare_owner;Password=design_only";
        var options = new DbContextOptionsBuilder<StorageDbContext>()
            .UseNpgsql(cs, n => n.MigrationsHistoryTable("__ef_migrations_storage", "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        IClock clock = new SystemClock();
        ICurrentActor actor = new ScopedCurrentActor();
        return new StorageDbContext(options, clock, actor);
    }
}
