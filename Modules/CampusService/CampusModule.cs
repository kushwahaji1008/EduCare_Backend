using EduCare.BuildingBlocks.Persistence.MultiTenancy;
using EduCare.Modules.Campus.Adapters;
using EduCare.Modules.Campus.Contracts;
using EduCare.Modules.Campus.Persistence;
using EduCare.Modules.Campus.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Campus;

public static class CampusModule
{
    public static IServiceCollection AddCampusModule(this IServiceCollection services, IConfiguration configuration)
    {
        _ = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing 'ConnectionStrings:Default'.");

        services.AddDbContext<CampusDbContext>((sp, options) =>
            options.UseEduCareTenantDatabase(sp, "__ef_migrations_campus"));

        var gpsOptions = new GpsOptions();
        configuration.GetSection(GpsOptions.SectionName).Bind(gpsOptions);
        services.AddSingleton(gpsOptions);
        services.AddHttpClient<IGpsTelemetryProvider, HttpGpsTelemetryProvider>();

        services.AddScoped<CampusGpsCacheService>();
        services.AddScoped<CampusAppService>();
        services.AddScoped<CampusOperationsService>();
        return services;
    }
}
