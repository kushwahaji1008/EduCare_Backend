using EduCare.BuildingBlocks.Abstractions.MultiTenancy;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using EduCare.BuildingBlocks.Persistence.MultiTenancy;
using EduCare.Modules.Crm.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Crm;

public static class CrmModule
{
    public static IServiceCollection AddCrmModule(this IServiceCollection services, IConfiguration configuration)
    {
        string cs = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing 'ConnectionStrings:Default'.");

        services.AddDbContext<CrmDbContext>((sp, options) =>
            options.UseEduCareTenantDatabase(sp, "__ef_migrations_crm"));

        services.AddScoped<EduCare.Modules.Crm.Services.AdmissionsAppService>();
        services.AddScoped<EduCare.Modules.Crm.Services.AdmissionsAnalyticsAndImportService>();
        return services;
    }
}
