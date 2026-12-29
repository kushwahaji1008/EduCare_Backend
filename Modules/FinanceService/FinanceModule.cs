using EduCore.BuildingBlocks.Abstractions.MultiTenancy;
using EduCore.BuildingBlocks.Infrastructure.Persistence;
using EduCore.BuildingBlocks.Persistence.MultiTenancy;
using EduCore.Modules.Finance.Contracts;
using EduCore.Modules.Finance.Gateways;
using EduCore.Modules.Finance.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCore.Modules.Finance;

public static class FinanceModule
{
    public static IServiceCollection AddFinanceModule(this IServiceCollection services, IConfiguration configuration)
    {
        string cs = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing 'ConnectionStrings:Default'.");

        services.AddDbContext<FinanceDbContext>((sp, options) =>
            options.UseEduCoreTenantDatabase(sp, "__ef_migrations_finance"));

        var razorpayOptions = new RazorpayOptions();
        configuration.GetSection(RazorpayOptions.SectionName).Bind(razorpayOptions);
        services.AddSingleton(razorpayOptions);
        services.AddHttpClient<IPaymentGatewayAdapter, RazorpayPaymentGateway>();

        services.AddScoped<EduCore.Modules.Finance.Services.FinanceAppService>();
        return services;
    }
}
