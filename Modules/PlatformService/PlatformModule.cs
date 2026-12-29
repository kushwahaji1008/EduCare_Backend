using EduCore.BuildingBlocks.Infrastructure.Persistence;
using EduCore.Modules.Platform.Contracts;
using EduCore.Modules.Platform.Persistence;
using EduCore.Modules.Platform.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCore.Modules.Platform;

public static class PlatformModule
{
    public static IServiceCollection AddPlatformModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        string? connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Missing required connection string 'ConnectionStrings:Default' (env: ConnectionStrings__Default).");
        }

        services.AddDbContext<PlatformDbContext>((sp, options) =>
        {
            options
                .UseNpgsql(connectionString, npgsql =>
                {
                    npgsql.MigrationsHistoryTable("__ef_migrations_platform", "public");
                    npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
                })
                .UseSnakeCaseNamingConvention()
                .AddInterceptors(sp.GetRequiredService<TenantRlsInterceptor>());
        });

        services.AddScoped<PlatformProvisioningService>();
        services.AddScoped<ITenantProvisioningService>(sp => sp.GetRequiredService<PlatformProvisioningService>());
        services.AddScoped<IEntitlementChecker>(sp => sp.GetRequiredService<PlatformProvisioningService>());
        services.AddScoped<EduCore.BuildingBlocks.Abstractions.Entitlements.IEntitlementResolver, EntitlementResolverService>();

        services.AddScoped<EduCore.Modules.Platform.Services.PlatformAdminAppService>();

        services.AddScoped<EduCore.Modules.Platform.Services.PlatformSettingsAppService>();

        services.AddScoped<EduCore.Modules.Platform.Services.SystemInfoAppService>();

        services.AddScoped<EduCore.Modules.Platform.Services.TenantsAppService>();

        services.AddScoped<EduCore.Modules.Platform.Services.PlatformTenantDatabasesAppService>();
        services.AddScoped<EduCore.Modules.Platform.Services.PlatformSupportAppService>();
        services.AddScoped<EduCore.Modules.Platform.Services.PlatformNoticesAppService>();
        services.AddScoped<EduCore.Modules.Platform.Services.PlatformBillingAppService>();
        services.AddScoped<EduCore.Modules.Platform.Services.PlatformDevOpsAppService>();
        services.AddScoped<EduCore.Modules.Platform.Services.PlatformSalesAppService>();
        services.AddScoped<EduCore.Modules.Platform.Services.PlatformComplianceAppService>();
        return services;
    }
}
