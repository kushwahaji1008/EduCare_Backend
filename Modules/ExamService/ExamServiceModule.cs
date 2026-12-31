using EduCare.BuildingBlocks.Infrastructure.Persistence;
using EduCare.BuildingBlocks.Persistence.MultiTenancy;
using EduCare.Modules.Exam.Adapters;
using EduCare.Modules.Exam.Contracts;
using EduCare.Modules.Exam.Domain;
using EduCare.Modules.Exam.Persistence;
using EduCare.Modules.Exam.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Exam;

public static class ExamServiceModule
{
    public static IServiceCollection AddExamService(this IServiceCollection services, IConfiguration configuration)
    {
        _ = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing 'ConnectionStrings:Default'.");

        services.AddDbContext<ExamDbContext>((sp, options) =>
            options.UseEduCareTenantDatabase(sp, "__ef_migrations_exam"));

        var omrOptions = new OmrOptions();
        configuration.GetSection(OmrOptions.SectionName).Bind(omrOptions);
        services.AddSingleton(omrOptions);
        services.AddHttpClient<IOmrSheetProcessor, HttpOmrSheetProcessor>();
        services.AddSingleton<IOmrImportAdapter, StructuredOmrImportAdapter>();

        services.AddScoped<ExamCacheHelper>();
        services.AddScoped<ExamAppService>();
        return services;
    }
}
