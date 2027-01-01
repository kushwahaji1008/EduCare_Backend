using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using EduCare.Modules.Identity.Contracts;
using EduCare.Modules.Identity.Persistence;
using EduCare.Modules.Identity.Security;
using EduCare.Modules.Identity.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Identity;

public static class IdentityModule
{
    public static IServiceCollection AddIdentityModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        string? connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Missing required connection string 'ConnectionStrings:Default' (env: ConnectionStrings__Default).");
        }

        services.AddDbContext<IdentityDbContext>((sp, options) =>
        {
            options
                .UseNpgsql(connectionString, npgsql =>
                {
                    npgsql.MigrationsHistoryTable("__ef_migrations_identity", "public");
                    npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
                })
                .UseSnakeCaseNamingConvention()
                .AddInterceptors(sp.GetRequiredService<TenantRlsInterceptor>());
        });

        services.AddSingleton(new MfaFeatureOptions
        {
            Enabled = configuration.GetValue("Mfa:Enabled", defaultValue: true)
        });

        services.AddScoped<AuthorizationPolicyContext>();
        services.AddScoped<IAuthorizationPolicyContext>(sp => sp.GetRequiredService<AuthorizationPolicyContext>());

        services.AddScoped<SessionAuthService>();
        services.AddScoped<ISessionAuthenticator>(sp => sp.GetRequiredService<SessionAuthService>());

        services.AddScoped<EduCare.Modules.Identity.Services.IamAppService>();

        services.AddScoped<EduCare.Modules.Identity.Services.AuthAppService>();

        services.AddScoped<EduCare.Modules.Identity.Services.PlatformStaffAppService>();
        return services;
    }
}
