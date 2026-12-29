using EduCore.BuildingBlocks.Abstractions.MultiTenancy;
using EduCore.BuildingBlocks.Application.Audit;
using EduCore.BuildingBlocks.Application.Caching;
using EduCore.BuildingBlocks.Application.Outbox;
using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.BuildingBlocks.Infrastructure.Caching;
using EduCore.BuildingBlocks.Infrastructure.Context;
using EduCore.BuildingBlocks.Infrastructure.Persistence;
using EduCore.BuildingBlocks.Infrastructure.Persistence.Audit;
using EduCore.BuildingBlocks.Infrastructure.Persistence.Outbox;
using EduCore.BuildingBlocks.Infrastructure.Time;
using EduCore.BuildingBlocks.Persistence.MultiTenancy;
using EduCore.Modules.System.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace EduCore.BuildingBlocks.Persistence;

public static class PersistenceServiceCollectionExtensions
{
    public static IServiceCollection AddEduCorePersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        string cs = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing required 'ConnectionStrings:Default'.");

        services.AddSingleton<IClock, SystemClock>();
        services.AddScoped<ScopedTenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<ScopedTenantContext>());

        services.AddScoped<ScopedCurrentActor>();
        services.AddScoped<ICurrentActor>(sp => sp.GetRequiredService<ScopedCurrentActor>());
        services.AddScoped<ICorrelationContextSetter>(sp => sp.GetRequiredService<ScopedCurrentActor>());

        services.AddScoped<TenantRlsInterceptor>();
        services.AddSingleton<TenantDatabaseRouteCache>();
        services.AddScoped<ITenantDatabaseRouter, TenantDatabaseRouter>();

        services.AddDbContext<FoundationDbContext>((sp, options) =>
        {
            options.UseNpgsql(cs, npgsql =>
                {
                    npgsql.MigrationsHistoryTable("__ef_migrations_foundation", "public");
                })
                .UseSnakeCaseNamingConvention()
                .AddInterceptors(sp.GetRequiredService<TenantRlsInterceptor>());
        });

        services.AddScoped<IAuditWriter, EfAuditWriter<FoundationDbContext>>();
        services.AddScoped<IOutboxWriter, EfOutboxWriter<FoundationDbContext>>();

        var outboxOptions = new OutboxProcessorOptions();
        configuration.GetSection(OutboxProcessorOptions.SectionName).Bind(outboxOptions);
        services.AddSingleton(outboxOptions);

        var redisOptions = new RedisOptions();
        configuration.GetSection(RedisOptions.SectionName).Bind(redisOptions);
        redisOptions.ValidateOrThrow();
        services.AddSingleton(redisOptions);

        services.AddScoped<ITenantCacheKeyBuilder>(sp =>
            new TenantCacheKeyBuilder(sp.GetRequiredService<ITenantContext>(), redisOptions.KeyPrefix));

        if (redisOptions.Enabled)
        {
            services.AddSingleton<IConnectionMultiplexer>(_ =>
                ConnectionMultiplexer.Connect(redisOptions.ConnectionString!));
            services.AddSingleton<IDistributedCacheService, RedisCacheService>();
        }

        return services;
    }
}
