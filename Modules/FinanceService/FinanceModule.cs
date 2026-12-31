using EduCare.BuildingBlocks.Persistence.MultiTenancy;
using EduCare.Modules.Finance.Contracts;
using EduCare.Modules.Finance.Gateways;
using EduCare.Modules.Finance.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Finance;

public static class FinanceModule
{
    public static IServiceCollection AddFinanceModule(this IServiceCollection services, IConfiguration configuration)
    {
        _ = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing 'ConnectionStrings:Default'.");

        services.AddDbContext<FinanceDbContext>((sp, options) =>
            options.UseEduCareTenantDatabase(sp, "__ef_migrations_finance"));

        var razorpayOptions = new RazorpayOptions();
        configuration.GetSection(RazorpayOptions.SectionName).Bind(razorpayOptions);
        services.AddSingleton(razorpayOptions);
        services.AddHttpClient<IPaymentGatewayAdapter, RazorpayPaymentGateway>();

        services.AddScoped<Services.FinanceCacheHelper>();
        services.AddScoped<Services.FinanceAppService>();
        services.AddScoped<Services.FinanceAccountingService>();
        return services;
    }
}
