using EduCore.BuildingBlocks.Abstractions.MultiTenancy;
using EduCore.BuildingBlocks.Infrastructure.Persistence;
using EduCore.BuildingBlocks.Persistence.MultiTenancy;
using EduCore.Modules.Automation.Adapters;
using EduCore.Modules.Automation.Contracts;
using EduCore.Modules.Automation.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCore.Modules.Automation;

public static class AutomationModule
{
    public static IServiceCollection AddAutomationModule(this IServiceCollection services, IConfiguration configuration)
    {
        string cs = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing 'ConnectionStrings:Default'.");

        services.AddDbContext<AutomationDbContext>((sp, options) =>
            options.UseEduCoreTenantDatabase(sp, "__ef_migrations_automation"));

        var aiOptions = new AiProviderOptions();
        configuration.GetSection(AiProviderOptions.SectionName).Bind(aiOptions);
        services.AddSingleton(aiOptions);
        services.AddHttpClient<ILlmClient, OpenAiCompatibleLlmClient>();

        services.AddScoped<EduCore.Modules.Analytics.Services.AnalyticsAppService>();
        return services;
    }
}
