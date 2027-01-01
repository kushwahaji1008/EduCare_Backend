using EduCare.BuildingBlocks.Abstractions.MultiTenancy;
using EduCare.BuildingBlocks.Application.Audit;
using EduCare.BuildingBlocks.Application.Caching;
using EduCare.BuildingBlocks.Application.Outbox;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Caching;
using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using EduCare.BuildingBlocks.Infrastructure.Persistence.Audit;
using EduCare.BuildingBlocks.Infrastructure.Persistence.Outbox;
using EduCare.BuildingBlocks.Infrastructure.Time;
using EduCare.BuildingBlocks.Persistence.MultiTenancy;
using EduCare.Modules.System.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace EduCare.BuildingBlocks.Persistence;

public static class PersistenceServiceCollectionExtensions
{
    public static IServiceCollection AddEduCarePersistence(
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
        else
        {
            services.AddSingleton<IDistributedCacheService, DisabledDistributedCacheService>();
        }

        return services;
    }
}
