using EduCare.BuildingBlocks.Persistence.MultiTenancy;
using EduCare.Modules.Analytics.Services;
using EduCare.Modules.Automation.Adapters;
using EduCare.Modules.Automation.Contracts;
using EduCare.Modules.Automation.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Automation;

public static class AutomationModule
{
    public static IServiceCollection AddAutomationModule(this IServiceCollection services, IConfiguration configuration)
    {
        _ = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing 'ConnectionStrings:Default'.");

        services.AddDbContext<AutomationDbContext>((sp, options) =>
            options.UseEduCareTenantDatabase(sp, "__ef_migrations_automation"));

        var aiOptions = new AiProviderOptions();
        configuration.GetSection(AiProviderOptions.SectionName).Bind(aiOptions);
        services.AddSingleton(aiOptions);
        services.AddHttpClient<ILlmClient, OpenAiCompatibleLlmClient>();

        services.AddScoped<AiTokenMeteringService>();
        services.AddScoped<AnalyticsAppService>();
        services.AddScoped<AnalyticsIntelligenceService>();
        return services;
    }
}
