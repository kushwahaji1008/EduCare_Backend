using EduCare.BuildingBlocks.Infrastructure.Persistence;
using EduCare.Modules.Platform.Contracts;
using EduCare.Modules.Platform.Persistence;
using EduCare.Modules.Platform.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Platform;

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
        services.AddScoped<EduCare.BuildingBlocks.Abstractions.Entitlements.IEntitlementResolver, EntitlementResolverService>();

        services.AddScoped<EduCare.Modules.Platform.Services.PlatformAdminAppService>();

        services.AddSingleton<EduCare.Modules.Platform.Services.DnsTxtLookupClient>();
        services.AddScoped<EduCare.Modules.Platform.Services.PlatformSettingsAppService>();

        services.AddScoped<EduCare.Modules.Platform.Services.SystemInfoAppService>();

        services.AddScoped<EduCare.Modules.Platform.Services.TenantsAppService>();

        services.AddScoped<EduCare.Modules.Platform.Services.PlatformTenantDatabasesAppService>();
        services.AddScoped<EduCare.Modules.Platform.Services.PlatformSupportAppService>();
        services.AddScoped<EduCare.Modules.Platform.Services.PlatformNoticesAppService>();
        services.AddScoped<EduCare.Modules.Platform.Services.PlatformBillingAppService>();
        services.AddScoped<EduCare.Modules.Platform.Services.PlatformDevOpsAppService>();
        services.AddScoped<EduCare.Modules.Platform.Services.PlatformSalesAppService>();
        services.AddScoped<EduCare.Modules.Platform.Services.PlatformComplianceAppService>();
        return services;
    }
}
