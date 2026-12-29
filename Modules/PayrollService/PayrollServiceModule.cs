using EduCore.BuildingBlocks.Abstractions.MultiTenancy;
using EduCore.BuildingBlocks.Infrastructure.Persistence;
using EduCore.BuildingBlocks.Persistence.MultiTenancy;
using EduCore.Modules.Payroll.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCore.Modules.Payroll;

public static class PayrollServiceModule
{
    public static IServiceCollection AddPayrollService(this IServiceCollection services, IConfiguration configuration)
    {
        string cs = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing 'ConnectionStrings:Default'.");

        services.AddDbContext<PayrollDbContext>((sp, options) =>
            options.UseEduCoreTenantDatabase(sp, "__ef_migrations_payroll"));

        services.AddScoped<EduCore.Modules.Payroll.Services.PayrollAppService>();
        return services;
    }
}
