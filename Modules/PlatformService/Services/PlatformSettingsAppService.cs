using Microsoft.AspNetCore.Http;

using EduCore.BuildingBlocks.Abstractions.Ports;

using EduCore.BuildingBlocks.Security;

using EduCore.BuildingBlocks.Application.Security;

using EduCore.BuildingBlocks.Domain.Abstractions;

using EduCore.BuildingBlocks.Abstractions.Security;

using EduCore.Modules.Platform.Domain;

using EduCore.Modules.Platform.Persistence;

using Microsoft.EntityFrameworkCore;

using EduCore.BuildingBlocks.Application.Results;

using EduCore.Modules.Platform.Models;



namespace EduCore.Modules.Platform.Services;



public sealed class PlatformSettingsAppService(IAuthorizationPolicyContext authz, PlatformDbContext db, ITokenGenerator tokenGenerator, IAuditEventRecorder audit, IClock clock)

{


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
            .Select(d => new { d.Id, d.Hostname, d.Status, d.IsPrimary, d.CreatedAtUtc, d.VerifiedAtUtc })
            .ToListAsync(ct);
        return ServiceOutcome.Ok(items);
    }



    public async Task<ServiceOutcome> AddDomainAsync(AddDomainRequest request, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.TenantSettingsWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        string host = (request.Hostname ?? string.Empty).Trim().ToLowerInvariant();
        if (host.Length < 4 || !host.Contains('.', StringComparison.Ordinal) || host.Contains('/', StringComparison.Ordinal))
        {
            return ServiceOutcome.Fail( 400, "INVALID_DOMAIN", "Invalid domain", "Provide a valid DNS hostname without protocol or path.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        string dnsTxtToken = "educore-verify=" + tokenGenerator.GenerateOpaqueToken(18);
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
            return ServiceOutcome.Fail( 409, "DOMAIN_TAKEN", "Duplicate domain", "Hostname is already registered.");
        }

        db.TenantDomains.Add(domain);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "tenant.domain_added", "tenant_domain",
            domain.Id.ToString("D"), "succeeded", host, correlationId, null, cancellationToken: ct);

        return ServiceOutcome.Created("/api/v1/tenant/domains", new { domain.Id, domain.Hostname, domain.Status, dnsTxtRecord = dnsTxtToken });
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
        var holiday = new InstitutionHoliday
        {
            TenantId = tenantId,
            BranchId = request.BranchId,
            Name = request.Name.Trim(),
            Date = request.Date,
            IsOptional = request.IsOptional,
            Description = request.Description?.Trim(),
            CreatedAtUtc = clock.UtcNow
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.InstitutionHolidays.Add(holiday);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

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

