using EduCore.BuildingBlocks.Abstractions.MultiTenancy;
using EduCore.BuildingBlocks.Infrastructure.Persistence;
using EduCore.BuildingBlocks.Persistence.MultiTenancy;
using EduCore.Modules.Campus.Adapters;
using EduCore.Modules.Campus.Contracts;
using EduCore.Modules.Campus.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCore.Modules.Campus;

public static class CampusModule
{
    public static IServiceCollection AddCampusModule(this IServiceCollection services, IConfiguration configuration)
    {
        string cs = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing 'ConnectionStrings:Default'.");

        services.AddDbContext<CampusDbContext>((sp, options) =>
            options.UseEduCoreTenantDatabase(sp, "__ef_migrations_campus"));

        var gpsOptions = new GpsOptions();
        configuration.GetSection(GpsOptions.SectionName).Bind(gpsOptions);
        services.AddSingleton(gpsOptions);
        services.AddHttpClient<IGpsTelemetryProvider, HttpGpsTelemetryProvider>();

        services.AddScoped<EduCore.Modules.Campus.Services.CampusAppService>();
        return services;
    }
}
