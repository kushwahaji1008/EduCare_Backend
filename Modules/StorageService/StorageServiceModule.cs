using System.Security.Cryptography;
using System.Text;
using EduCare.BuildingBlocks.Application.Storage;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using EduCare.BuildingBlocks.Infrastructure.Storage;
using EduCare.Modules.Storage.Contracts;
using EduCare.Modules.Storage.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Storage;

/// <summary>
/// HMAC-SHA256 signed, expiring, tenant-bound download ticket service (SEC-FILE-002, ACC-011).
/// Never allows cross-tenant key substitution or expired ticket redemption.
/// </summary>
public sealed class SignedDownloadTicketService(StorageTicketOptions options, IClock clock) : IDownloadTicketService
{
    public ExpiringDownloadTicket IssueTicket(Guid tenantId, Guid actorUserId, string objectKey, string fileName, TimeSpan? ttl = null)
    {
        EnsureConfigured();
        bool allowedPrefix = objectKey.StartsWith($"tenants/{tenantId:D}/", StringComparison.Ordinal)
            || objectKey.StartsWith($"tenants/{tenantId:N}/", StringComparison.Ordinal)
            || objectKey.StartsWith($"vault/tenants/{tenantId:D}/", StringComparison.Ordinal);
        if (!allowedPrefix)
        {
            throw new UnauthorizedAccessException("Storage object key does not belong to the active tenant.");
        }

        DateTimeOffset expiresAt = clock.UtcNow.Add(ttl ?? TimeSpan.FromMinutes(5));
        string payload = $"{tenantId:D}|{actorUserId:D}|{objectKey}|{fileName}|{expiresAt.ToUnixTimeSeconds()}";
        string payloadB64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(payload)).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        string sig = Sign(payloadB64);
        return new ExpiringDownloadTicket($"{payloadB64}.{sig}", tenantId, objectKey, fileName, expiresAt);
    }

    public bool TryValidateTicket(string ticketToken, Guid expectedTenantId, out string objectKey, out string fileName)
    {
        objectKey = string.Empty;
        fileName = string.Empty;
        if (string.IsNullOrWhiteSpace(options.SigningSecret) || string.IsNullOrWhiteSpace(ticketToken))
        {
            return false;
        }

        string[] parts = ticketToken.Split('.');
        if (parts.Length != 2)
        {
            return false;
        }

        string expectedSig = Sign(parts[0]);
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expectedSig), Encoding.ASCII.GetBytes(parts[1])))
        {
            return false;
        }

        string padded = parts[0].Replace('-', '+').Replace('_', '/');
        padded = padded.PadRight(padded.Length + (4 - padded.Length % 4) % 4, '=');
        string[] fields = Encoding.UTF8.GetString(Convert.FromBase64String(padded)).Split('|');
        if (fields.Length != 5
            || !Guid.TryParse(fields[0], out Guid ticketTenantId)
            || ticketTenantId != expectedTenantId
            || !long.TryParse(fields[4], out long expUnix)
            || DateTimeOffset.FromUnixTimeSeconds(expUnix) < clock.UtcNow)
        {
            return false;
        }

        objectKey = fields[2];
        fileName = fields[3];
        return objectKey.StartsWith($"tenants/{expectedTenantId:D}/", StringComparison.Ordinal)
            || objectKey.StartsWith($"tenants/{expectedTenantId:N}/", StringComparison.Ordinal)
            || objectKey.StartsWith($"vault/tenants/{expectedTenantId:D}/", StringComparison.Ordinal);
    }

    private void EnsureConfigured()
    {
        if (string.IsNullOrWhiteSpace(options.SigningSecret) || options.SigningSecret.Length < 16)
        {
            throw new EduCare.BuildingBlocks.Domain.Exceptions.ConfigurationMissingException(
                StorageTicketOptions.SectionName,
                "Download ticket signing requires 'StorageTickets__SigningSecret' (min 16 chars) in environment configuration.");
        }
    }

    private string Sign(string payloadB64)
    {
        byte[] mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(options.SigningSecret!), Encoding.ASCII.GetBytes(payloadB64));
        return Convert.ToHexStringLower(mac);
    }
}

public sealed class StorageTicketOptions
{
    public const string SectionName = "StorageTickets";
    public string? SigningSecret { get; set; }
}

public static class StorageServiceModule
{
    public static IServiceCollection AddStorageService(this IServiceCollection services, IConfiguration configuration)
    {
        string? connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Missing required connection string 'ConnectionStrings:Default' (env: ConnectionStrings__Default).");
        }

        services.AddDbContext<StorageDbContext>((sp, options) =>
        {
            options
                .UseNpgsql(connectionString, npgsql =>
                {
                    npgsql.MigrationsHistoryTable("__ef_migrations_storage", "public");
                })
                .UseSnakeCaseNamingConvention()
                .AddInterceptors(sp.GetRequiredService<TenantRlsInterceptor>());
        });

        var storageOptions = new StorageOptions();
        configuration.GetSection(StorageOptions.SectionName).Bind(storageOptions);
        services.AddSingleton(storageOptions);
        services.AddSingleton<IObjectStorageService, S3ObjectStorageService>();

        var clamAvOptions = new ClamAvOptions();
        configuration.GetSection(ClamAvOptions.SectionName).Bind(clamAvOptions);
        services.AddSingleton(clamAvOptions);
        services.AddSingleton<IMalwareScanner, ClamAvMalwareScanner>();

        var ticketOptions = new StorageTicketOptions();
        configuration.GetSection(StorageTicketOptions.SectionName).Bind(ticketOptions);
        services.AddSingleton(ticketOptions);
        services.AddSingleton<IDownloadTicketService, SignedDownloadTicketService>();
        services.AddScoped<EduCare.Modules.Storage.Services.FileDownloadService>();
        services.AddScoped<EduCare.Modules.Storage.Services.StorageQuotaService>();
        services.AddScoped<EduCare.Modules.Storage.Services.FileVaultAppService>();

        return services;
    }
}
