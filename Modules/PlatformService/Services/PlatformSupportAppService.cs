using System.Globalization;
using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Pagination;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.Modules.Platform.Domain;
using EduCare.Modules.Platform.Models;
using EduCare.Modules.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace EduCare.Modules.Platform.Services;

public sealed class PlatformSupportAppService(
    PlatformDbContext db,
    IAuthorizationPolicyContext authz,
    IAuditEventRecorder audit,
    IClock clock)
{
    private static readonly string[] ValidCategories = ["Technical", "Billing", "Security", "Onboarding", "FeatureRequest"];
    private static readonly string[] ValidPriorities = ["Low", "Normal", "High", "Critical"];
    private static readonly string[] ValidStatuses = ["Open", "InProgress", "WaitingOnTenant", "Resolved", "Closed"];
    private static readonly string[] ValidScopes = ["ReadOnlyDiagnostics", "ConfigurationAssist"];

    private (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) AuthorizePlatform(params string[] anyOfPermissions)
    {
        var session = authz.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA required", "Enroll TOTP MFA before accessing platform support.")); }
        if (!session.IsPlatformMode) { return (null, ServiceOutcome.Fail(403, "PLATFORM_SCOPE_REQUIRED", "Platform scope required", "This endpoint requires a Platform Admin session.")); }
        if (!anyOfPermissions.Any(authz.HasPermission))
        {
            return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission ({string.Join(" or ", anyOfPermissions)})."));
        }

        return (session, null);
    }

    private (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) AuthorizeAnyTenantMember()
    {
        var session = authz.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA required", "Enroll TOTP MFA before accessing support.")); }
        if (session.IsPlatformMode || !session.ActiveTenantId.HasValue) { return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant scope required", "Select an active institution tenant.")); }
        return (session, null);
    }

    private (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) AuthorizeTenant(string permissionCode)
    {
        var session = authz.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA required", "Enroll TOTP MFA before accessing support.")); }
        if (session.IsPlatformMode || !session.ActiveTenantId.HasValue) { return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant scope required", "Select an active institution tenant.")); }
        if (!authz.HasPermission(permissionCode)) { return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'.")); }
        return (session, null);
    }

    private async Task<string> NextTicketNumberAsync(CancellationToken cancellationToken)
    {
        var conn = db.Database.GetDbConnection();
        if (conn.State != global::System.Data.ConnectionState.Open)
        {
            await conn.OpenAsync(cancellationToken);
        }

        await using var cmd = conn.CreateCommand();
        cmd.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        cmd.CommandText = "SELECT nextval('public.support_ticket_seq');";
        long seq = Convert.ToInt64(await cmd.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
        return $"SUP-{clock.UtcNow.Year}-{seq.ToString("D5", CultureInfo.InvariantCulture)}";
    }

    public async Task<ServiceOutcome> ListPlatformTicketsAsync(
        int? page,
        int? pageSize,
        string? status,
        string? priority,
        Guid? tenantId,
        string? search,
        CancellationToken cancellationToken)
    {
        var (_, err) = AuthorizePlatform(PermissionCodes.PlatformTicketsRead);
        if (err is not null) { return err; }

        var paging = PageRequest.CreateClamped(page, pageSize);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        var query = db.PlatformSupportTickets.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status)) { query = query.Where(t => t.Status == status.Trim()); }
        if (!string.IsNullOrWhiteSpace(priority)) { query = query.Where(t => t.Priority == priority.Trim()); }
        if (tenantId.HasValue) { query = query.Where(t => t.TenantId == tenantId.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            string pattern = $"%{search.Trim()}%";
            query = query.Where(t => EF.Functions.ILike(t.Subject, pattern) || EF.Functions.ILike(t.TicketNumber, pattern));
        }

        long total = await query.LongCountAsync(cancellationToken);
        var rawTickets = await query
            .OrderByDescending(t => t.UpdatedAtUtc)
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .ToListAsync(cancellationToken);

        var tenantIds = rawTickets.Select(t => t.TenantId).Distinct().ToList();
        var tenantMap = await db.Tenants.AsNoTracking()
            .Where(t => tenantIds.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, t => new { t.Name, t.Slug }, cancellationToken);

        var ticketIds = rawTickets.Select(t => t.Id).ToList();
        var activeGrantsByTicket = (await db.PlatformSupportAccessGrants.AsNoTracking()
            .Where(g => ticketIds.Contains(g.TicketId) && g.Status == "Approved" && g.ExpiresAtUtc > clock.UtcNow)
            .Select(g => g.TicketId)
            .ToListAsync(cancellationToken))
            .ToHashSet();

        var items = rawTickets.Select(t => new
        {
            t.Id,
            t.TicketNumber,
            t.TenantId,
            tenantName = tenantMap.TryGetValue(t.TenantId, out var tm) ? tm.Name : "Unknown",
            tenantSlug = tenantMap.TryGetValue(t.TenantId, out var ts) ? ts.Slug : "",
            t.CreatedByEmail,
            t.AssignedToUserId,
            t.Subject,
            t.Category,
            t.Priority,
            t.Status,
            hasActiveGrant = activeGrantsByTicket.Contains(t.Id),
            t.CreatedAtUtc,
            t.UpdatedAtUtc,
            t.ResolvedAtUtc
        }).ToList<object>();

        return ServiceOutcome.Ok(new PagedResponse<object>(items, paging.Page, paging.PageSize, total));
    }

    public async Task<ServiceOutcome> CreatePlatformTicketAsync(CreateSupportTicketRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = AuthorizePlatform(PermissionCodes.PlatformTicketsManage);
        if (err is not null || session is null) { return err!; }
        if (!request.TenantId.HasValue) { return ServiceOutcome.Fail(400, "TENANT_REQUIRED", "Tenant required", "Select the institution tenant for this ticket."); }

        return await CreateTicketCoreAsync(request.TenantId.Value, session, "platform", request, correlationId, cancellationToken);
    }

    public async Task<ServiceOutcome> CreateTenantTicketAsync(CreateSupportTicketRequest request, string correlationId, CancellationToken cancellationToken)
    {
        // Any authenticated member of the active tenant (all 10 tenant roles) may raise a support ticket directly to the SaaS control plane.
        var (session, err) = AuthorizeAnyTenantMember();
        if (err is not null || session is null) { return err!; }

        // Never trust client-supplied TenantId for tenant callers.
        return await CreateTicketCoreAsync(session.ActiveTenantId!.Value, session, "tenant", request, correlationId, cancellationToken);
    }

    private async Task<ServiceOutcome> CreateTicketCoreAsync(
        Guid tenantId,
        AuthenticatedSessionSnapshot session,
        string authorType,
        CreateSupportTicketRequest request,
        string correlationId,
        CancellationToken cancellationToken)
    {
        string subject = (request.Subject ?? string.Empty).Trim();
        string body = (request.Body ?? string.Empty).Trim();
        string category = string.IsNullOrWhiteSpace(request.Category) ? "Technical" : request.Category.Trim();
        string priority = string.IsNullOrWhiteSpace(request.Priority) ? "Normal" : request.Priority.Trim();

        if (subject.Length < 4 || subject.Length > 200) { return ServiceOutcome.Fail(400, "INVALID_SUBJECT", "Invalid subject", "Subject must be 4-200 characters."); }
        if (body.Length < 10 || body.Length > 4000) { return ServiceOutcome.Fail(400, "INVALID_BODY", "Invalid message", "Description must be 10-4000 characters."); }
        if (!ValidCategories.Contains(category, StringComparer.Ordinal)) { return ServiceOutcome.Fail(400, "INVALID_CATEGORY", "Invalid category", $"Allowed categories: {string.Join(", ", ValidCategories)}."); }
        if (!ValidPriorities.Contains(priority, StringComparer.Ordinal)) { return ServiceOutcome.Fail(400, "INVALID_PRIORITY", "Invalid priority", $"Allowed priorities: {string.Join(", ", ValidPriorities)}."); }

        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        bool tenantExists = await db.Tenants.AsNoTracking().AnyAsync(t => t.Id == tenantId, cancellationToken);
        if (!tenantExists) { return ServiceOutcome.Fail(404, "TENANT_NOT_FOUND", "Not found", "Tenant not found."); }

        if (authorType == "platform")
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT set_config('app.tenant_id', {tenantId.ToString("D")}, true);", cancellationToken);
        }

        string ticketNumber = await NextTicketNumberAsync(cancellationToken);
        var ticket = new PlatformSupportTicket
        {
            TicketNumber = ticketNumber,
            TenantId = tenantId,
            CreatedByUserId = session.UserId,
            CreatedByEmail = session.Email,
            Subject = subject,
            Category = category,
            Priority = priority,
            Status = "Open",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.PlatformSupportTickets.Add(ticket);
        db.PlatformSupportTicketMessages.Add(new PlatformSupportTicketMessage
        {
            TenantId = tenantId,
            TicketId = ticket.Id,
            AuthorUserId = session.UserId,
            AuthorType = authorType,
            AuthorDisplayName = session.FullName,
            Body = body,
            IsInternalNote = false,
            CreatedAtUtc = now
        });

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(tenantId, null, session.UserId, authorType == "platform" ? "platform-admin" : "user",
            "support.ticket_created", "support_ticket", ticket.Id.ToString("D"),
            "succeeded", ticket.TicketNumber, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Created(
            authorType == "platform" ? $"/api/v1/platform/tickets/{ticket.Id}" : $"/api/v1/support/tickets/{ticket.Id}",
            new { ticket.Id, ticket.TicketNumber, ticket.TenantId, ticket.Subject, ticket.Category, ticket.Priority, ticket.Status, ticket.CreatedAtUtc });
    }

    public async Task<ServiceOutcome> GetPlatformTicketAsync(Guid ticketId, CancellationToken cancellationToken)
    {
        var (_, err) = AuthorizePlatform(PermissionCodes.PlatformTicketsRead);
        if (err is not null) { return err; }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var ticket = await db.PlatformSupportTickets.AsNoTracking().FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);
        if (ticket is null) { return ServiceOutcome.Fail(404, "TICKET_NOT_FOUND", "Not found", "Support ticket not found."); }

        var tenant = await db.Tenants.AsNoTracking().Where(t => t.Id == ticket.TenantId).Select(t => new { t.Name, t.Slug }).FirstOrDefaultAsync(cancellationToken);
        var messages = await db.PlatformSupportTicketMessages.AsNoTracking()
            .Where(m => m.TicketId == ticketId)
            .OrderBy(m => m.CreatedAtUtc)
            .Select(m => new { m.Id, m.AuthorType, m.AuthorDisplayName, m.Body, m.IsInternalNote, m.CreatedAtUtc })
            .ToListAsync(cancellationToken);

        var grants = await db.PlatformSupportAccessGrants.AsNoTracking()
            .Where(g => g.TicketId == ticketId)
            .OrderByDescending(g => g.RequestedAtUtc)
            .Select(g => new { g.Id, g.Scope, g.Reason, g.DurationMinutes, g.Status, g.RequestedByUserId, g.RequestedByEmail, g.ApprovedByUserId, g.DecisionReason, g.RequestedAtUtc, g.DecidedAtUtc, g.ExpiresAtUtc, g.RevokedAtUtc })
            .ToListAsync(cancellationToken);

        return ServiceOutcome.Ok(new
        {
            ticket.Id,
            ticket.TicketNumber,
            ticket.TenantId,
            tenantName = tenant?.Name ?? "Unknown",
            tenantSlug = tenant?.Slug ?? "",
            ticket.CreatedByEmail,
            ticket.AssignedToUserId,
            ticket.Subject,
            ticket.Category,
            ticket.Priority,
            ticket.Status,
            ticket.CreatedAtUtc,
            ticket.UpdatedAtUtc,
            ticket.ResolvedAtUtc,
            messages,
            grants
        });
    }

    public async Task<ServiceOutcome> ReplyPlatformTicketAsync(Guid ticketId, ReplySupportTicketRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = AuthorizePlatform(PermissionCodes.PlatformTicketsManage);
        if (err is not null || session is null) { return err!; }

        string body = (request.Body ?? string.Empty).Trim();
        if (body.Length < 1 || body.Length > 4000) { return ServiceOutcome.Fail(400, "INVALID_BODY", "Invalid message", "Reply must be 1-4000 characters."); }

        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var ticket = await db.PlatformSupportTickets.FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);
        if (ticket is null) { return ServiceOutcome.Fail(404, "TICKET_NOT_FOUND", "Not found", "Support ticket not found."); }

        var msg = new PlatformSupportTicketMessage
        {
            TenantId = ticket.TenantId,
            TicketId = ticket.Id,
            AuthorUserId = session.UserId,
            AuthorType = "platform",
            AuthorDisplayName = session.FullName,
            Body = body,
            IsInternalNote = request.IsInternalNote,
            CreatedAtUtc = now
        };
        db.PlatformSupportTicketMessages.Add(msg);
        if (!request.IsInternalNote && ticket.Status == "Open") { ticket.Status = "InProgress"; }
        ticket.UpdatedAtUtc = now;

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(ticket.TenantId, null, session.UserId, "platform-admin",
            request.IsInternalNote ? "support.internal_note_added" : "support.ticket_replied", "support_ticket", ticket.Id.ToString("D"),
            "succeeded", ticket.TicketNumber, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Created($"/api/v1/platform/tickets/{ticket.Id}", new { msg.Id, msg.AuthorType, msg.AuthorDisplayName, msg.Body, msg.IsInternalNote, msg.CreatedAtUtc });
    }

    public async Task<ServiceOutcome> UpdatePlatformTicketAsync(Guid ticketId, UpdateSupportTicketRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = AuthorizePlatform(PermissionCodes.PlatformTicketsManage);
        if (err is not null || session is null) { return err!; }

        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var ticket = await db.PlatformSupportTickets.FirstOrDefaultAsync(t => t.Id == ticketId, cancellationToken);
        if (ticket is null) { return ServiceOutcome.Fail(404, "TICKET_NOT_FOUND", "Not found", "Support ticket not found."); }

        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            if (!ValidStatuses.Contains(request.Status.Trim(), StringComparer.Ordinal)) { return ServiceOutcome.Fail(400, "INVALID_STATUS", "Invalid status", $"Allowed statuses: {string.Join(", ", ValidStatuses)}."); }
            ticket.Status = request.Status.Trim();
            if (ticket.Status is "Resolved" or "Closed" && ticket.ResolvedAtUtc is null) { ticket.ResolvedAtUtc = now; }
            else if (ticket.Status is "Open" or "InProgress" or "WaitingOnTenant") { ticket.ResolvedAtUtc = null; }
        }

        if (!string.IsNullOrWhiteSpace(request.Priority))
        {
            if (!ValidPriorities.Contains(request.Priority.Trim(), StringComparer.Ordinal)) { return ServiceOutcome.Fail(400, "INVALID_PRIORITY", "Invalid priority", $"Allowed priorities: {string.Join(", ", ValidPriorities)}."); }
            ticket.Priority = request.Priority.Trim();
        }

        if (request.AssignedToUserId.HasValue) { ticket.AssignedToUserId = request.AssignedToUserId; }
        ticket.UpdatedAtUtc = now;

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(ticket.TenantId, null, session.UserId, "platform-admin",
            "support.ticket_updated", "support_ticket", ticket.Id.ToString("D"),
            "succeeded", $"{ticket.Status}/{ticket.Priority}", correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new { ticket.Id, ticket.Status, ticket.Priority, ticket.AssignedToUserId, ticket.ResolvedAtUtc, ticket.UpdatedAtUtc });
    }

    public async Task<ServiceOutcome> ListPlatformGrantsAsync(string? status, CancellationToken cancellationToken, Guid? tenantId = null)
    {
        var (_, err) = AuthorizePlatform(PermissionCodes.PlatformTicketsRead, PermissionCodes.PlatformSupportAccessApprove, PermissionCodes.PlatformSecurityRead);
        if (err is not null) { return err; }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var query = db.PlatformSupportAccessGrants.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status)) { query = query.Where(g => g.Status == status.Trim()); }
        if (tenantId.HasValue) { query = query.Where(g => g.TenantId == tenantId.Value); }

        var raw = await query.OrderByDescending(g => g.RequestedAtUtc).Take(100).ToListAsync(cancellationToken);
        var tenantIds = raw.Select(g => g.TenantId).Distinct().ToList();
        var ticketIds = raw.Select(g => g.TicketId).Distinct().ToList();
        var tenants = await db.Tenants.AsNoTracking().Where(t => tenantIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);
        var tickets = await db.PlatformSupportTickets.AsNoTracking().Where(t => ticketIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.TicketNumber, cancellationToken);
        DateTimeOffset now = clock.UtcNow;

        return ServiceOutcome.Ok(raw.Select(g => new
        {
            g.Id,
            g.TenantId,
            tenantName = tenants.GetValueOrDefault(g.TenantId, "Unknown"),
            g.TicketId,
            ticketNumber = tickets.GetValueOrDefault(g.TicketId, ""),
            g.RequestedByUserId,
            g.RequestedByEmail,
            g.ApprovedByUserId,
            g.RevokedByUserId,
            g.Scope,
            g.Reason,
            g.DurationMinutes,
            effectiveStatus = g.Status == "Approved" && g.ExpiresAtUtc <= now ? "Expired" : g.Status,
            g.DecisionReason,
            g.RequestedAtUtc,
            g.DecidedAtUtc,
            g.ExpiresAtUtc,
            g.RevokedAtUtc
        }));
    }

    public async Task<ServiceOutcome> RequestSupportAccessGrantAsync(RequestSupportAccessGrantRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = AuthorizePlatform(PermissionCodes.PlatformSupportAccessRequest);
        if (err is not null || session is null) { return err!; }

        string scope = (request.Scope ?? string.Empty).Trim();
        string reason = (request.Reason ?? string.Empty).Trim();
        if (!ValidScopes.Contains(scope, StringComparer.Ordinal)) { return ServiceOutcome.Fail(400, "INVALID_SCOPE", "Invalid scope", $"Allowed scopes: {string.Join(", ", ValidScopes)}."); }
        if (reason.Length < 10 || reason.Length > 500) { return ServiceOutcome.Fail(400, "INVALID_REASON", "Reason required", "Provide a 10-500 character diagnostic justification."); }
        if (request.DurationMinutes is < 15 or > 240) { return ServiceOutcome.Fail(400, "INVALID_DURATION", "Invalid duration", "Duration must be between 15 and 240 minutes."); }

        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var ticket = await db.PlatformSupportTickets.AsNoTracking().FirstOrDefaultAsync(t => t.Id == request.TicketId, cancellationToken);
        if (ticket is null) { return ServiceOutcome.Fail(404, "TICKET_NOT_FOUND", "Not found", "A valid support ticket is required for every support-access grant."); }

        var grant = new PlatformSupportAccessGrant
        {
            TenantId = ticket.TenantId,
            TicketId = ticket.Id,
            RequestedByUserId = session.UserId,
            RequestedByEmail = session.Email,
            Scope = scope,
            Reason = reason,
            DurationMinutes = request.DurationMinutes,
            Status = "Pending",
            RequestedAtUtc = now
        };
        db.PlatformSupportAccessGrants.Add(grant);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(ticket.TenantId, null, session.UserId, "platform-admin",
            "platform.support_access_requested", "support_access_grant", grant.Id.ToString("D"),
            "succeeded", ticket.TicketNumber, correlationId, null,
            JsonSerializer.Serialize(new { grant.Scope, grant.DurationMinutes, grant.TicketId }),
            cancellationToken: cancellationToken);

        return ServiceOutcome.Created($"/api/v1/platform/support-access/{grant.Id}", grant);
    }

    public async Task<ServiceOutcome> DecideSupportAccessGrantAsync(Guid grantId, DecideSupportAccessGrantRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = AuthorizePlatform(PermissionCodes.PlatformSupportAccessApprove);
        if (err is not null || session is null) { return err!; }

        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var grant = await db.PlatformSupportAccessGrants.FirstOrDefaultAsync(g => g.Id == grantId, cancellationToken);
        if (grant is null) { return ServiceOutcome.Fail(404, "GRANT_NOT_FOUND", "Not found", "Support-access grant not found."); }
        if (grant.Status != "Pending") { return ServiceOutcome.Fail(409, "INVALID_STATE", "Already decided", $"Grant is already '{grant.Status}'."); }

        if (request.Approve && grant.RequestedByUserId == session.UserId)
        {
            return ServiceOutcome.Fail(403, "MAKER_CHECKER_REQUIRED", "Separate approver required", "You cannot approve your own support-access request.");
        }

        grant.ApprovedByUserId = session.UserId;
        grant.DecisionReason = string.IsNullOrWhiteSpace(request.DecisionReason) ? null : request.DecisionReason.Trim();
        grant.DecidedAtUtc = now;
        grant.Status = request.Approve ? "Approved" : "Rejected";
        grant.ExpiresAtUtc = request.Approve ? now.AddMinutes(grant.DurationMinutes) : null;

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(grant.TenantId, null, session.UserId, "platform-admin",
            request.Approve ? "platform.support_access_approved" : "platform.support_access_rejected",
            "support_access_grant", grant.Id.ToString("D"),
            "succeeded", grant.DecisionReason, correlationId, null,
            JsonSerializer.Serialize(new { grant.TicketId, grant.ExpiresAtUtc }),
            cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(grant);
    }

    public async Task<ServiceOutcome> RevokePlatformGrantAsync(Guid grantId, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = AuthorizePlatform(PermissionCodes.PlatformSupportAccessApprove, PermissionCodes.PlatformTenantsManage);
        if (err is not null || session is null) { return err!; }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var grant = await db.PlatformSupportAccessGrants.FirstOrDefaultAsync(g => g.Id == grantId, cancellationToken);
        if (grant is null) { return ServiceOutcome.Fail(404, "GRANT_NOT_FOUND", "Not found", "Support-access grant not found."); }
        if (grant.Status is "Rejected" or "Revoked") { return ServiceOutcome.Ok(grant); }

        grant.Status = "Revoked";
        grant.RevokedByUserId = session.UserId;
        grant.RevokedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(grant.TenantId, null, session.UserId, "platform-admin",
            "platform.support_access_revoked", "support_access_grant", grant.Id.ToString("D"),
            "succeeded", null, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(grant);
    }

    public async Task<ServiceOutcome> ListTenantTicketsAsync(int? page, int? pageSize, CancellationToken cancellationToken)
    {
        var (session, err) = AuthorizeAnyTenantMember();
        if (err is not null || session is null) { return err!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        bool isTenantAdmin = authz.HasPermission(PermissionCodes.TenantSettingsRead);
        var paging = PageRequest.CreateClamped(page, pageSize);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        var query = db.PlatformSupportTickets.AsNoTracking().Where(t => t.TenantId == tenantId);
        if (!isTenantAdmin)
        {
            // Least-privilege privacy: standard users (teachers, parents, students, staff) see only tickets they raised.
            query = query.Where(t => t.CreatedByUserId == session.UserId);
        }

        long total = await query.LongCountAsync(cancellationToken);
        var items = await query.OrderByDescending(t => t.UpdatedAtUtc)
            .Skip(paging.Skip).Take(paging.PageSize)
            .Select(t => new
            {
                t.Id,
                t.TicketNumber,
                t.Subject,
                t.Category,
                t.Priority,
                t.Status,
                t.CreatedByEmail,
                isMine = t.CreatedByUserId == session.UserId,
                t.CreatedAtUtc,
                t.UpdatedAtUtc,
                t.ResolvedAtUtc
            })
            .ToListAsync(cancellationToken);

        return ServiceOutcome.Ok(new
        {
            isTenantWideView = isTenantAdmin,
            items,
            page = paging.Page,
            pageSize = paging.PageSize,
            totalCount = total
        });
    }

    public async Task<ServiceOutcome> GetTenantTicketAsync(Guid ticketId, CancellationToken cancellationToken)
    {
        var (session, err) = AuthorizeAnyTenantMember();
        if (err is not null || session is null) { return err!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        bool isTenantAdmin = authz.HasPermission(PermissionCodes.TenantSettingsRead);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var ticket = await db.PlatformSupportTickets.AsNoTracking().FirstOrDefaultAsync(t => t.Id == ticketId && t.TenantId == tenantId, cancellationToken);
        if (ticket is null || (!isTenantAdmin && ticket.CreatedByUserId != session.UserId))
        {
            return ServiceOutcome.Fail(404, "TICKET_NOT_FOUND", "Not found", "Support ticket not found.");
        }

        // Internal platform notes are strictly hidden from tenant callers.
        var messages = await db.PlatformSupportTicketMessages.AsNoTracking()
            .Where(m => m.TenantId == tenantId && m.TicketId == ticketId && !m.IsInternalNote)
            .OrderBy(m => m.CreatedAtUtc)
            .Select(m => new { m.Id, m.AuthorType, m.AuthorDisplayName, m.Body, m.CreatedAtUtc })
            .ToListAsync(cancellationToken);

        return ServiceOutcome.Ok(new
        {
            ticket.Id,
            ticket.TicketNumber,
            ticket.Subject,
            ticket.Category,
            ticket.Priority,
            ticket.Status,
            ticket.CreatedByEmail,
            isMine = ticket.CreatedByUserId == session.UserId,
            ticket.CreatedAtUtc,
            ticket.UpdatedAtUtc,
            ticket.ResolvedAtUtc,
            messages
        });
    }

    public async Task<ServiceOutcome> ReplyTenantTicketAsync(Guid ticketId, ReplySupportTicketRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = AuthorizeAnyTenantMember();
        if (err is not null || session is null) { return err!; }

        string body = (request.Body ?? string.Empty).Trim();
        if (body.Length < 1 || body.Length > 4000) { return ServiceOutcome.Fail(400, "INVALID_BODY", "Invalid message", "Reply must be 1-4000 characters."); }

        Guid tenantId = session.ActiveTenantId!.Value;
        bool isTenantAdmin = authz.HasPermission(PermissionCodes.TenantSettingsRead);
        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var ticket = await db.PlatformSupportTickets.FirstOrDefaultAsync(t => t.Id == ticketId && t.TenantId == tenantId, cancellationToken);
        if (ticket is null || (!isTenantAdmin && ticket.CreatedByUserId != session.UserId))
        {
            return ServiceOutcome.Fail(404, "TICKET_NOT_FOUND", "Not found", "Support ticket not found.");
        }

        var msg = new PlatformSupportTicketMessage
        {
            TenantId = tenantId,
            TicketId = ticket.Id,
            AuthorUserId = session.UserId,
            AuthorType = "tenant",
            AuthorDisplayName = session.FullName,
            Body = body,
            IsInternalNote = false,
            CreatedAtUtc = now
        };
        db.PlatformSupportTicketMessages.Add(msg);
        if (ticket.Status == "WaitingOnTenant") { ticket.Status = "Open"; }
        ticket.UpdatedAtUtc = now;

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(tenantId, null, session.UserId, "user",
            "support.ticket_replied", "support_ticket", ticket.Id.ToString("D"),
            "succeeded", ticket.TicketNumber, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Created($"/api/v1/support/tickets/{ticket.Id}", new { msg.Id, msg.AuthorType, msg.AuthorDisplayName, msg.Body, msg.CreatedAtUtc });
    }

    public async Task<ServiceOutcome> ListTenantGrantsAsync(CancellationToken cancellationToken)
    {
        var (session, err) = AuthorizeTenant(PermissionCodes.TenantSettingsWrite);
        if (err is not null || session is null) { return err!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var grants = await db.PlatformSupportAccessGrants.AsNoTracking()
            .Where(g => g.TenantId == tenantId)
            .OrderByDescending(g => g.RequestedAtUtc)
            .Take(50)
            .Select(g => new
            {
                g.Id,
                g.TicketId,
                g.RequestedByEmail,
                g.Scope,
                g.Reason,
                g.DurationMinutes,
                effectiveStatus = g.Status == "Approved" && g.ExpiresAtUtc <= now ? "Expired" : g.Status,
                g.RequestedAtUtc,
                g.ExpiresAtUtc,
                g.RevokedAtUtc
            })
            .ToListAsync(cancellationToken);

        return ServiceOutcome.Ok(grants);
    }

    public async Task<ServiceOutcome> RevokeTenantGrantAsync(Guid grantId, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = AuthorizeTenant(PermissionCodes.TenantSettingsWrite);
        if (err is not null || session is null) { return err!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var grant = await db.PlatformSupportAccessGrants.FirstOrDefaultAsync(g => g.Id == grantId && g.TenantId == tenantId, cancellationToken);
        if (grant is null) { return ServiceOutcome.Fail(404, "GRANT_NOT_FOUND", "Not found", "Support-access grant not found."); }
        if (grant.Status is "Rejected" or "Revoked") { return ServiceOutcome.Ok(grant); }

        grant.Status = "Revoked";
        grant.RevokedByUserId = session.UserId;
        grant.RevokedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(tenantId, null, session.UserId, "user",
            "tenant.support_access_revoked", "support_access_grant", grant.Id.ToString("D"),
            "succeeded", "Revoked by institution administrator", correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(grant);
    }
}
