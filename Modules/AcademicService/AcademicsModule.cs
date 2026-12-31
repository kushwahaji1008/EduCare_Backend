using EduCare.BuildingBlocks.Infrastructure.Persistence;
using EduCare.BuildingBlocks.Persistence.MultiTenancy;
using EduCare.Modules.Academics.Contracts;
using EduCare.Modules.Academics.Persistence;
using EduCare.Modules.Academics.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Academics;

public static class AcademicsModule
{
    public static IServiceCollection AddAcademicsModule(this IServiceCollection services, IConfiguration configuration)
    {
        _ = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing 'ConnectionStrings:Default'.");

        services.AddDbContext<AcademicsDbContext>((sp, options) =>
            options.UseEduCareTenantDatabase(sp, "__ef_migrations_academics"));

        services.AddScoped<AcademicCacheHelper>();
        services.AddScoped<AcademicsIntegrationService>();
        services.AddScoped<ITeacherAssignmentChecker>(sp => sp.GetRequiredService<AcademicsIntegrationService>());
        services.AddScoped<IAcademicStructureLookup>(sp => sp.GetRequiredService<AcademicsIntegrationService>());
        services.AddScoped<AcademicStructureService>();
        services.AddScoped<TimetableEngineService>();
        services.AddScoped<SyllabusAppService>();
        return services;
    }
}
