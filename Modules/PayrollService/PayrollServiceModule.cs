using EduCare.BuildingBlocks.Persistence.MultiTenancy;
using EduCare.Modules.Payroll.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Payroll;

public static class PayrollServiceModule
{
    public static IServiceCollection AddPayrollService(this IServiceCollection services, IConfiguration configuration)
    {
        _ = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing 'ConnectionStrings:Default'.");

        services.AddDbContext<PayrollDbContext>((sp, options) =>
            options.UseEduCareTenantDatabase(sp, "__ef_migrations_payroll"));

        services.AddScoped<Services.PayrollCacheHelper>();
        services.AddScoped<Services.PayrollConfigService>();
        services.AddScoped<Services.PayrollAppService>();
        return services;
    }
}
