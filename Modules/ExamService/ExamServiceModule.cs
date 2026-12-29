using EduCore.BuildingBlocks.Abstractions.MultiTenancy;
using EduCore.BuildingBlocks.Infrastructure.Persistence;
using EduCore.BuildingBlocks.Persistence.MultiTenancy;
using EduCore.Modules.Exam.Adapters;
using EduCore.Modules.Exam.Contracts;
using EduCore.Modules.Exam.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCore.Modules.Exam;

public static class ExamServiceModule
{
    public static IServiceCollection AddExamService(this IServiceCollection services, IConfiguration configuration)
    {
        string cs = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing 'ConnectionStrings:Default'.");

        services.AddDbContext<ExamDbContext>((sp, options) =>
            options.UseEduCoreTenantDatabase(sp, "__ef_migrations_exam"));

        var omrOptions = new OmrOptions();
        configuration.GetSection(OmrOptions.SectionName).Bind(omrOptions);
        services.AddSingleton(omrOptions);
        services.AddHttpClient<IOmrSheetProcessor, HttpOmrSheetProcessor>();

        services.AddScoped<EduCore.Modules.Exam.Services.ExamAppService>();
        return services;
    }
}
