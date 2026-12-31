using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Caching;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.Modules.Platform.Domain;
using EduCare.Modules.Platform.Models;
using EduCare.Modules.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Platform.Services;

public sealed class PlatformNoticesAppService(
    PlatformDbContext db,
    IAuthorizationPolicyContext authz,
    IAuditEventRecorder audit,
    IClock clock,
    IServiceProvider serviceProvider)
{
    private const string ActiveNoticesCacheKey = "platform:active-notices";
    private static readonly TimeSpan ActiveNoticesCacheTtl = TimeSpan.FromSeconds(60);
    private sealed record ActiveNoticeCacheItem(Guid Id, string Title, string Body, string Severity, DateTimeOffset StartsAtUtc, DateTimeOffset? EndsAtUtc);
    private static readonly string[] ValidSeverities = ["Info", "Maintenance", "Degraded", "Outage"];

    private (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) AuthorizePlatform(string permissionCode)
    {
        var session = authz.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA required", "Enroll TOTP MFA before continuing.")); }
        if (!session.IsPlatformMode) { return (null, ServiceOutcome.Fail(403, "PLATFORM_SCOPE_REQUIRED", "Platform scope required", "This endpoint requires a Platform Admin session.")); }
        if (!authz.HasPermission(permissionCode)) { return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'.")); }
        return (session, null);
    }

    public async Task<ServiceOutcome> ListAllAsync(CancellationToken cancellationToken)
    {
        var (_, err) = AuthorizePlatform(PermissionCodes.PlatformNoticesRead);
        if (err is not null) { return err; }

        var notices = await db.PlatformNotices.AsNoTracking()
            .OrderByDescending(n => n.StartsAtUtc)
            .Take(100)
            .ToListAsync(cancellationToken);

        return ServiceOutcome.Ok(notices);
    }

    public async Task<ServiceOutcome> ListActiveAsync(CancellationToken cancellationToken)
    {
        var session = authz.CurrentSession;
        if (session is null) { return ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue."); }

        var cache = serviceProvider.GetService<IDistributedCacheService>();
        if (cache is not null)
        {
            var cached = await cache.GetAsync<List<ActiveNoticeCacheItem>>(ActiveNoticesCacheKey, cancellationToken);
            if (cached is not null)
            {
                return ServiceOutcome.Ok(cached);
            }
        }

        DateTimeOffset now = clock.UtcNow;
        var notices = await db.PlatformNotices.AsNoTracking()
            .Where(n => n.IsPublished && n.StartsAtUtc <= now && (n.EndsAtUtc == null || n.EndsAtUtc > now))
            .OrderByDescending(n => n.StartsAtUtc)
            .Take(10)
            .Select(n => new ActiveNoticeCacheItem(n.Id, n.Title, n.Body, n.Severity, n.StartsAtUtc, n.EndsAtUtc))
            .ToListAsync(cancellationToken);

        if (cache is not null)
        {
            await cache.SetAsync(ActiveNoticesCacheKey, notices, ActiveNoticesCacheTtl, cancellationToken);
        }

        return ServiceOutcome.Ok(notices);
    }

    public async Task<ServiceOutcome> CreateAsync(CreatePlatformNoticeRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = AuthorizePlatform(PermissionCodes.PlatformNoticesManage);
        if (err is not null || session is null) { return err!; }

        string title = (request.Title ?? string.Empty).Trim();
        string body = (request.Body ?? string.Empty).Trim();
        string severity = string.IsNullOrWhiteSpace(request.Severity) ? "Info" : request.Severity.Trim();

        if (title.Length < 4 || title.Length > 200) { return ServiceOutcome.Fail(400, "INVALID_TITLE", "Invalid title", "Title must be 4-200 characters."); }
        if (body.Length < 4 || body.Length > 2000) { return ServiceOutcome.Fail(400, "INVALID_BODY", "Invalid body", "Message body must be 4-2000 characters."); }
        if (!ValidSeverities.Contains(severity, StringComparer.Ordinal)) { return ServiceOutcome.Fail(400, "INVALID_SEVERITY", "Invalid severity", $"Allowed severities: {string.Join(", ", ValidSeverities)}."); }

        DateTimeOffset now = clock.UtcNow;
        DateTimeOffset startsAt = request.StartsAtUtc ?? now;
        if (request.EndsAtUtc.HasValue && request.EndsAtUtc.Value <= startsAt)
        {
            return ServiceOutcome.Fail(400, "INVALID_WINDOW", "Invalid window", "End time must be after start time.");
        }

        var notice = new PlatformNotice
        {
            Title = title,
            Body = body,
            Severity = severity,
            IsPublished = request.IsPublished,
            StartsAtUtc = startsAt,
            EndsAtUtc = request.EndsAtUtc,
            CreatedByUserId = session.UserId,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.PlatformNotices.Add(notice);
        await db.SaveChangesAsync(cancellationToken);

        var noticeCache = serviceProvider.GetService<IDistributedCacheService>();
        if (noticeCache is not null)
        {
            await noticeCache.RemoveAsync(ActiveNoticesCacheKey, cancellationToken);
        }

        await audit.RecordAsync(null, null, session.UserId, "platform-admin",
            "platform.notice_created", "platform_notice", notice.Id.ToString("D"),
            "succeeded", notice.Severity, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Created($"/api/v1/platform/notices/{notice.Id}", notice);
    }

    public async Task<ServiceOutcome> UpdateAsync(Guid noticeId, UpdatePlatformNoticeRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = AuthorizePlatform(PermissionCodes.PlatformNoticesManage);
        if (err is not null || session is null) { return err!; }

        var notice = await db.PlatformNotices.FirstOrDefaultAsync(n => n.Id == noticeId, cancellationToken);
        if (notice is null) { return ServiceOutcome.Fail(404, "NOTICE_NOT_FOUND", "Not found", "Notice not found."); }

        if (!string.IsNullOrWhiteSpace(request.Title))
        {
            string t = request.Title.Trim();
            if (t.Length is < 4 or > 200) { return ServiceOutcome.Fail(400, "INVALID_TITLE", "Invalid title", "Title must be 4-200 characters."); }
            notice.Title = t;
        }

        if (!string.IsNullOrWhiteSpace(request.Body))
        {
            string b = request.Body.Trim();
            if (b.Length is < 4 or > 2000) { return ServiceOutcome.Fail(400, "INVALID_BODY", "Invalid body", "Message body must be 4-2000 characters."); }
            notice.Body = b;
        }

        if (!string.IsNullOrWhiteSpace(request.Severity))
        {
            string s = request.Severity.Trim();
            if (!ValidSeverities.Contains(s, StringComparer.Ordinal)) { return ServiceOutcome.Fail(400, "INVALID_SEVERITY", "Invalid severity", $"Allowed severities: {string.Join(", ", ValidSeverities)}."); }
            notice.Severity = s;
        }

        if (request.StartsAtUtc.HasValue) { notice.StartsAtUtc = request.StartsAtUtc.Value; }
        if (request.EndsAtUtc.HasValue) { notice.EndsAtUtc = request.EndsAtUtc.Value; }
        if (notice.EndsAtUtc.HasValue && notice.EndsAtUtc.Value <= notice.StartsAtUtc)
        {
            return ServiceOutcome.Fail(400, "INVALID_WINDOW", "Invalid window", "End time must be after start time.");
        }

        if (request.IsPublished.HasValue) { notice.IsPublished = request.IsPublished.Value; }
        notice.UpdatedAtUtc = clock.UtcNow;

        await db.SaveChangesAsync(cancellationToken);

        var noticeCache = serviceProvider.GetService<IDistributedCacheService>();
        if (noticeCache is not null)
        {
            await noticeCache.RemoveAsync(ActiveNoticesCacheKey, cancellationToken);
        }

        await audit.RecordAsync(null, null, session.UserId, "platform-admin",
            "platform.notice_updated", "platform_notice", notice.Id.ToString("D"),
            "succeeded", $"published={notice.IsPublished}", correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(notice);
    }
}
