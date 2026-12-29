using System.Xml.Linq;
using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.BuildingBlocks.Infrastructure.Persistence.Security;
using EduCore.Modules.System.Persistence;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Api.Security;

/// <summary>
/// Persists ASP.NET Core DataProtection keys inside PostgreSQL (<c>data_protection_keys</c>)
/// so encrypted TOTP secrets, MFA challenges, and HR bank details survive IIS app-pool recycles
/// on MonsterASP.NET and container restarts in Docker without requiring shared disk volumes.
/// </summary>
public sealed class PostgresDataProtectionXmlRepository(IServiceScopeFactory scopeFactory) : IXmlRepository
{
    public IReadOnlyCollection<XElement> GetAllElements()
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FoundationDbContext>();
        var rawXmls = db.DataProtectionKeys
            .AsNoTracking()
            .OrderBy(k => k.Id)
            .Select(k => k.Xml)
            .ToList();

        return rawXmls.Select(XElement.Parse).ToList();
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentException.ThrowIfNullOrWhiteSpace(friendlyName);

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FoundationDbContext>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();

        var existing = db.DataProtectionKeys.FirstOrDefault(k => k.FriendlyName == friendlyName);
        if (existing is not null)
        {
            existing.Xml = element.ToString(SaveOptions.DisableFormatting);
        }
        else
        {
            db.DataProtectionKeys.Add(new DataProtectionKeyRecord
            {
                FriendlyName = friendlyName,
                Xml = element.ToString(SaveOptions.DisableFormatting),
                CreatedAtUtc = clock.UtcNow
            });
        }

        db.SaveChanges();
    }
}
