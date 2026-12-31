using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Security;
using EduCare.BuildingBlocks.Infrastructure.Security;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.BuildingBlocks.Security;

public static class SecurityServiceCollectionExtensions
{
    public static IServiceCollection AddEduCareSecurity(this IServiceCollection services)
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
