using EduCare.BuildingBlocks.Infrastructure.Persistence;
using EduCare.BuildingBlocks.Persistence.MultiTenancy;
using EduCare.Modules.Learning.Persistence;
using EduCare.Modules.Learning.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Learning;

public static class LearningServiceModule
{
    public static IServiceCollection AddLearningService(this IServiceCollection services, IConfiguration configuration)
    {
        _ = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing 'ConnectionStrings:Default'.");

        services.AddDbContext<LearningDbContext>((sp, options) =>
            options.UseEduCareTenantDatabase(sp, "__ef_migrations_learning"));

        services.AddScoped<LearningCacheHelper>();
        services.AddScoped<LearningAppService>();
        return services;
    }
}
