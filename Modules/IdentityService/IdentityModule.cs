using EduCore.BuildingBlocks.Abstractions.Security;
using EduCore.BuildingBlocks.Infrastructure.Persistence;
using EduCore.Modules.Identity.Contracts;
using EduCore.Modules.Identity.Persistence;
using EduCore.Modules.Identity.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCore.Modules.Identity;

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

        services.AddScoped<AuthorizationPolicyContext>();
        services.AddScoped<IAuthorizationPolicyContext>(sp => sp.GetRequiredService<AuthorizationPolicyContext>());

        services.AddScoped<SessionAuthService>();
        services.AddScoped<ISessionAuthenticator>(sp => sp.GetRequiredService<SessionAuthService>());

        services.AddScoped<EduCore.Modules.Identity.Services.IamAppService>();

        services.AddScoped<EduCore.Modules.Identity.Services.AuthAppService>();

        services.AddScoped<EduCore.Modules.Identity.Services.PlatformStaffAppService>();
        return services;
    }
}
