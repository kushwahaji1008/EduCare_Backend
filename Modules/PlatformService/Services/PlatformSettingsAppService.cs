using Microsoft.AspNetCore.Http;

using EduCare.BuildingBlocks.Abstractions.Ports;

using EduCare.BuildingBlocks.Security;

using EduCare.BuildingBlocks.Application.Security;

using EduCare.BuildingBlocks.Domain.Abstractions;

using EduCare.BuildingBlocks.Abstractions.Security;

using EduCare.Modules.Platform.Domain;

using EduCare.Modules.Platform.Persistence;

using Microsoft.EntityFrameworkCore;

using EduCare.BuildingBlocks.Application.Caching;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.Modules.Platform.Models;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Platform.Services;

public sealed class PlatformSettingsAppService(
    IAuthorizationPolicyContext authz,
    PlatformDbContext db,
    ITokenGenerator tokenGenerator,
    IAuditEventRecorder audit,
    IClock clock,
    DnsTxtLookupClient dnsClient,
    IServiceProvider serviceProvider)
{
    private static readonly TimeSpan DomainCacheTtl = TimeSpan.FromMinutes(10);
    private static string SettingsCacheKey(Guid tenantId) => $"tenant:{tenantId:D}:settings";
    private static string DomainCacheKey(string hostname) => $"domain:{hostname.Trim().ToLowerInvariant()}";


    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckAuthenticated(IAuthorizationPolicyContext ctx, bool allowDuringMfaSetup = false)
    {
        var session = ctx.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired && !allowDuringMfaSetup) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA enrollment required", "Your role requires MFA enrollment before accessing this resource.")); }
        return (session, null);
    }

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckPermission(IAuthorizationPolicyContext ctx, string permissionCode, bool requireTenantScope = false, bool requirePlatformScope = false)
    {
        var (session, err) = CheckAuthenticated(ctx);
        if (err is not null || session is null) { return (null, err); }
        if (requirePlatformScope && !session.IsPlatformMode) { return (null, ServiceOutcome.Fail(403, "PLATFORM_SCOPE_REQUIRED", "Platform scope required", "Switch to Platform Control Plane context to perform this action.")); }
        if (requireTenantScope && !session.ActiveTenantId.HasValue) { return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant scope required", "Select an active institution tenant to perform this action.")); }
        if (!ctx.HasPermission(permissionCode)) { return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'.")); }
        return (session, null);
    }


    public async Task<ServiceOutcome> ListDomainsAsync(CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.TenantSettingsRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var items = await db.TenantDomains.AsNoTracking()
            .Where(d => d.TenantId == tenantId)
            .OrderByDescending(d => d.IsPrimary)
            .Select(d => new { d.Id, d.Hostname, d.Status, d.IsPrimary, d.CreatedAtUtc, d.VerifiedAtUtc, d.LastCheckedAtUtc, d.VerificationError })
            .ToListAsync(ct);
        return ServiceOutcome.Ok(items);
    }



    public async Task<ServiceOutcome> AddDomainAsync(AddDomainRequest request, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.TenantSettingsWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        string host = (request.Hostname ?? string.Empty).Trim().ToLowerInvariant();
        if (!PlatformLifecycleRules.IsValidHostname(host))
        {
            return ServiceOutcome.Fail( 400, "INVALID_DOMAIN", "Invalid domain", "Provide a valid DNS hostname without protocol or path (e.g. portal.school.edu.in).");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        string dnsTxtToken = "educare-verify=" + tokenGenerator.GenerateOpaqueToken(18);
        var domain = new TenantDomain
        {
            TenantId = tenantId,
            Hostname = host,
            VerificationTokenHash = tokenGenerator.HashTokenSha256(dnsTxtToken),
            Status = "PendingVerification",
            IsPrimary = false,
            CreatedAtUtc = clock.UtcNow
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await db.TenantDomains.AnyAsync(d => d.Hostname == host, ct))
        {
            return ServiceOutcome.Fail( 409, "DOMAIN_ALREADY_CLAIMED", "Duplicate domain", "Hostname is already claimed by an institution.");
        }

        db.TenantDomains.Add(domain);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "tenant.domain_added", "tenant_domain",
            domain.Id.ToString("D"), "succeeded", host, correlationId, null, cancellationToken: ct);

        return ServiceOutcome.Created("/api/v1/tenant/domains", new
        {
            domain.Id,
            domain.Hostname,
            domain.Status,
            dnsTxtRecord = dnsTxtToken,
            txtRecordHost = $"_educare-verify.{host}"
        });
    }

    public async Task<ServiceOutcome> VerifyDomainAsync(Guid domainId, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.TenantSettingsWrite, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var domain = await db.TenantDomains.FirstOrDefaultAsync(d => d.TenantId == tenantId && d.Id == domainId, ct);
        if (domain is null)
        {
            return ServiceOutcome.Fail(404, "DOMAIN_NOT_FOUND", "Not found", "Custom domain not found.");
        }

        // Real RFC-1035 DNS TXT query — checks both _educare-verify.<host> and <host>.
        var (verifyHostRecords, verifyErr) = await dnsClient.LookupTxtAsync($"_educare-verify.{domain.Hostname}", ct);
        var (rootRecords, rootErr) = await dnsClient.LookupTxtAsync(domain.Hostname, ct);
        var allRecords = verifyHostRecords.Concat(rootRecords).ToList();

        bool matched = allRecords.Any(record =>
            string.Equals(tokenGenerator.HashTokenSha256(record.Trim()), domain.VerificationTokenHash, StringComparison.Ordinal));

        DateTimeOffset now = clock.UtcNow;
        domain.LastCheckedAtUtc = now;

        if (matched)
        {
            domain.Status = "Verified";
            domain.VerifiedAtUtc = now;
            domain.VerificationError = null;
        }
        else
        {
            domain.VerificationError = allRecords.Count == 0 && (verifyErr is not null || rootErr is not null)
                ? (verifyErr ?? rootErr)
                : $"No matching TXT record found at _educare-verify.{domain.Hostname} or {domain.Hostname}.";
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var cache = serviceProvider.GetService<IDistributedCacheService>();
        if (cache is not null)
        {
            if (matched)
            {
                await cache.SetAsync(DomainCacheKey(domain.Hostname), tenantId, DomainCacheTtl, ct);
            }
            else
            {
                await cache.RemoveAsync(DomainCacheKey(domain.Hostname), ct);
            }
        }

        await audit.RecordAsync(tenantId, null, session.UserId, "user",
            matched ? "tenant.domain_verified" : "tenant.domain_verification_pending",
            "tenant_domain", domain.Id.ToString("D"), matched ? "succeeded" : "failed",
            domain.VerificationError ?? domain.Hostname, correlationId, null, cancellationToken: ct);

        if (!matched)
        {
            return ServiceOutcome.Fail(409, "VERIFICATION_PENDING", "DNS TXT record not verified", domain.VerificationError!);
        }

        return ServiceOutcome.Ok(new { domain.Id, domain.Hostname, domain.Status, domain.VerifiedAtUtc, domain.LastCheckedAtUtc });
    }

    public async Task<ServiceOutcome> DeleteDomainAsync(Guid domainId, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.TenantSettingsWrite, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var domain = await db.TenantDomains.FirstOrDefaultAsync(d => d.TenantId == tenantId && d.Id == domainId, ct);
        if (domain is null)
        {
            return ServiceOutcome.Fail(404, "DOMAIN_NOT_FOUND", "Not found", "Custom domain not found.");
        }

        string host = domain.Hostname;
        db.TenantDomains.Remove(domain);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var cache = serviceProvider.GetService<IDistributedCacheService>();
        if (cache is not null)
        {
            await cache.RemoveAsync(DomainCacheKey(host), ct);
        }

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "tenant.domain_deleted",
            "tenant_domain", domainId.ToString("D"), "succeeded", host, correlationId, null, cancellationToken: ct);

        return ServiceOutcome.Ok(new { deleted = true, hostname = host });
    }



    public async Task<ServiceOutcome> ListHolidaysAsync(CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.TenantSettingsRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var items = await db.InstitutionHolidays.AsNoTracking()
            .Where(h => h.TenantId == tenantId)
            .OrderBy(h => h.Date)
            .ToListAsync(ct);
        return ServiceOutcome.Ok(items);
    }



    public async Task<ServiceOutcome> CreateHolidayAsync(CreateHolidayRequest request, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.TenantSettingsWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        string category = string.IsNullOrWhiteSpace(request.Category) ? "Public" : request.Category.Trim();
        if (!PlatformLifecycleRules.ValidHolidayCategories.Contains(category, StringComparer.OrdinalIgnoreCase))
        {
            return ServiceOutcome.Fail(400, "INVALID_HOLIDAY_CATEGORY", "Invalid category", $"Allowed categories: {string.Join(", ", PlatformLifecycleRules.ValidHolidayCategories)}.");
        }

        string canonicalCategory = PlatformLifecycleRules.ValidHolidayCategories.First(c => string.Equals(c, category, StringComparison.OrdinalIgnoreCase));
        var holiday = new InstitutionHoliday
        {
            TenantId = tenantId,
            BranchId = request.BranchId,
            Name = request.Name.Trim(),
            Date = request.Date,
            Category = canonicalCategory,
            IsOptional = request.IsOptional,
            Description = request.Description?.Trim(),
            CreatedAtUtc = clock.UtcNow
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.InstitutionHolidays.Add(holiday);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var cache = serviceProvider.GetService<IDistributedCacheService>();
        if (cache is not null)
        {
            await cache.RemoveAsync(SettingsCacheKey(tenantId), ct);
        }

        return ServiceOutcome.Created("/api/v1/tenant/holidays", holiday);
    }



    public async Task<ServiceOutcome> DeleteHolidayAsync(Guid holidayId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.TenantSettingsWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var holiday = await db.InstitutionHolidays.FirstOrDefaultAsync(h => h.TenantId == tenantId && h.Id == holidayId, ct);
        if (holiday is null)
        {
            return ServiceOutcome.Fail( 404, "HOLIDAY_NOT_FOUND", "Not found", "Holiday not found.");
        }

        db.InstitutionHolidays.Remove(holiday);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var cache = serviceProvider.GetService<IDistributedCacheService>();
        if (cache is not null)
        {
            await cache.RemoveAsync(SettingsCacheKey(tenantId), ct);
        }

        return ServiceOutcome.Ok(new { deleted = true });
    }



    public async Task<ServiceOutcome> ListTemplatesAsync(CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.TenantSettingsRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var items = await db.TenantTemplates.AsNoTracking()
            .Where(t => t.TenantId == tenantId)
            .OrderBy(t => t.TemplateKey)
            .ToListAsync(ct);
        return ServiceOutcome.Ok(items);
    }



    public async Task<ServiceOutcome> UpsertTemplateAsync(UpsertTemplateRequest request, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.TenantSettingsWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        string key = request.TemplateKey.Trim().ToLowerInvariant();
        string channel = request.Channel.Trim().ToLowerInvariant();
        string locale = string.IsNullOrWhiteSpace(request.Locale) ? "en-IN" : request.Locale.Trim();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var template = await db.TenantTemplates.FirstOrDefaultAsync(t =>
            t.TenantId == tenantId && t.TemplateKey == key && t.Channel == channel && t.Locale == locale, ct);

        if (template is null)
        {
            template = new TenantTemplate { TenantId = tenantId, TemplateKey = key, Channel = channel, Locale = locale };
            db.TenantTemplates.Add(template);
        }

        template.Subject = request.Subject.Trim();
        template.Body = request.Body;
        template.IsActive = request.IsActive;
        template.UpdatedAtUtc = clock.UtcNow;

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(template);
    }



}

