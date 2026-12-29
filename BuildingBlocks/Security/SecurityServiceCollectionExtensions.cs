using EduCore.BuildingBlocks.Abstractions.Security;
using EduCore.BuildingBlocks.Application.Security;
using EduCore.BuildingBlocks.Infrastructure.Security;
using Microsoft.Extensions.DependencyInjection;

namespace EduCore.BuildingBlocks.Security;

public static class SecurityServiceCollectionExtensions
{
    public static IServiceCollection AddEduCoreSecurity(this IServiceCollection services)
    {
        services.AddDataProtection();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<ITokenGenerator, CryptoTokenGenerator>();
        services.AddSingleton<ISecretProtector, DataProtectionSecretProtector>();
        services.AddSingleton<ITotpService, Rfc6238TotpService>();
        services.AddSingleton<IPermissionAuthorizer, PermissionAuthorizer>();
        services.AddSingleton<IResourceAuthorizer<Guid>, TenantOwnershipResourceAuthorizer>();
        services.AddSingleton<ISecretConfigurationValidator, SecretConfigurationValidator>();
        return services;
    }
}
