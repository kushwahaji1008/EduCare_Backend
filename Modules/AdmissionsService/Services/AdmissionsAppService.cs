using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Abstractions.Ports;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Pagination;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Application.Storage;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Domain.Exceptions;
using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Crm.Contracts;
using EduCare.Modules.Crm.Domain;
using EduCare.Modules.Crm.Models;
using EduCare.Modules.Crm.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Crm.Services;

public sealed class AdmissionsAppService(
    IPlatformTenantPort platformService,
    CrmDbContext crmDb,
    ScopedTenantContext tenantContext,
    IClock clock,
    IAuthorizationPolicyContext authz,
    IAuditEventRecorder audit,
    IStudentEnrollmentPort studentService,
    IEmployeeAvailabilityPort employeeAvailability,
    ICounsellorDirectoryPort counsellorDirectory,
    IAdmissionNotificationPort notifier,
    IEntitlementResolver entitlementResolver,
    IObjectStorageService storage,
    IMalwareScanner scanner)
{
    private static readonly string[] ValidFollowUpChannels = ["call", "visit", "whatsapp", "sms", "email", "appointment"];
    private static readonly string[] ValidDemoStatuses = ["Scheduled", "Attended", "NoShow", "Rescheduled", "Cancelled"];

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckAuthenticated(IAuthorizationPolicyContext ctx)
    {
        var session = ctx.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA enrollment required", "Your role requires MFA enrollment before accessing this resource.")); }
        return (session, null);
    }

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckPermission(
        IAuthorizationPolicyContext ctx,
        string permissionCode,
        bool requireTenantScope = true)
    {
        var (session, err) = CheckAuthenticated(ctx);
        if (err is not null || session is null) { return (null, err); }
        if (requireTenantScope && (session.IsPlatformMode || !session.ActiveTenantId.HasValue))
        {
            return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant scope required", "Select an active institution tenant to perform this action."));
        }

        if (!ctx.HasPermission(permissionCode))
        {
            return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'."));
        }

        return (session, null);
    }

    private static bool CanApproveOrManageCrm(AuthenticatedSessionSnapshot session)
        => session.Roles.Any(r => r is RoleCodes.TenantOwner or RoleCodes.TenantAdmin or RoleCodes.Principal or RoleCodes.BranchManager);

    private static bool CanOverrideMissingDocs(AuthenticatedSessionSnapshot session)
        => session.Roles.Any(r => r is RoleCodes.TenantOwner or RoleCodes.Principal);

    private void RecordStatusHistory(Guid tenantId, string entityType, Guid entityId, string fromStatus, string toStatus, Guid? actorUserId, string? reason, DateTimeOffset now)
    {
        if (string.Equals(fromStatus, toStatus, StringComparison.Ordinal))
        {
            return;
        }

        crmDb.AdmissionStatusHistories.Add(new AdmissionStatusHistory
        {
            TenantId = tenantId,
            EntityType = entityType,
            EntityId = entityId,
            PreviousStatus = fromStatus,
            NewStatus = toStatus,
            ChangedByUserId = actorUserId,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim()[..Math.Min(500, reason.Trim().Length)],
            ChangedAtUtc = now
        });
    }

    private async Task RecomputeLeadScoreAsync(Lead lead, CancellationToken ct)
    {
        string? sourceCode = lead.SourceId.HasValue
            ? await crmDb.LeadSources.AsNoTracking().Where(s => s.Id == lead.SourceId.Value).Select(s => s.Code).FirstOrDefaultAsync(ct)
            : lead.CaptureChannel;

        int completedFollowUps = await crmDb.FollowUps.AsNoTracking()
            .CountAsync(f => f.LeadId == lead.Id && f.Status == "Completed", ct);
        bool attendedDemo = await crmDb.DemoSessions.AsNoTracking()
            .AnyAsync(d => d.LeadId == lead.Id && d.Status == "Attended", ct);
        bool hasApplication = await crmDb.Admissions.AsNoTracking()
            .AnyAsync(a => a.LeadId == lead.Id && a.Status != AdmissionStatus.Withdrawn, ct);

        var settings = await crmDb.AdmissionCrmSettings.AsNoTracking().FirstOrDefaultAsync(s => s.TenantId == lead.TenantId, ct);
        var weights = new AdmissionDomainRules.ScoringWeights(
            HotThreshold: settings?.HotScoreThreshold ?? 70,
            WarmThreshold: settings?.WarmScoreThreshold ?? 40);

        var result = AdmissionDomainRules.ComputeLeadScore(
            sourceCode,
            lead.Priority,
            lead.TargetProgram,
            lead.Status,
            completedFollowUps,
            attendedDemo,
            hasApplication,
            lead.LastContactedAtUtc,
            clock.UtcNow,
            weights);

        lead.LeadScore = result.Score;
        lead.LeadScoreBand = result.Band;
        lead.ScoreBreakdownJson = result.BreakdownJson;
    }

    private async Task<Guid?> PickSmartCounsellorAsync(
        Guid tenantId,
        Guid? branchId,
        AssignmentStrategy strategy,
        CancellationToken ct)
    {
        var eligible = await counsellorDirectory.ListEligibleCounsellorsAsync(tenantId, branchId, ct);
        if (eligible.Count == 0)
        {
            return null;
        }

        if (strategy == AssignmentStrategy.LowestActiveLoad)
        {
            var counts = await crmDb.Leads.AsNoTracking()
                .Where(l => l.TenantId == tenantId && l.AssignedCounsellorUserId != null
                    && l.Status != LeadStatus.Converted && l.Status != LeadStatus.Lost && l.Status != LeadStatus.Withdrawn)
                .GroupBy(l => l.AssignedCounsellorUserId!.Value)
                .Select(g => new { UserId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.UserId, x => x.Count, ct);

            return eligible.OrderBy(c => counts.GetValueOrDefault(c.UserId, 0)).ThenBy(c => c.FullName).First().UserId;
        }

        if (strategy == AssignmentStrategy.RoundRobin)
        {
            var lastAssigned = await crmDb.LeadAssignmentHistories.AsNoTracking()
                .Where(h => h.TenantId == tenantId && h.NewCounsellorUserId != null)
                .OrderByDescending(h => h.AssignedAtUtc)
                .Select(h => h.NewCounsellorUserId)
                .FirstOrDefaultAsync(ct);

            var ordered = eligible.OrderBy(c => c.UserId).ToList();
            if (lastAssigned.HasValue)
            {
                int idx = ordered.FindIndex(c => c.UserId == lastAssigned.Value);
                if (idx >= 0)
                {
                    return ordered[(idx + 1) % ordered.Count].UserId;
                }
            }

            return ordered[0].UserId;
        }

        // BranchBased: prefer a counsellor scoped directly to this branch, else first eligible.
        if (branchId.HasValue)
        {
            var branchScoped = eligible.FirstOrDefault(c => !c.IsAllBranches && c.AllowedBranchIds.Contains(branchId.Value));
            if (branchScoped is not null)
            {
                return branchScoped.UserId;
            }
        }

        return eligible[0].UserId;
    }

    // -------------------------------------------------------------------------
    // Public Enquiry Capture (no login, slug-resolved, entitlement-checked, honeypot + duplicate safe)
    // -------------------------------------------------------------------------
    public async Task<ServiceOutcome> GetPublicInstitutionInfoAsync(string tenantSlug, CancellationToken ct)
    {
        var tenant = await platformService.ResolveTenantBySlugAsync(tenantSlug, ct);
        if (tenant is null)
        {
            return ServiceOutcome.Fail(404, "INSTITUTION_NOT_FOUND", "Not found", "Institution enquiry form is unavailable.");
        }

        bool enabled = await entitlementResolver.IsEnabledAsync(tenant.Id, EntitlementKeys.Admissions, ct);
        if (!enabled)
        {
            return ServiceOutcome.Fail(403, "ENTITLEMENT_REQUIRED", "Enquiry form unavailable", "Admissions module is not enabled for this institution.");
        }

        // Minimum public metadata only — never expose internal tenant IDs or CRM records.
        return ServiceOutcome.Ok(new
        {
            institutionName = tenant.Name,
            branches = tenant.Branches.Where(b => b.IsActive).Select(b => new { b.Name, b.Code }).ToList()
        });
    }

    public async Task<ServiceOutcome> SubmitPublicEnquiryAsync(string tenantSlug, PublicEnquiryRequest request, CancellationToken ct)
    {
        // Honeypot spam protection: silently reject bots with a generic 400.
        if (!string.IsNullOrWhiteSpace(request.Website))
        {
            return ServiceOutcome.Fail(400, "INVALID_ENQUIRY", "Invalid request", "Unable to accept enquiry submission.");
        }

        if (string.IsNullOrWhiteSpace(request.StudentName) || string.IsNullOrWhiteSpace(request.Phone))
        {
            return ServiceOutcome.Fail(400, "INVALID_ENQUIRY", "Missing details", "Student name and phone number are required.");
        }

        string normalizedPhone = AdmissionDomainRules.NormalizePhone(request.Phone);
        if (normalizedPhone.Length < 7 || normalizedPhone.Length > 15)
        {
            return ServiceOutcome.Fail(400, "INVALID_PHONE", "Invalid phone", "Enter a valid phone number.");
        }

        var tenant = await platformService.ResolveTenantBySlugAsync(tenantSlug, ct);
        if (tenant is null)
        {
            return ServiceOutcome.Fail(404, "INSTITUTION_NOT_FOUND", "Not found", "Institution enquiry form is unavailable.");
        }

        // Enforce service.admissions even for public lead creation!
        bool enabled = await entitlementResolver.IsEnabledAsync(tenant.Id, EntitlementKeys.Admissions, ct);
        if (!enabled)
        {
            return ServiceOutcome.Fail(403, "ENTITLEMENT_REQUIRED", "Admissions disabled", "This institution is not currently accepting online enquiries.");
        }

        DateTimeOffset now = clock.UtcNow;
        tenantContext.SetVerifiedTenant(tenant.Id);

        Guid? branchId = tenant.Branches.FirstOrDefault(b => b.IsActive && request.PreferredBranchId.HasValue && b.Id == request.PreferredBranchId.Value)?.Id
            ?? tenant.Branches.FirstOrDefault(b => b.IsPrimary)?.Id
            ?? tenant.Branches.FirstOrDefault(b => b.IsActive)?.Id;

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);

        // Duplicate detection inside tenant only — never reveal internal lead details to public callers!
        var existing = await crmDb.Leads.FirstOrDefaultAsync(
            l => l.TenantId == tenant.Id && l.NormalizedPhone == normalizedPhone
                && l.Status != LeadStatus.Lost && l.Status != LeadStatus.Withdrawn && l.Status != LeadStatus.Converted,
            ct);

        if (existing is not null)
        {
            crmDb.AdmissionCommunications.Add(new AdmissionCommunication
            {
                TenantId = tenant.Id,
                LeadId = existing.Id,
                Channel = "web_form",
                Direction = "inbound",
                Subject = "Duplicate public enquiry received",
                Message = $"Program: {request.TargetProgram?.Trim() ?? "Unspecified"}. Notes: {request.Notes?.Trim() ?? "—"}",
                DeliveryStatus = "Logged",
                SentAtUtc = now
            });
            existing.UpdatedAtUtc = now;
            await crmDb.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return ServiceOutcome.Created(string.Empty, new
            {
                referenceId = $"ENQ-{now:yyyyMMdd}-RECEIVED",
                message = "Thank you! Our admissions team already has your enquiry on file and will follow up shortly.",
                submittedAtUtc = now
            });
        }

        string inquiryNumber = $"ENQ-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}";
        var lead = new Lead
        {
            TenantId = tenant.Id,
            BranchId = branchId,
            InquiryNumber = inquiryNumber,
            StudentName = request.StudentName.Trim(),
            GuardianName = request.GuardianName?.Trim(),
            Phone = request.Phone.Trim(),
            NormalizedPhone = normalizedPhone,
            Email = request.Email?.Trim().ToLowerInvariant(),
            TargetProgram = request.TargetProgram?.Trim(),
            CaptureChannel = "public_form",
            Status = LeadStatus.New,
            Priority = LeadPriority.Medium,
            Notes = request.Notes?.Trim(),
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        crmDb.Leads.Add(lead);
        await crmDb.SaveChangesAsync(ct);

        RecordStatusHistory(tenant.Id, "lead", lead.Id, "None", LeadStatus.New.ToString(), null, "Public enquiry form", now);
        await RecomputeLeadScoreAsync(lead, ct);
        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ServiceOutcome.Created(string.Empty, new
        {
            inquiryNumber,
            referenceId = inquiryNumber,
            message = "Thank you! Your enquiry has been received by the admissions team.",
            submittedAtUtc = now
        });
    }

    // -------------------------------------------------------------------------
    // Settings, Checklist, Sources, Counsellors
    // -------------------------------------------------------------------------
    public async Task<ServiceOutcome> GetSettingsAsync(CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var s = await crmDb.AdmissionCrmSettings.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId, ct);
        return ServiceOutcome.Ok(new
        {
            requireVerifiedDocsBeforeApproval = s?.RequireVerifiedDocsBeforeApproval ?? true,
            allowDuplicateActiveApplications = s?.AllowDuplicateActiveApplications ?? false,
            defaultAssignmentStrategy = s?.DefaultAssignmentStrategy ?? "Manual",
            hotScoreThreshold = s?.HotScoreThreshold ?? 70,
            warmScoreThreshold = s?.WarmScoreThreshold ?? 40,
            lostReasons = DeserializeOrDefault(s?.LostReasonsJson, AdmissionDomainRules.DefaultLostReasons),
            followUpOutcomes = DeserializeOrDefault(s?.FollowUpOutcomesJson, AdmissionDomainRules.DefaultFollowUpOutcomes),
            documentCategories = AdmissionDomainRules.DocumentCategories
        });
    }

    public async Task<ServiceOutcome> UpdateSettingsAsync(UpdateAdmissionCrmSettingsRequest request, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }
        if (!session.Roles.Any(r => r is RoleCodes.TenantOwner or RoleCodes.TenantAdmin))
        {
            return ServiceOutcome.Fail(403, "FORBIDDEN", "Admin required", "Only Tenant Owner or Tenant Admin can modify admissions workflow rules.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var s = await crmDb.AdmissionCrmSettings.FirstOrDefaultAsync(x => x.TenantId == tenantId, ct);
        if (s is null)
        {
            s = new AdmissionCrmSettings { TenantId = tenantId };
            crmDb.AdmissionCrmSettings.Add(s);
        }

        s.RequireVerifiedDocsBeforeApproval = request.RequireVerifiedDocsBeforeApproval;
        s.AllowDuplicateActiveApplications = request.AllowDuplicateActiveApplications;
        s.DefaultAssignmentStrategy = string.IsNullOrWhiteSpace(request.DefaultAssignmentStrategy) ? "Manual" : request.DefaultAssignmentStrategy.Trim();
        s.HotScoreThreshold = Math.Clamp(request.HotScoreThreshold, 40, 100);
        s.WarmScoreThreshold = Math.Clamp(request.WarmScoreThreshold, 10, s.HotScoreThreshold - 1);
        if (request.LostReasons is not null) { s.LostReasonsJson = JsonSerializer.Serialize(request.LostReasons.Where(r => !string.IsNullOrWhiteSpace(r)).Select(r => r.Trim()).Distinct()); }
        if (request.FollowUpOutcomes is not null) { s.FollowUpOutcomesJson = JsonSerializer.Serialize(request.FollowUpOutcomes.Where(r => !string.IsNullOrWhiteSpace(r)).Select(r => r.Trim()).Distinct()); }
        s.UpdatedByUserId = session.UserId;
        s.UpdatedAtUtc = clock.UtcNow;

        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, session.ActiveBranchId, session.UserId, "user",
            "admissions.settings_updated", "admission_crm_settings", tenantId.ToString("D"), "succeeded", null, correlationId, null, cancellationToken: ct);

        return await GetSettingsAsync(ct);
    }

    public async Task<ServiceOutcome> ListCounsellorsAsync(Guid? branchId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }
        Guid? effectiveBranch = branchId ?? session.ActiveBranchId;
        var list = await counsellorDirectory.ListEligibleCounsellorsAsync(session.ActiveTenantId!.Value, effectiveBranch, ct);
        return ServiceOutcome.Ok(list.Select(c => new { c.UserId, c.FullName, c.Email, c.IsAllBranches, c.AllowedBranchIds }));
    }

    public async Task<ServiceOutcome> ListLeadSourcesAsync(CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }
        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await crmDb.LeadSources.AsNoTracking().OrderBy(s => s.Name)
            .Select(s => new { s.Id, s.Code, s.Name, s.IsActive, s.CreatedAtUtc })
            .ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateLeadSourceAsync(CreateLeadSourceRequest request, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }
        if (string.IsNullOrWhiteSpace(request.Code) || string.IsNullOrWhiteSpace(request.Name))
        {
            return ServiceOutcome.Fail(400, "INVALID_SOURCE", "Invalid source", "Code and name are required.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        string code = request.Code.Trim().ToUpperInvariant();
        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        if (await crmDb.LeadSources.AnyAsync(s => s.TenantId == tenantId && s.Code == code, ct))
        {
            return ServiceOutcome.Fail(409, "SOURCE_EXISTS", "Duplicate code", $"Lead source '{code}' already exists.");
        }

        var source = new LeadSource { TenantId = tenantId, Code = code, Name = request.Name.Trim(), IsActive = true, CreatedAtUtc = clock.UtcNow };
        crmDb.LeadSources.Add(source);
        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/leads/sources", new { source.Id, source.Code, source.Name, source.IsActive, source.CreatedAtUtc });
    }

    // -------------------------------------------------------------------------
    // Leads CRUD, Filtering, Duplicate Detection, Activity Timeline, Assignment
    // -------------------------------------------------------------------------
    public async Task<ServiceOutcome> ListLeadsAsync(
        LeadStatus? status,
        int? page,
        int? pageSize,
        bool? overdueOnly = null,
        Guid? branchId = null,
        Guid? sourceId = null,
        Guid? counsellorId = null,
        LeadPriority? priority = null,
        string? search = null,
        string? program = null,
        bool? unassignedOnly = null,
        bool? dueTodayOnly = null,
        DateTimeOffset? fromUtc = null,
        DateTimeOffset? toUtc = null,
        string? sortBy = null,
        CancellationToken ct = default)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }

        if (branchId.HasValue && !authz.HasBranchAccess(branchId.Value))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }

        var paging = PageRequest.CreateClamped(page, pageSize);
        DateTimeOffset now = clock.UtcNow;
        DateTimeOffset todayStart = new(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero);
        DateTimeOffset todayEnd = todayStart.AddDays(1);

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var query = crmDb.Leads.AsNoTracking().Include(l => l.Source).AsQueryable();

        if (!session.AllBranchesAllowed)
        {
            query = query.Where(l => l.BranchId == null || session.AllowedBranchIds.Contains(l.BranchId.Value));
        }

        if (branchId.HasValue) { query = query.Where(l => l.BranchId == branchId.Value); }
        if (status.HasValue) { query = query.Where(l => l.Status == status.Value); }
        if (sourceId.HasValue) { query = query.Where(l => l.SourceId == sourceId.Value); }
        if (counsellorId.HasValue) { query = query.Where(l => l.AssignedCounsellorUserId == counsellorId.Value); }
        if (priority.HasValue) { query = query.Where(l => l.Priority == priority.Value); }
        if (unassignedOnly == true) { query = query.Where(l => l.AssignedCounsellorUserId == null); }
        if (fromUtc.HasValue) { query = query.Where(l => l.CreatedAtUtc >= fromUtc.Value.ToUniversalTime()); }
        if (toUtc.HasValue) { query = query.Where(l => l.CreatedAtUtc <= toUtc.Value.ToUniversalTime()); }
        if (!string.IsNullOrWhiteSpace(program))
        {
            string pat = $"%{program.Trim()}%";
            query = query.Where(l => l.TargetProgram != null && EF.Functions.ILike(l.TargetProgram, pat));
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            string pat = $"%{search.Trim()}%";
            string norm = AdmissionDomainRules.NormalizePhone(search);
            query = query.Where(l =>
                EF.Functions.ILike(l.StudentName, pat)
                || (l.GuardianName != null && EF.Functions.ILike(l.GuardianName, pat))
                || EF.Functions.ILike(l.InquiryNumber, pat)
                || EF.Functions.ILike(l.Phone, pat)
                || (norm.Length >= 4 && l.NormalizedPhone.Contains(norm)));
        }
        if (overdueOnly == true)
        {
            query = query.Where(l => l.NextFollowUpAtUtc != null && l.NextFollowUpAtUtc < now
                && l.Status != LeadStatus.Converted && l.Status != LeadStatus.Lost && l.Status != LeadStatus.Withdrawn);
        }
        if (dueTodayOnly == true)
        {
            query = query.Where(l => l.NextFollowUpAtUtc != null && l.NextFollowUpAtUtc >= todayStart && l.NextFollowUpAtUtc < todayEnd
                && l.Status != LeadStatus.Converted && l.Status != LeadStatus.Lost && l.Status != LeadStatus.Withdrawn);
        }

        query = (sortBy ?? string.Empty).ToLowerInvariant() switch
        {
            "score_desc" => query.OrderByDescending(l => l.LeadScore).ThenByDescending(l => l.CreatedAtUtc),
            "followup_asc" => query.OrderBy(l => l.NextFollowUpAtUtc ?? DateTimeOffset.MaxValue),
            "name_asc" => query.OrderBy(l => l.StudentName),
            "oldest" => query.OrderBy(l => l.CreatedAtUtc),
            _ => query.OrderByDescending(l => l.CreatedAtUtc)
        };

        long total = await query.LongCountAsync(ct);
        var items = await query.Skip(paging.Skip).Take(paging.PageSize)
            .Select(l => new
            {
                l.Id,
                l.BranchId,
                l.SourceId,
                sourceName = l.Source != null ? l.Source.Name : l.CaptureChannel,
                l.InquiryNumber,
                l.StudentName,
                l.GuardianName,
                l.Phone,
                l.Email,
                l.TargetProgram,
                l.CaptureChannel,
                l.CampaignName,
                l.PreferredContactMethod,
                status = l.Status.ToString(),
                priority = l.Priority.ToString(),
                l.AssignedCounsellorUserId,
                l.LostReason,
                l.LeadScore,
                l.LeadScoreBand,
                l.NextFollowUpAtUtc,
                l.LastContactedAtUtc,
                followUpCount = l.FollowUps.Count,
                demoCount = l.DemoSessions.Count,
                l.CreatedAtUtc,
                l.UpdatedAtUtc
            })
            .ToListAsync(ct);

        return ServiceOutcome.Ok(new PagedResponse<object>(items, paging.Page, paging.PageSize, total));
    }

    public async Task<ServiceOutcome> GetLeadAsync(Guid leadId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var lead = await crmDb.Leads.AsNoTracking()
            .Include(l => l.Source)
            .FirstOrDefaultAsync(l => l.Id == leadId, ct);
        if (lead is null) { return ServiceOutcome.Fail(404, "LEAD_NOT_FOUND", "Not found", "Lead not found."); }
        if (lead.BranchId.HasValue && !authz.HasBranchAccess(lead.BranchId.Value))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch's lead.");
        }

        var applications = await crmDb.Admissions.AsNoTracking()
            .Where(a => a.LeadId == leadId)
            .Select(a => new { a.Id, a.ApplicationNumber, status = a.Status.ToString(), a.AcademicSessionName, a.EnrolledStudentId, a.CreatedAtUtc })
            .ToListAsync(ct);

        var scoreFactors = DeserializeScoreFactors(lead.ScoreBreakdownJson);

        return ServiceOutcome.Ok(new
        {
            lead.Id,
            lead.BranchId,
            lead.SourceId,
            sourceName = lead.Source?.Name ?? lead.CaptureChannel,
            lead.InquiryNumber,
            lead.StudentName,
            lead.GuardianName,
            lead.Phone,
            lead.NormalizedPhone,
            lead.Email,
            lead.TargetProgram,
            lead.CaptureChannel,
            lead.CampaignName,
            lead.CampaignReference,
            lead.PreferredContactMethod,
            status = lead.Status.ToString(),
            priority = lead.Priority.ToString(),
            lead.AssignedCounsellorUserId,
            lead.LostReason,
            lead.LeadScore,
            lead.LeadScoreBand,
            scoreFactors,
            lead.NextFollowUpAtUtc,
            lead.LastContactedAtUtc,
            lead.Notes,
            applications,
            lead.CreatedAtUtc,
            lead.UpdatedAtUtc
        });
    }

    public async Task<ServiceOutcome> CreateLeadAsync(CreateLeadRequest request, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }

        if (string.IsNullOrWhiteSpace(request.StudentName) || string.IsNullOrWhiteSpace(request.Phone))
        {
            return ServiceOutcome.Fail(400, "INVALID_LEAD", "Missing required fields", "Student name and phone are required.");
        }

        Guid? branchId = request.BranchId ?? session.ActiveBranchId;
        if (branchId.HasValue && !authz.HasBranchAccess(branchId.Value))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }

        string normalizedPhone = AdmissionDomainRules.NormalizePhone(request.Phone);
        if (normalizedPhone.Length < 7 || normalizedPhone.Length > 15)
        {
            return ServiceOutcome.Fail(400, "INVALID_PHONE", "Invalid phone", "Enter a valid phone number.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);

        var duplicate = await crmDb.Leads.FirstOrDefaultAsync(
            l => l.TenantId == tenantId && l.NormalizedPhone == normalizedPhone
                && l.Status != LeadStatus.Lost && l.Status != LeadStatus.Withdrawn && l.Status != LeadStatus.Converted,
            ct);

        if (duplicate is not null)
        {
            if (request.AllowDuplicateActivity)
            {
                crmDb.AdmissionCommunications.Add(new AdmissionCommunication
                {
                    TenantId = tenantId,
                    LeadId = duplicate.Id,
                    Channel = "phone",
                    Direction = "inbound",
                    Subject = "Repeat enquiry attached",
                    Message = $"Program: {request.TargetProgram?.Trim() ?? "Unspecified"}. Notes: {request.Notes?.Trim() ?? "—"}",
                    DeliveryStatus = "Logged",
                    CreatedByUserId = session.UserId,
                    SentAtUtc = now
                });
                duplicate.UpdatedAtUtc = now;
                await crmDb.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return ServiceOutcome.Ok(new { duplicateAttached = true, leadId = duplicate.Id, inquiryNumber = duplicate.InquiryNumber });
            }

            return ServiceOutcome.Fail(409, "DUPLICATE_LEAD", "Active lead already exists",
                $"An active lead ({duplicate.InquiryNumber} — {duplicate.StudentName}) already uses this phone number.");
        }

        var lead = new Lead
        {
            TenantId = tenantId,
            BranchId = branchId,
            SourceId = request.SourceId,
            InquiryNumber = $"ENQ-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}",
            StudentName = request.StudentName.Trim(),
            GuardianName = request.GuardianName?.Trim(),
            Phone = request.Phone.Trim(),
            NormalizedPhone = normalizedPhone,
            Email = request.Email?.Trim().ToLowerInvariant(),
            TargetProgram = request.TargetProgram?.Trim(),
            CaptureChannel = "manual",
            CampaignName = request.CampaignName?.Trim(),
            CampaignReference = request.CampaignReference?.Trim(),
            PreferredContactMethod = string.IsNullOrWhiteSpace(request.PreferredContactMethod) ? "phone" : request.PreferredContactMethod.Trim().ToLowerInvariant(),
            Status = LeadStatus.New,
            Priority = request.Priority,
            AssignedCounsellorUserId = session.UserId,
            NextFollowUpAtUtc = request.NextFollowUpAtUtc?.ToUniversalTime(),
            Notes = request.Notes?.Trim(),
            CreatedByUserId = session.UserId,
            UpdatedByUserId = session.UserId,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        crmDb.Leads.Add(lead);
        await crmDb.SaveChangesAsync(ct);

        crmDb.LeadAssignmentHistories.Add(new LeadAssignmentHistory
        {
            TenantId = tenantId,
            LeadId = lead.Id,
            PreviousCounsellorUserId = null,
            NewCounsellorUserId = session.UserId,
            AssignedByUserId = session.UserId,
            Strategy = "Manual",
            Reason = "Creator assigned",
            AssignedAtUtc = now
        });
        RecordStatusHistory(tenantId, "lead", lead.Id, "None", LeadStatus.New.ToString(), session.UserId, "Lead created", now);
        await RecomputeLeadScoreAsync(lead, ct);
        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, branchId, session.UserId, "user",
            "lead.created", "lead", lead.Id.ToString("D"), "succeeded", lead.InquiryNumber, correlationId, null, cancellationToken: ct);

        return ServiceOutcome.Created($"/api/v1/leads/{lead.Id}", new
        {
            lead.Id,
            lead.InquiryNumber,
            lead.StudentName,
            lead.Phone,
            status = lead.Status.ToString(),
            priority = lead.Priority.ToString(),
            lead.LeadScore,
            lead.LeadScoreBand,
            lead.AssignedCounsellorUserId,
            lead.CreatedAtUtc
        });
    }

    public async Task<ServiceOutcome> UpdateLeadAsync(Guid leadId, UpdateLeadStatusRequest request, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var lead = await crmDb.Leads.FirstOrDefaultAsync(l => l.Id == leadId, ct);
        if (lead is null) { return ServiceOutcome.Fail(404, "LEAD_NOT_FOUND", "Not found", "Lead not found."); }
        if (lead.BranchId.HasValue && !authz.HasBranchAccess(lead.BranchId.Value))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }

        string prevStatus = lead.Status.ToString();
        if (request.Status.HasValue)
        {
            if (!AdmissionDomainRules.IsValidLeadTransition(lead.Status, request.Status.Value))
            {
                return ServiceOutcome.Fail(409, "INVALID_LEAD_TRANSITION", "Invalid stage transition",
                    $"Cannot move lead from '{lead.Status}' to '{request.Status.Value}'.");
            }

            if (request.Status.Value == LeadStatus.Lost && string.IsNullOrWhiteSpace(request.LostReason))
            {
                return ServiceOutcome.Fail(400, "LOST_REASON_REQUIRED", "Lost reason required", "Provide a reason before marking a lead as Lost.");
            }

            lead.Status = request.Status.Value;
            lead.LostReason = request.Status.Value == LeadStatus.Lost ? request.LostReason?.Trim() : null;
        }

        if (request.Priority.HasValue) { lead.Priority = request.Priority.Value; }
        if (!string.IsNullOrWhiteSpace(request.StudentName)) { lead.StudentName = request.StudentName.Trim(); }
        if (request.GuardianName is not null) { lead.GuardianName = string.IsNullOrWhiteSpace(request.GuardianName) ? null : request.GuardianName.Trim(); }
        if (!string.IsNullOrWhiteSpace(request.Phone))
        {
            string norm = AdmissionDomainRules.NormalizePhone(request.Phone);
            if (norm.Length < 7 || norm.Length > 15) { return ServiceOutcome.Fail(400, "INVALID_PHONE", "Invalid phone", "Enter a valid phone number."); }
            lead.Phone = request.Phone.Trim();
            lead.NormalizedPhone = norm;
        }
        if (request.Email is not null) { lead.Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim().ToLowerInvariant(); }
        if (request.TargetProgram is not null) { lead.TargetProgram = string.IsNullOrWhiteSpace(request.TargetProgram) ? null : request.TargetProgram.Trim(); }
        if (request.PreferredContactMethod is not null) { lead.PreferredContactMethod = request.PreferredContactMethod.Trim().ToLowerInvariant(); }
        if (request.Notes is not null) { lead.Notes = request.Notes.Trim(); }
        if (request.BranchId.HasValue)
        {
            if (!authz.HasBranchAccess(request.BranchId.Value)) { return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You cannot transfer a lead to an unauthorized branch."); }
            lead.BranchId = request.BranchId.Value;
        }
        if (request.AssignedCounsellorUserId.HasValue && request.AssignedCounsellorUserId != lead.AssignedCounsellorUserId)
        {
            bool eligible = await counsellorDirectory.IsEligibleCounsellorAsync(tenantId, request.AssignedCounsellorUserId.Value, lead.BranchId, ct);
            if (!eligible) { return ServiceOutcome.Fail(400, "INVALID_COUNSELLOR", "Invalid counsellor", "Selected user is not an eligible counsellor for this tenant/branch."); }
            crmDb.LeadAssignmentHistories.Add(new LeadAssignmentHistory
            {
                TenantId = tenantId,
                LeadId = lead.Id,
                PreviousCounsellorUserId = lead.AssignedCounsellorUserId,
                NewCounsellorUserId = request.AssignedCounsellorUserId,
                AssignedByUserId = session.UserId,
                Strategy = "Manual",
                AssignedAtUtc = now
            });
            lead.AssignedCounsellorUserId = request.AssignedCounsellorUserId;
        }

        if (request.NextFollowUpAtUtc.HasValue) { lead.NextFollowUpAtUtc = request.NextFollowUpAtUtc.Value.ToUniversalTime(); }
        lead.UpdatedByUserId = session.UserId;
        lead.UpdatedAtUtc = now;

        RecordStatusHistory(tenantId, "lead", lead.Id, prevStatus, lead.Status.ToString(), session.UserId, request.LostReason, now);
        await RecomputeLeadScoreAsync(lead, ct);
        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, lead.BranchId, session.UserId, "user",
            "lead.updated", "lead", lead.Id.ToString("D"), "succeeded", $"{prevStatus} -> {lead.Status}", correlationId, null, cancellationToken: ct);

        return ServiceOutcome.Ok(new
        {
            lead.Id,
            lead.InquiryNumber,
            status = lead.Status.ToString(),
            priority = lead.Priority.ToString(),
            lead.LostReason,
            lead.AssignedCounsellorUserId,
            lead.LeadScore,
            lead.LeadScoreBand,
            lead.NextFollowUpAtUtc,
            lead.UpdatedAtUtc
        });
    }

    public async Task<ServiceOutcome> AssignLeadAsync(Guid leadId, AssignLeadRequest request, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var lead = await crmDb.Leads.FirstOrDefaultAsync(l => l.Id == leadId, ct);
        if (lead is null) { return ServiceOutcome.Fail(404, "LEAD_NOT_FOUND", "Not found", "Lead not found."); }
        if (lead.BranchId.HasValue && !authz.HasBranchAccess(lead.BranchId.Value))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }

        Guid? targetUserId = request.CounsellorUserId;
        if (request.Strategy == AssignmentStrategy.Manual)
        {
            if (!targetUserId.HasValue) { return ServiceOutcome.Fail(400, "COUNSELLOR_REQUIRED", "Counsellor required", "Select a counsellor for manual assignment."); }
            bool eligible = await counsellorDirectory.IsEligibleCounsellorAsync(tenantId, targetUserId.Value, lead.BranchId, ct);
            if (!eligible) { return ServiceOutcome.Fail(400, "INVALID_COUNSELLOR", "Invalid counsellor", "Selected user is not an active eligible counsellor for this branch."); }
        }
        else
        {
            targetUserId = await PickSmartCounsellorAsync(tenantId, lead.BranchId, request.Strategy, ct);
            if (!targetUserId.HasValue) { return ServiceOutcome.Fail(404, "NO_ELIGIBLE_COUNSELLOR", "No counsellor available", "No eligible counsellors found for this tenant/branch."); }
        }

        Guid? prev = lead.AssignedCounsellorUserId;
        lead.AssignedCounsellorUserId = targetUserId;
        lead.UpdatedByUserId = session.UserId;
        lead.UpdatedAtUtc = now;

        crmDb.LeadAssignmentHistories.Add(new LeadAssignmentHistory
        {
            TenantId = tenantId,
            LeadId = lead.Id,
            PreviousCounsellorUserId = prev,
            NewCounsellorUserId = targetUserId,
            AssignedByUserId = session.UserId,
            Strategy = request.Strategy.ToString(),
            Reason = request.Reason?.Trim(),
            AssignedAtUtc = now
        });

        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await notifier.NotifyAsync(new AdmissionNotificationPortRequest(
            tenantId, lead.BranchId, targetUserId, null, null,
            $"lead.assigned:{lead.Id}:{targetUserId}",
            "New lead assigned",
            $"Lead {lead.InquiryNumber} ({lead.StudentName}) has been assigned to you."), ct);

        await audit.RecordAsync(tenantId, lead.BranchId, session.UserId, "user",
            "lead.assigned", "lead", lead.Id.ToString("D"), "succeeded", $"{request.Strategy}:{targetUserId}", correlationId, null, cancellationToken: ct);

        return ServiceOutcome.Ok(new { lead.Id, previousCounsellorUserId = prev, assignedCounsellorUserId = targetUserId, strategy = request.Strategy.ToString() });
    }

    public async Task<ServiceOutcome> BulkAssignLeadsAsync(BulkAssignLeadsRequest request, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }
        if (!CanApproveOrManageCrm(session))
        {
            return ServiceOutcome.Fail(403, "FORBIDDEN", "Manager role required", "Only Tenant Owner, Tenant Admin, Principal, or Branch Manager can bulk-assign leads.");
        }
        if (request.LeadIds is null || request.LeadIds.Count == 0 || request.LeadIds.Count > 200)
        {
            return ServiceOutcome.Fail(400, "INVALID_BULK_LIST", "Invalid selection", "Provide between 1 and 200 lead IDs.");
        }

        int assignedCount = 0;
        var errors = new List<object>();
        foreach (Guid leadId in request.LeadIds.Distinct())
        {
            var res = await AssignLeadAsync(leadId, new AssignLeadRequest(request.CounsellorUserId, request.Strategy, request.Reason), correlationId, ct);
            if (res.StatusCode is >= 200 and < 300) { assignedCount++; }
            else { errors.Add(new { leadId, statusCode = res.StatusCode, error = res.Detail }); }
        }

        return ServiceOutcome.Ok(new { assignedCount, failedCount = errors.Count, errors });
    }

    public async Task<ServiceOutcome> ListLeadActivitiesAsync(Guid leadId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var lead = await crmDb.Leads.AsNoTracking().FirstOrDefaultAsync(l => l.Id == leadId, ct);
        if (lead is null) { return ServiceOutcome.Fail(404, "LEAD_NOT_FOUND", "Not found", "Lead not found."); }
        if (lead.BranchId.HasValue && !authz.HasBranchAccess(lead.BranchId.Value))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }

        var followUps = await crmDb.FollowUps.AsNoTracking().Where(f => f.LeadId == leadId).ToListAsync(ct);
        var demos = await crmDb.DemoSessions.AsNoTracking().Where(d => d.LeadId == leadId).ToListAsync(ct);
        var assignments = await crmDb.LeadAssignmentHistories.AsNoTracking().Where(h => h.LeadId == leadId).ToListAsync(ct);
        var statuses = await crmDb.AdmissionStatusHistories.AsNoTracking().Where(s => s.EntityType == "lead" && s.EntityId == leadId).ToListAsync(ct);
        var comms = await crmDb.AdmissionCommunications.AsNoTracking().Where(c => c.LeadId == leadId).ToListAsync(ct);

        var timeline = new List<object>();
        timeline.Add(new { type = "lead_created", occurredAtUtc = lead.CreatedAtUtc, title = "Lead captured", detail = $"{lead.CaptureChannel} · {lead.InquiryNumber}", actorUserId = lead.CreatedByUserId });
        foreach (var f in followUps)
        {
            timeline.Add(new { type = "follow_up", occurredAtUtc = f.OccurredAtUtc, title = $"Follow-up ({f.Channel}) — {f.Status}", detail = $"{f.Summary}{(f.Outcome is null ? "" : $" · Outcome: {f.Outcome}")}", actorUserId = f.ActorUserId });
        }
        foreach (var d in demos)
        {
            timeline.Add(new { type = "demo", occurredAtUtc = d.ScheduledAtUtc, title = $"Demo ({d.Status})", detail = $"{d.Topic}{(d.FacultyName is null ? "" : $" · {d.FacultyName}")}", actorUserId = d.CreatedByUserId });
        }
        foreach (var a in assignments)
        {
            timeline.Add(new { type = "assignment", occurredAtUtc = a.AssignedAtUtc, title = $"Counsellor assigned ({a.Strategy})", detail = a.Reason ?? $"Assigned to {a.NewCounsellorUserId}", actorUserId = (Guid?)a.AssignedByUserId });
        }
        foreach (var s in statuses)
        {
            timeline.Add(new { type = "status_change", occurredAtUtc = s.ChangedAtUtc, title = $"{s.PreviousStatus} → {s.NewStatus}", detail = s.Reason ?? string.Empty, actorUserId = s.ChangedByUserId });
        }
        foreach (var c in comms)
        {
            timeline.Add(new { type = "communication", occurredAtUtc = c.SentAtUtc, title = $"{c.Direction} {c.Channel}", detail = $"{c.Subject ?? ""} {c.Message}".Trim(), actorUserId = c.CreatedByUserId });
        }

        var ordered = timeline
            .OrderByDescending(item => (DateTimeOffset)item.GetType().GetProperty("occurredAtUtc")!.GetValue(item)!)
            .ToList();

        return ServiceOutcome.Ok(ordered);
    }

    public async Task<ServiceOutcome> LogLeadCommunicationAsync(Guid leadId, LogCommunicationRequest request, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }
        if (string.IsNullOrWhiteSpace(request.Message)) { return ServiceOutcome.Fail(400, "INVALID_MESSAGE", "Message required", "Message body is required."); }

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var lead = await crmDb.Leads.FirstOrDefaultAsync(l => l.Id == leadId, ct);
        if (lead is null) { return ServiceOutcome.Fail(404, "LEAD_NOT_FOUND", "Not found", "Lead not found."); }
        if (lead.BranchId.HasValue && !authz.HasBranchAccess(lead.BranchId.Value))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }

        DateTimeOffset now = clock.UtcNow;
        var comm = new AdmissionCommunication
        {
            TenantId = session.ActiveTenantId!.Value,
            LeadId = leadId,
            Channel = request.Channel.Trim().ToLowerInvariant(),
            Direction = string.Equals(request.Direction, "inbound", StringComparison.OrdinalIgnoreCase) ? "inbound" : "outbound",
            Subject = request.Subject?.Trim(),
            Message = request.Message.Trim(),
            DeliveryStatus = "Logged",
            CreatedByUserId = session.UserId,
            SentAtUtc = now
        };
        crmDb.AdmissionCommunications.Add(comm);
        lead.LastContactedAtUtc = now;
        lead.UpdatedAtUtc = now;
        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/leads/{leadId}/activities", comm);
    }

    // -------------------------------------------------------------------------
    // Follow-Ups (List, Add, Complete with mandatory outcome, Reschedule preserving history)
    // -------------------------------------------------------------------------
    public async Task<ServiceOutcome> ListLeadFollowUpsAsync(Guid leadId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }
        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var lead = await crmDb.Leads.AsNoTracking().FirstOrDefaultAsync(l => l.Id == leadId, ct);
        if (lead is null) { return ServiceOutcome.Fail(404, "LEAD_NOT_FOUND", "Not found", "Lead not found."); }
        if (lead.BranchId.HasValue && !authz.HasBranchAccess(lead.BranchId.Value))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }

        var items = await crmDb.FollowUps.AsNoTracking()
            .Where(f => f.LeadId == leadId)
            .OrderByDescending(f => f.OccurredAtUtc)
            .Select(f => new { f.Id, f.LeadId, f.ActorUserId, f.Channel, f.Summary, f.Outcome, f.Status, f.ScheduledNextAtUtc, f.CompletedAtUtc, f.RescheduledFromId, f.OccurredAtUtc })
            .ToListAsync(ct);
        return ServiceOutcome.Ok(items);
    }

    public async Task<ServiceOutcome> ListFollowUpsWorkspaceAsync(string? bucket, Guid? branchId, Guid? counsellorId, int? page, int? pageSize, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }
        if (branchId.HasValue && !authz.HasBranchAccess(branchId.Value))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }

        DateTimeOffset now = clock.UtcNow;
        DateTimeOffset todayStart = new(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero);
        DateTimeOffset todayEnd = todayStart.AddDays(1);
        var paging = PageRequest.CreateClamped(page, pageSize);

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var query = crmDb.FollowUps.AsNoTracking().Include(f => f.Lead).AsQueryable();

        if (!session.AllBranchesAllowed)
        {
            query = query.Where(f => f.BranchId == null || session.AllowedBranchIds.Contains(f.BranchId.Value));
        }
        if (branchId.HasValue) { query = query.Where(f => f.BranchId == branchId.Value); }
        if (counsellorId.HasValue) { query = query.Where(f => f.ActorUserId == counsellorId.Value || (f.Lead != null && f.Lead.AssignedCounsellorUserId == counsellorId.Value)); }

        query = (bucket ?? "all").ToLowerInvariant() switch
        {
            "today" => query.Where(f => f.Status == "Scheduled" && f.ScheduledNextAtUtc != null && f.ScheduledNextAtUtc >= todayStart && f.ScheduledNextAtUtc < todayEnd),
            "overdue" => query.Where(f => f.Status == "Scheduled" && f.ScheduledNextAtUtc != null && f.ScheduledNextAtUtc < now),
            "upcoming" => query.Where(f => f.Status == "Scheduled" && f.ScheduledNextAtUtc != null && f.ScheduledNextAtUtc >= todayEnd),
            "completed" => query.Where(f => f.Status == "Completed"),
            "missed" => query.Where(f => f.Status == "Missed"),
            _ => query
        };

        long total = await query.LongCountAsync(ct);
        var items = await query.OrderBy(f => f.Status == "Scheduled" ? (f.ScheduledNextAtUtc ?? f.OccurredAtUtc) : f.OccurredAtUtc)
            .Skip(paging.Skip).Take(paging.PageSize)
            .Select(f => new
            {
                f.Id,
                f.LeadId,
                leadInquiryNumber = f.Lead != null ? f.Lead.InquiryNumber : "",
                studentName = f.Lead != null ? f.Lead.StudentName : "",
                phone = f.Lead != null ? f.Lead.Phone : "",
                f.BranchId,
                f.ActorUserId,
                f.Channel,
                f.Summary,
                f.Outcome,
                f.Status,
                f.ScheduledNextAtUtc,
                f.CompletedAtUtc,
                f.OccurredAtUtc,
                isOverdue = f.Status == "Scheduled" && f.ScheduledNextAtUtc != null && f.ScheduledNextAtUtc < now
            })
            .ToListAsync(ct);

        return ServiceOutcome.Ok(new PagedResponse<object>(items, paging.Page, paging.PageSize, total));
    }

    public async Task<ServiceOutcome> AddFollowUpAsync(Guid leadId, CreateFollowUpRequest request, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }

        string channel = (request.Channel ?? "call").Trim().ToLowerInvariant();
        if (!ValidFollowUpChannels.Contains(channel, StringComparer.Ordinal))
        {
            return ServiceOutcome.Fail(400, "INVALID_CHANNEL", "Invalid channel", $"Allowed channels: {string.Join(", ", ValidFollowUpChannels)}.");
        }
        if (string.IsNullOrWhiteSpace(request.Summary))
        {
            return ServiceOutcome.Fail(400, "SUMMARY_REQUIRED", "Summary required", "Follow-up summary is required.");
        }

        string status = string.Equals(request.Status, "Scheduled", StringComparison.OrdinalIgnoreCase) ? "Scheduled" : "Completed";
        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var lead = await crmDb.Leads.FirstOrDefaultAsync(l => l.Id == leadId, ct);
        if (lead is null) { return ServiceOutcome.Fail(404, "LEAD_NOT_FOUND", "Not found", "Lead not found."); }
        if (lead.BranchId.HasValue && !authz.HasBranchAccess(lead.BranchId.Value))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }

        var followUp = new FollowUp
        {
            TenantId = tenantId,
            BranchId = lead.BranchId,
            LeadId = leadId,
            ActorUserId = session.UserId,
            Channel = channel,
            Summary = request.Summary.Trim(),
            Outcome = request.Outcome?.Trim(),
            Status = status,
            ScheduledNextAtUtc = request.ScheduledNextAtUtc?.ToUniversalTime(),
            CompletedAtUtc = status == "Completed" ? now : null,
            OccurredAtUtc = now
        };
        crmDb.FollowUps.Add(followUp);

        string prevStatus = lead.Status.ToString();
        if (lead.Status == LeadStatus.New)
        {
            lead.Status = status == "Scheduled" ? LeadStatus.FollowUpScheduled : LeadStatus.Contacted;
        }
        else if (status == "Scheduled" && lead.Status == LeadStatus.Contacted)
        {
            lead.Status = LeadStatus.FollowUpScheduled;
        }

        if (status == "Completed") { lead.LastContactedAtUtc = now; }
        if (request.ScheduledNextAtUtc.HasValue) { lead.NextFollowUpAtUtc = request.ScheduledNextAtUtc.Value.ToUniversalTime(); }
        lead.UpdatedByUserId = session.UserId;
        lead.UpdatedAtUtc = now;

        RecordStatusHistory(tenantId, "lead", lead.Id, prevStatus, lead.Status.ToString(), session.UserId, $"Follow-up ({channel})", now);
        await crmDb.SaveChangesAsync(ct);
        await RecomputeLeadScoreAsync(lead, ct);
        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ServiceOutcome.Created($"/api/v1/leads/{leadId}/follow-ups", followUp);
    }

    public async Task<ServiceOutcome> CompleteFollowUpAsync(Guid followUpId, CompleteFollowUpRequest request, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }
        if (string.IsNullOrWhiteSpace(request.Outcome))
        {
            return ServiceOutcome.Fail(400, "OUTCOME_REQUIRED", "Outcome required", "A completed follow-up must record an outcome.");
        }

        DateTimeOffset now = clock.UtcNow;
        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var fu = await crmDb.FollowUps.Include(f => f.Lead).FirstOrDefaultAsync(f => f.Id == followUpId, ct);
        if (fu is null) { return ServiceOutcome.Fail(404, "FOLLOWUP_NOT_FOUND", "Not found", "Follow-up not found."); }
        if (fu.BranchId.HasValue && !authz.HasBranchAccess(fu.BranchId.Value))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }

        fu.Status = "Completed";
        fu.Outcome = request.Outcome.Trim();
        if (!string.IsNullOrWhiteSpace(request.Summary)) { fu.Summary = request.Summary.Trim(); }
        fu.CompletedAtUtc = now;

        if (fu.Lead is not null)
        {
            fu.Lead.LastContactedAtUtc = now;
            if (request.NextFollowUpAtUtc.HasValue)
            {
                fu.Lead.NextFollowUpAtUtc = request.NextFollowUpAtUtc.Value.ToUniversalTime();
                crmDb.FollowUps.Add(new FollowUp
                {
                    TenantId = fu.TenantId,
                    BranchId = fu.BranchId,
                    LeadId = fu.LeadId,
                    ActorUserId = session.UserId,
                    Channel = fu.Channel,
                    Summary = "Next scheduled follow-up",
                    Status = "Scheduled",
                    ScheduledNextAtUtc = request.NextFollowUpAtUtc.Value.ToUniversalTime(),
                    OccurredAtUtc = now
                });
            }
            fu.Lead.UpdatedAtUtc = now;
            await RecomputeLeadScoreAsync(fu.Lead, ct);
        }

        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(fu);
    }

    public async Task<ServiceOutcome> RescheduleFollowUpAsync(Guid followUpId, RescheduleFollowUpRequest request, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }

        DateTimeOffset now = clock.UtcNow;
        DateTimeOffset nextUtc = request.ScheduledNextAtUtc.ToUniversalTime();
        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var original = await crmDb.FollowUps.Include(f => f.Lead).FirstOrDefaultAsync(f => f.Id == followUpId, ct);
        if (original is null) { return ServiceOutcome.Fail(404, "FOLLOWUP_NOT_FOUND", "Not found", "Follow-up not found."); }
        if (original.BranchId.HasValue && !authz.HasBranchAccess(original.BranchId.Value))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }

        // Preserve historical follow-up row — never delete history when rescheduling!
        original.Status = "Rescheduled";
        var rescheduled = new FollowUp
        {
            TenantId = original.TenantId,
            BranchId = original.BranchId,
            LeadId = original.LeadId,
            ActorUserId = session.UserId,
            Channel = original.Channel,
            Summary = string.IsNullOrWhiteSpace(request.Reason) ? original.Summary : $"Rescheduled: {request.Reason.Trim()}",
            Status = "Scheduled",
            ScheduledNextAtUtc = nextUtc,
            RescheduledFromId = original.Id,
            OccurredAtUtc = now
        };
        crmDb.FollowUps.Add(rescheduled);
        if (original.Lead is not null)
        {
            original.Lead.NextFollowUpAtUtc = nextUtc;
            original.Lead.UpdatedAtUtc = now;
        }

        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/leads/{original.LeadId}/follow-ups", rescheduled);
    }

    // -------------------------------------------------------------------------
    // Demo Classes (Schedule with teacher/room conflict detection, Update, Attendance)
    // -------------------------------------------------------------------------
    public async Task<ServiceOutcome> ListDemosAsync(Guid? branchId, Guid? teacherId, string? status, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }
        if (branchId.HasValue && !authz.HasBranchAccess(branchId.Value))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var query = crmDb.DemoSessions.AsNoTracking().Include(d => d.Lead).AsQueryable();
        if (!session.AllBranchesAllowed)
        {
            query = query.Where(d => d.BranchId == null || session.AllowedBranchIds.Contains(d.BranchId.Value));
        }
        if (branchId.HasValue) { query = query.Where(d => d.BranchId == branchId.Value); }
        if (teacherId.HasValue) { query = query.Where(d => d.TeacherEmployeeId == teacherId.Value); }
        if (!string.IsNullOrWhiteSpace(status)) { query = query.Where(d => d.Status == status.Trim()); }
        if (fromUtc.HasValue) { query = query.Where(d => d.ScheduledAtUtc >= fromUtc.Value.ToUniversalTime()); }
        if (toUtc.HasValue) { query = query.Where(d => d.ScheduledAtUtc <= toUtc.Value.ToUniversalTime()); }

        var items = await query.OrderBy(d => d.ScheduledAtUtc).Take(200)
            .Select(d => new
            {
                d.Id,
                d.LeadId,
                studentName = d.Lead != null ? d.Lead.StudentName : "",
                leadInquiryNumber = d.Lead != null ? d.Lead.InquiryNumber : "",
                d.BranchId,
                d.BatchId,
                d.TeacherEmployeeId,
                d.RoomId,
                d.Topic,
                d.FacultyName,
                d.ScheduledAtUtc,
                endsAtUtc = d.EndsAtUtc ?? d.ScheduledAtUtc.AddMinutes(45),
                d.Status,
                d.Feedback,
                d.CreatedAtUtc
            })
            .ToListAsync(ct);

        return ServiceOutcome.Ok(items);
    }

    public async Task<ServiceOutcome> GetDemoAsync(Guid demoId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }
        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var d = await crmDb.DemoSessions.AsNoTracking().Include(x => x.Lead).FirstOrDefaultAsync(x => x.Id == demoId, ct);
        if (d is null) { return ServiceOutcome.Fail(404, "DEMO_NOT_FOUND", "Not found", "Demo class not found."); }
        if (d.BranchId.HasValue && !authz.HasBranchAccess(d.BranchId.Value))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }

        return ServiceOutcome.Ok(new
        {
            d.Id, d.LeadId, studentName = d.Lead?.StudentName, d.BranchId, d.BatchId, d.TeacherEmployeeId,
            d.RoomId, d.Topic, d.FacultyName, d.ScheduledAtUtc, endsAtUtc = d.EndsAtUtc ?? d.ScheduledAtUtc.AddMinutes(45),
            d.Status, d.Feedback, d.CreatedAtUtc, d.UpdatedAtUtc
        });
    }

    public async Task<ServiceOutcome> ScheduleDemoAsync(Guid leadId, ScheduleDemoRequest request, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset startUtc = request.ScheduledAtUtc.ToUniversalTime();
        DateTimeOffset endUtc = (request.EndsAtUtc ?? startUtc.AddMinutes(45)).ToUniversalTime();
        if (endUtc <= startUtc)
        {
            return ServiceOutcome.Fail(400, "INVALID_TIME_WINDOW", "Invalid time window", "End time must be after start time.");
        }

        if (request.TeacherEmployeeId.HasValue && !await employeeAvailability.EmployeeBelongsToTenantAsync(tenantId, request.TeacherEmployeeId.Value, ct))
        {
            return ServiceOutcome.Fail(400, "INVALID_TEACHER", "Invalid teacher", "Selected teacher does not belong to this institution.");
        }

        DateTimeOffset now = clock.UtcNow;
        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var lead = await crmDb.Leads.FirstOrDefaultAsync(l => l.Id == leadId, ct);
        if (lead is null) { return ServiceOutcome.Fail(404, "LEAD_NOT_FOUND", "Not found", "Lead not found."); }
        Guid? branchId = request.BranchId ?? lead.BranchId ?? session.ActiveBranchId;
        if (branchId.HasValue && !authz.HasBranchAccess(branchId.Value))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }

        // Teacher & Room scheduling conflict detection (only active Scheduled/Rescheduled demos)
        var existingActive = await crmDb.DemoSessions.AsNoTracking()
            .Where(d => d.TenantId == tenantId && (d.Status == "Scheduled" || d.Status == "Rescheduled"))
            .Where(d => (request.TeacherEmployeeId.HasValue && d.TeacherEmployeeId == request.TeacherEmployeeId)
                || (!string.IsNullOrWhiteSpace(request.RoomId) && d.RoomId == request.RoomId.Trim()))
            .ToListAsync(ct);

        foreach (var ex in existingActive)
        {
            DateTimeOffset exEnd = ex.EndsAtUtc ?? ex.ScheduledAtUtc.AddMinutes(45);
            if (!AdmissionDomainRules.HasTimeOverlap(startUtc, endUtc, ex.ScheduledAtUtc, exEnd))
            {
                continue;
            }
            if (request.TeacherEmployeeId.HasValue && ex.TeacherEmployeeId == request.TeacherEmployeeId)
            {
                return ServiceOutcome.Fail(409, "TEACHER_CONFLICT", "Teacher unavailable", "Selected teacher already has a demo session in this time slot.");
            }
            if (!string.IsNullOrWhiteSpace(request.RoomId) && string.Equals(ex.RoomId, request.RoomId.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return ServiceOutcome.Fail(409, "ROOM_CONFLICT", "Room unavailable", $"Room '{request.RoomId}' is already booked in this time slot.");
            }
        }

        var demo = new DemoSession
        {
            TenantId = tenantId,
            LeadId = leadId,
            BranchId = branchId,
            BatchId = request.BatchId,
            TeacherEmployeeId = request.TeacherEmployeeId,
            RoomId = string.IsNullOrWhiteSpace(request.RoomId) ? null : request.RoomId.Trim(),
            Topic = request.Topic.Trim(),
            FacultyName = request.FacultyName?.Trim(),
            ScheduledAtUtc = startUtc,
            EndsAtUtc = endUtc,
            Status = "Scheduled",
            Feedback = request.Notes?.Trim(),
            CreatedByUserId = session.UserId,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        crmDb.DemoSessions.Add(demo);

        string prevStatus = lead.Status.ToString();
        if (lead.Status is not (LeadStatus.Applied or LeadStatus.Converted or LeadStatus.Lost or LeadStatus.Withdrawn))
        {
            lead.Status = LeadStatus.DemoScheduled;
        }
        lead.UpdatedAtUtc = now;
        RecordStatusHistory(tenantId, "lead", lead.Id, prevStatus, lead.Status.ToString(), session.UserId, $"Demo scheduled: {demo.Topic}", now);

        await crmDb.SaveChangesAsync(ct);
        await RecomputeLeadScoreAsync(lead, ct);
        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await notifier.NotifyAsync(new AdmissionNotificationPortRequest(
            tenantId, branchId, lead.AssignedCounsellorUserId, null, null,
            $"demo.scheduled:{demo.Id}",
            "Demo class scheduled",
            $"Demo '{demo.Topic}' for {lead.StudentName} scheduled at {startUtc:yyyy-MM-dd HH:mm} UTC."), ct);

        return ServiceOutcome.Created($"/api/v1/admissions/demos/{demo.Id}", demo);
    }

    public async Task<ServiceOutcome> UpdateDemoAsync(Guid demoId, UpdateDemoRequest request, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var demo = await crmDb.DemoSessions.FirstOrDefaultAsync(d => d.Id == demoId, ct);
        if (demo is null) { return ServiceOutcome.Fail(404, "DEMO_NOT_FOUND", "Not found", "Demo class not found."); }
        if (demo.BranchId.HasValue && !authz.HasBranchAccess(demo.BranchId.Value))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }

        DateTimeOffset startUtc = (request.ScheduledAtUtc ?? demo.ScheduledAtUtc).ToUniversalTime();
        DateTimeOffset endUtc = (request.EndsAtUtc ?? demo.EndsAtUtc ?? startUtc.AddMinutes(45)).ToUniversalTime();
        if (endUtc <= startUtc) { return ServiceOutcome.Fail(400, "INVALID_TIME_WINDOW", "Invalid time window", "End time must be after start time."); }

        Guid? teacherId = request.TeacherEmployeeId ?? demo.TeacherEmployeeId;
        string? roomId = request.RoomId is null ? demo.RoomId : request.RoomId.Trim();

        var conflicts = await crmDb.DemoSessions.AsNoTracking()
            .Where(d => d.TenantId == tenantId && d.Id != demoId && (d.Status == "Scheduled" || d.Status == "Rescheduled"))
            .Where(d => (teacherId.HasValue && d.TeacherEmployeeId == teacherId) || (!string.IsNullOrWhiteSpace(roomId) && d.RoomId == roomId))
            .ToListAsync(ct);

        foreach (var ex in conflicts)
        {
            if (AdmissionDomainRules.HasTimeOverlap(startUtc, endUtc, ex.ScheduledAtUtc, ex.EndsAtUtc ?? ex.ScheduledAtUtc.AddMinutes(45)))
            {
                return ServiceOutcome.Fail(409, "DEMO_CONFLICT", "Scheduling conflict", "Teacher or room is already booked during the selected slot.");
            }
        }

        if (!string.IsNullOrWhiteSpace(request.Topic)) { demo.Topic = request.Topic.Trim(); }
        demo.ScheduledAtUtc = startUtc;
        demo.EndsAtUtc = endUtc;
        demo.TeacherEmployeeId = teacherId;
        if (request.FacultyName is not null) { demo.FacultyName = request.FacultyName.Trim(); }
        demo.RoomId = string.IsNullOrWhiteSpace(roomId) ? null : roomId;
        if (!string.IsNullOrWhiteSpace(request.Status) && ValidDemoStatuses.Contains(request.Status.Trim(), StringComparer.Ordinal))
        {
            demo.Status = request.Status.Trim();
        }
        if (request.Feedback is not null) { demo.Feedback = request.Feedback.Trim(); }
        demo.UpdatedAtUtc = clock.UtcNow;

        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(demo);
    }

    public async Task<ServiceOutcome> RecordDemoAttendanceAsync(Guid demoId, RecordDemoAttendanceRequest request, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }

        string status = (request.Status ?? string.Empty).Trim();
        if (!ValidDemoStatuses.Contains(status, StringComparer.Ordinal))
        {
            return ServiceOutcome.Fail(400, "INVALID_DEMO_STATUS", "Invalid status", $"Allowed statuses: {string.Join(", ", ValidDemoStatuses)}.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var demo = await crmDb.DemoSessions.Include(d => d.Lead).FirstOrDefaultAsync(d => d.Id == demoId, ct);
        if (demo is null) { return ServiceOutcome.Fail(404, "DEMO_NOT_FOUND", "Not found", "Demo class not found."); }
        if (demo.BranchId.HasValue && !authz.HasBranchAccess(demo.BranchId.Value))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }

        demo.Status = status;
        if (request.Feedback is not null) { demo.Feedback = request.Feedback.Trim(); }
        demo.UpdatedAtUtc = now;

        if (demo.Lead is not null)
        {
            string prevLead = demo.Lead.Status.ToString();
            if (status == "Attended" && demo.Lead.Status is LeadStatus.New or LeadStatus.Contacted or LeadStatus.FollowUpScheduled or LeadStatus.DemoScheduled)
            {
                demo.Lead.Status = LeadStatus.DemoAttended;
                RecordStatusHistory(tenantId, "lead", demo.Lead.Id, prevLead, LeadStatus.DemoAttended.ToString(), session.UserId, "Attended demo class", now);
            }
            demo.Lead.UpdatedAtUtc = now;
            await RecomputeLeadScoreAsync(demo.Lead, ct);
        }

        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        if (demo.Lead?.AssignedCounsellorUserId is Guid counsellorId)
        {
            await notifier.NotifyAsync(new AdmissionNotificationPortRequest(
                tenantId, demo.BranchId, counsellorId, null, null,
                $"demo.outcome:{demo.Id}:{status}",
                $"Demo marked {status}",
                $"Demo '{demo.Topic}' for {demo.Lead.StudentName} was marked {status}."), ct);
        }

        return ServiceOutcome.Ok(demo);
    }

    // -------------------------------------------------------------------------
    // Checklists, Applications, Review Workflow, Document Verification
    // -------------------------------------------------------------------------
    public async Task<ServiceOutcome> ListChecklistAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null) { return authErr; }
        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await crmDb.AdmissionChecklistTemplates.AsNoTracking().OrderBy(c => c.SortOrder).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> UpsertChecklistItemAsync(CreateChecklistItemRequest request, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        string docType = request.DocumentType.Trim().ToLowerInvariant();
        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var item = await crmDb.AdmissionChecklistTemplates.FirstOrDefaultAsync(c => c.TenantId == tenantId && c.DocumentType == docType, ct);
        if (item is null)
        {
            item = new AdmissionChecklistTemplate { TenantId = tenantId, DocumentType = docType };
            crmDb.AdmissionChecklistTemplates.Add(item);
        }

        item.DisplayName = request.DisplayName.Trim();
        item.ProgramCode = string.IsNullOrWhiteSpace(request.ProgramCode) ? null : request.ProgramCode.Trim();
        item.IsRequired = request.IsRequired;
        item.SortOrder = request.SortOrder;
        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(item);
    }

    public async Task<ServiceOutcome> ListAdmissionsAsync(AdmissionStatus? status, int? page, int? pageSize, Guid? branchId = null, string? search = null, CancellationToken ct = default)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }
        if (branchId.HasValue && !authz.HasBranchAccess(branchId.Value))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }

        var paging = PageRequest.CreateClamped(page, pageSize);
        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        int requiredChecklistCount = await crmDb.AdmissionChecklistTemplates.AsNoTracking().CountAsync(c => c.IsRequired, ct);

        var query = crmDb.Admissions.AsNoTracking().Include(a => a.Documents).AsQueryable();
        if (!session.AllBranchesAllowed)
        {
            query = query.Where(a => session.AllowedBranchIds.Contains(a.BranchId));
        }
        if (branchId.HasValue) { query = query.Where(a => a.BranchId == branchId.Value); }
        if (status.HasValue) { query = query.Where(a => a.Status == status.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            string pat = $"%{search.Trim()}%";
            query = query.Where(a =>
                EF.Functions.ILike(a.ApplicationNumber, pat)
                || EF.Functions.ILike(a.ApplicantFirstName, pat)
                || EF.Functions.ILike(a.ApplicantLastName, pat)
                || EF.Functions.ILike(a.PrimaryGuardianName, pat));
        }

        long total = await query.LongCountAsync(ct);
        var items = await query.OrderByDescending(a => a.CreatedAtUtc)
            .Skip(paging.Skip).Take(paging.PageSize)
            .Select(a => new
            {
                a.Id,
                a.ApplicationNumber,
                a.BranchId,
                a.LeadId,
                status = a.Status.ToString(),
                applicantName = a.ApplicantFirstName + " " + a.ApplicantLastName,
                a.AcademicSessionName,
                a.TargetClassName,
                a.TargetBatchName,
                a.PrimaryGuardianName,
                a.PrimaryGuardianPhone,
                a.AssignedReviewerUserId,
                a.EnrolledStudentId,
                a.AssignedAdmissionNumber,
                documentCount = a.Documents.Count,
                verifiedDocumentCount = a.Documents.Count(d => d.VerificationStatus == "Verified"),
                requiredDocumentCount = requiredChecklistCount,
                a.SubmittedAtUtc,
                a.CreatedAtUtc
            }).ToListAsync(ct);

        return ServiceOutcome.Ok(new PagedResponse<object>(items, paging.Page, paging.PageSize, total));
    }

    public async Task<ServiceOutcome> GetAdmissionAsync(Guid admissionId, CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null) { return authErr; }

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var adm = await crmDb.Admissions.AsNoTracking()
            .Include(a => a.Documents)
            .Include(a => a.Reviews)
            .FirstOrDefaultAsync(a => a.Id == admissionId, ct);
        if (adm is null) { return ServiceOutcome.Fail(404, "ADMISSION_NOT_FOUND", "Not found", "Admission application not found."); }
        if (!authz.HasBranchAccess(adm.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch's application.");
        }

        var checklist = await crmDb.AdmissionChecklistTemplates.AsNoTracking().OrderBy(c => c.SortOrder).ToListAsync(ct);
        var enrollmentRecord = await crmDb.AdmissionEnrollmentRecords.AsNoTracking().FirstOrDefaultAsync(r => r.ApplicationId == admissionId, ct);

        return ServiceOutcome.Ok(new
        {
            adm.Id, adm.ApplicationNumber, adm.BranchId, adm.LeadId,
            status = adm.Status.ToString(),
            adm.ApplicantFirstName, adm.ApplicantLastName, adm.DateOfBirth, adm.Gender,
            adm.ApplicantEmail, adm.ApplicantPhone,
            adm.TargetSessionId, adm.TargetClassOrBatchId, adm.AcademicSessionName,
            adm.TargetClassName, adm.TargetSectionName, adm.TargetCourseName, adm.TargetBatchName,
            adm.PrimaryGuardianName, adm.PrimaryGuardianRelationship, adm.PrimaryGuardianPhone, adm.PrimaryGuardianEmail,
            adm.AssignedReviewerUserId, adm.ReviewedByUserId, adm.ReviewedAtUtc, adm.SubmittedAtUtc,
            adm.EnrolledStudentId, adm.AssignedAdmissionNumber, adm.DecisionRemarks,
            documents = adm.Documents.OrderByDescending(d => d.UploadedAtUtc).Select(d => new
            {
                d.Id, d.DocumentType, d.OriginalFileName, d.ContentType, d.SizeBytes,
                d.ScanStatus, d.VerificationStatus, d.RejectionReason, d.ReuploadRequested, d.VerifiedAtUtc, d.UploadedAtUtc
            }),
            reviews = adm.Reviews.OrderByDescending(r => r.ReviewedAtUtc).Select(r => new
            {
                r.Id, r.ReviewerUserId, fromStatus = r.FromStatus.ToString(), toStatus = r.ToStatus.ToString(),
                r.Action, r.Reason, r.Remarks, r.ReviewedAtUtc
            }),
            checklist,
            enrollmentRecord = enrollmentRecord is null ? null : new
            {
                enrollmentRecord.Status, enrollmentRecord.EnrollmentReference, enrollmentRecord.StudentId,
                enrollmentRecord.AdmissionNumber, enrollmentRecord.AttemptCount, enrollmentRecord.ErrorMessage
            },
            adm.CreatedAtUtc, adm.UpdatedAtUtc
        });
    }

    public async Task<ServiceOutcome> CreateAdmissionAsync(CreateAdmissionRequest request, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }
        if (!authz.HasBranchAccess(request.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }

        if (string.IsNullOrWhiteSpace(request.ApplicantFirstName) || string.IsNullOrWhiteSpace(request.ApplicantLastName)
            || string.IsNullOrWhiteSpace(request.PrimaryGuardianName) || string.IsNullOrWhiteSpace(request.PrimaryGuardianPhone))
        {
            return ServiceOutcome.Fail(400, "INVALID_APPLICATION", "Missing mandatory details", "Applicant name and guardian name/phone are required.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);

        var settings = await crmDb.AdmissionCrmSettings.AsNoTracking().FirstOrDefaultAsync(s => s.TenantId == tenantId, ct);
        if (settings?.AllowDuplicateActiveApplications != true && request.LeadId.HasValue)
        {
            bool dup = await crmDb.Admissions.AsNoTracking().AnyAsync(
                a => a.TenantId == tenantId && a.LeadId == request.LeadId.Value && a.AcademicSessionName == request.AcademicSessionName.Trim()
                    && a.Status != AdmissionStatus.Rejected && a.Status != AdmissionStatus.Withdrawn,
                ct);
            if (dup)
            {
                return ServiceOutcome.Fail(409, "DUPLICATE_APPLICATION", "Duplicate active application", "An active application already exists for this lead and session.");
            }
        }

        var initialStatus = request.SaveAsDraft ? AdmissionStatus.Draft : AdmissionStatus.Submitted;
        var admission = new AdmissionApplication
        {
            TenantId = tenantId,
            BranchId = request.BranchId,
            LeadId = request.LeadId,
            ApplicationNumber = $"APP-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}",
            Status = initialStatus,
            ApplicantFirstName = request.ApplicantFirstName.Trim(),
            ApplicantLastName = request.ApplicantLastName.Trim(),
            DateOfBirth = request.DateOfBirth,
            Gender = request.Gender?.Trim(),
            ApplicantEmail = request.ApplicantEmail?.Trim().ToLowerInvariant(),
            ApplicantPhone = request.ApplicantPhone?.Trim(),
            TargetSessionId = request.TargetSessionId,
            TargetClassOrBatchId = request.TargetClassOrBatchId,
            AcademicSessionName = request.AcademicSessionName.Trim(),
            TargetClassName = request.TargetClassName?.Trim(),
            TargetSectionName = request.TargetSectionName?.Trim(),
            TargetCourseName = request.TargetCourseName?.Trim(),
            TargetBatchName = request.TargetBatchName?.Trim(),
            PrimaryGuardianName = request.PrimaryGuardianName.Trim(),
            PrimaryGuardianRelationship = string.IsNullOrWhiteSpace(request.PrimaryGuardianRelationship) ? "Father" : request.PrimaryGuardianRelationship.Trim(),
            PrimaryGuardianPhone = request.PrimaryGuardianPhone.Trim(),
            PrimaryGuardianEmail = request.PrimaryGuardianEmail?.Trim().ToLowerInvariant(),
            SubmittedAtUtc = initialStatus == AdmissionStatus.Submitted ? now : null,
            CreatedByUserId = session.UserId,
            UpdatedByUserId = session.UserId,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        crmDb.Admissions.Add(admission);
        RecordStatusHistory(tenantId, "application", admission.Id, "None", initialStatus.ToString(), session.UserId, "Application created", now);

        if (request.LeadId.HasValue)
        {
            var lead = await crmDb.Leads.FirstOrDefaultAsync(l => l.Id == request.LeadId.Value, ct);
            if (lead is not null && lead.Status != LeadStatus.Converted)
            {
                string prevLead = lead.Status.ToString();
                lead.Status = LeadStatus.Applied;
                lead.UpdatedAtUtc = now;
                RecordStatusHistory(tenantId, "lead", lead.Id, prevLead, LeadStatus.Applied.ToString(), session.UserId, $"Application {admission.ApplicationNumber}", now);
                await RecomputeLeadScoreAsync(lead, ct);
            }
        }

        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, request.BranchId, session.UserId, "user",
            "admission.created", "admission", admission.Id.ToString("D"), "succeeded", admission.ApplicationNumber, correlationId, null, cancellationToken: ct);

        return ServiceOutcome.Created($"/api/v1/admissions/{admission.Id}", new
        {
            admission.Id,
            admission.ApplicationNumber,
            admission.BranchId,
            status = admission.Status.ToString(),
            applicantName = $"{admission.ApplicantFirstName} {admission.ApplicantLastName}",
            admission.AcademicSessionName,
            admission.CreatedAtUtc
        });
    }

    public async Task<ServiceOutcome> UpdateAdmissionAsync(Guid admissionId, UpdateAdmissionRequest request, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var a = await crmDb.Admissions.FirstOrDefaultAsync(x => x.Id == admissionId, ct);
        if (a is null) { return ServiceOutcome.Fail(404, "ADMISSION_NOT_FOUND", "Not found", "Admission application not found."); }
        if (!authz.HasBranchAccess(a.BranchId)) { return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch."); }
        if (a.Status is AdmissionStatus.Enrolled or AdmissionStatus.Withdrawn)
        {
            return ServiceOutcome.Fail(409, "APPLICATION_LOCKED", "Locked", $"Applications in status '{a.Status}' cannot be edited.");
        }

        if (!string.IsNullOrWhiteSpace(request.ApplicantFirstName)) { a.ApplicantFirstName = request.ApplicantFirstName.Trim(); }
        if (!string.IsNullOrWhiteSpace(request.ApplicantLastName)) { a.ApplicantLastName = request.ApplicantLastName.Trim(); }
        if (request.DateOfBirth.HasValue) { a.DateOfBirth = request.DateOfBirth; }
        if (request.Gender is not null) { a.Gender = request.Gender.Trim(); }
        if (request.ApplicantEmail is not null) { a.ApplicantEmail = request.ApplicantEmail.Trim().ToLowerInvariant(); }
        if (request.ApplicantPhone is not null) { a.ApplicantPhone = request.ApplicantPhone.Trim(); }
        if (!string.IsNullOrWhiteSpace(request.AcademicSessionName)) { a.AcademicSessionName = request.AcademicSessionName.Trim(); }
        if (request.TargetClassName is not null) { a.TargetClassName = request.TargetClassName.Trim(); }
        if (request.TargetSectionName is not null) { a.TargetSectionName = request.TargetSectionName.Trim(); }
        if (request.TargetCourseName is not null) { a.TargetCourseName = request.TargetCourseName.Trim(); }
        if (request.TargetBatchName is not null) { a.TargetBatchName = request.TargetBatchName.Trim(); }
        if (!string.IsNullOrWhiteSpace(request.PrimaryGuardianName)) { a.PrimaryGuardianName = request.PrimaryGuardianName.Trim(); }
        if (!string.IsNullOrWhiteSpace(request.PrimaryGuardianRelationship)) { a.PrimaryGuardianRelationship = request.PrimaryGuardianRelationship.Trim(); }
        if (!string.IsNullOrWhiteSpace(request.PrimaryGuardianPhone)) { a.PrimaryGuardianPhone = request.PrimaryGuardianPhone.Trim(); }
        if (request.PrimaryGuardianEmail is not null) { a.PrimaryGuardianEmail = request.PrimaryGuardianEmail.Trim().ToLowerInvariant(); }
        if (request.AssignedReviewerUserId.HasValue) { a.AssignedReviewerUserId = request.AssignedReviewerUserId; }
        a.UpdatedByUserId = session.UserId;
        a.UpdatedAtUtc = clock.UtcNow;

        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(new { a.Id, a.ApplicationNumber, status = a.Status.ToString(), a.UpdatedAtUtc });
    }

    public async Task<ServiceOutcome> SubmitAdmissionAsync(Guid admissionId, string correlationId, CancellationToken ct)
        => await DecideAdmissionAsync(admissionId, new AdmissionDecisionRequest(AdmissionStatus.Submitted, "Submitted for review"), correlationId, ct);

    public async Task<ServiceOutcome> ReviewAdmissionAsync(Guid admissionId, ReviewAdmissionRequest request, string correlationId, CancellationToken ct)
    {
        AdmissionStatus? target = (request.Action ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "approve" => AdmissionStatus.Approved,
            "waitlist" => AdmissionStatus.Waitlisted,
            "reject" => AdmissionStatus.Rejected,
            "request_docs" or "requestadditionaldocuments" => AdmissionStatus.DocsRequested,
            "under_review" => AdmissionStatus.UnderReview,
            "withdraw" => AdmissionStatus.Withdrawn,
            _ => null
        };
        if (!target.HasValue)
        {
            return ServiceOutcome.Fail(400, "INVALID_REVIEW_ACTION", "Invalid action", "Allowed actions: approve, waitlist, reject, request_docs, under_review, withdraw.");
        }

        return await DecideAdmissionAsync(
            admissionId,
            new AdmissionDecisionRequest(target.Value, request.Remarks, request.Reason, request.OverrideMissingDocuments),
            correlationId,
            ct);
    }

    public async Task<ServiceOutcome> DecideAdmissionAsync(Guid admissionId, AdmissionDecisionRequest request, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }

        if (request.ToStatus == AdmissionStatus.Enrolled)
        {
            return ServiceOutcome.Fail(400, "USE_ENROLL_ENDPOINT", "Invalid transition",
                "Use POST /api/v1/admissions/{id}/enroll to convert an approved application into a student record.");
        }

        if (request.ToStatus == AdmissionStatus.Rejected && string.IsNullOrWhiteSpace(request.Reason) && string.IsNullOrWhiteSpace(request.Remarks))
        {
            return ServiceOutcome.Fail(400, "REJECTION_REASON_REQUIRED", "Reason required", "Provide a rejection reason or remarks.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var admission = await crmDb.Admissions.Include(a => a.Documents).FirstOrDefaultAsync(a => a.Id == admissionId, ct);
        if (admission is null) { return ServiceOutcome.Fail(404, "ADMISSION_NOT_FOUND", "Not found", "Admission application not found."); }
        if (!authz.HasBranchAccess(admission.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch's application.");
        }

        if (admission.Status == AdmissionStatus.Enrolled)
        {
            return ServiceOutcome.Fail(409, "ALREADY_ENROLLED", "Immutable status", "Enrolled applications cannot be reverted.");
        }

        if (!AdmissionDomainRules.IsValidAdmissionTransition(admission.Status, request.ToStatus))
        {
            return ServiceOutcome.Fail(409, "INVALID_TRANSITION", "Invalid transition",
                $"Cannot move application from '{admission.Status}' to '{request.ToStatus}'.");
        }

        // Enforce mandatory document verification gate before approval when checklist templates exist.
        if (request.ToStatus == AdmissionStatus.Approved)
        {
            var settings = await crmDb.AdmissionCrmSettings.AsNoTracking().FirstOrDefaultAsync(s => s.TenantId == tenantId, ct);
            bool requireDocs = settings?.RequireVerifiedDocsBeforeApproval ?? true;
            if (requireDocs)
            {
                var requiredTypes = await crmDb.AdmissionChecklistTemplates.AsNoTracking()
                    .Where(c => c.TenantId == tenantId && c.IsRequired)
                    .Select(c => c.DocumentType)
                    .ToListAsync(ct);

                var verifiedTypes = admission.Documents
                    .Where(d => d.VerificationStatus == "Verified")
                    .Select(d => d.DocumentType)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                var missing = requiredTypes.Where(rt => !verifiedTypes.Contains(rt)).ToList();
                if (missing.Count > 0 && !(request.OverrideMissingDocuments && CanOverrideMissingDocs(session)))
                {
                    return ServiceOutcome.Fail(409, "MANDATORY_DOCUMENTS_PENDING", "Documents must be verified first",
                        $"Cannot approve until mandatory document(s) are verified: {string.Join(", ", missing)}.");
                }
            }
        }

        var from = admission.Status;
        admission.Status = request.ToStatus;
        admission.DecisionRemarks = (request.Remarks ?? request.Reason)?.Trim();
        admission.ReviewedByUserId = session.UserId;
        admission.ReviewedAtUtc = now;
        if (request.ToStatus == AdmissionStatus.Submitted && admission.SubmittedAtUtc is null) { admission.SubmittedAtUtc = now; }
        admission.UpdatedByUserId = session.UserId;
        admission.UpdatedAtUtc = now;

        crmDb.AdmissionReviews.Add(new AdmissionReview
        {
            TenantId = tenantId,
            AdmissionId = admission.Id,
            ReviewerUserId = session.UserId,
            FromStatus = from,
            ToStatus = request.ToStatus,
            Action = request.ToStatus.ToString(),
            Reason = request.Reason?.Trim(),
            Remarks = request.Remarks?.Trim(),
            ReviewedAtUtc = now
        });
        RecordStatusHistory(tenantId, "application", admission.Id, from.ToString(), request.ToStatus.ToString(), session.UserId, request.Reason ?? request.Remarks, now);

        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, admission.BranchId, session.UserId, "user",
            "admission.decision_recorded", "admission", admission.Id.ToString("D"), "succeeded",
            $"{from} -> {request.ToStatus}", correlationId, null, cancellationToken: ct);

        return ServiceOutcome.Ok(new { admission.Id, fromStatus = from.ToString(), toStatus = request.ToStatus.ToString(), reviewedAtUtc = now });
    }

    // -------------------------------------------------------------------------
    // Durable, Idempotent Student Enrollment + Outbox Integration Event
    // -------------------------------------------------------------------------
    public async Task<ServiceOutcome> EnrollAdmissionAsync(Guid admissionId, EnrollAdmissionRequest request, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsWrite);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        AdmissionApplication? admission;
        AdmissionEnrollmentRecord? record;
        await using (var tx = await crmDb.Database.BeginTransactionAsync(ct))
        {
            admission = await crmDb.Admissions.FirstOrDefaultAsync(a => a.Id == admissionId, ct);
            if (admission is null) { return ServiceOutcome.Fail(404, "ADMISSION_NOT_FOUND", "Not found", "Admission application not found."); }
            if (!authz.HasBranchAccess(admission.BranchId))
            {
                return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
            }

            record = await crmDb.AdmissionEnrollmentRecords.FirstOrDefaultAsync(r => r.TenantId == tenantId && r.ApplicationId == admissionId, ct);
            if (record is not null && record.Status == "Completed" && record.StudentId.HasValue)
            {
                // Idempotent replay: return existing enrolled student without duplicating!
                return ServiceOutcome.Ok(new
                {
                    studentId = record.StudentId.Value,
                    admissionNumber = record.AdmissionNumber,
                    guardianId = record.GuardianId,
                    enrollmentId = record.EnrollmentId,
                    enrollmentReference = record.EnrollmentReference,
                    idempotentReplay = true
                });
            }

            if (admission.Status != AdmissionStatus.Approved)
            {
                return ServiceOutcome.Fail(409, "ADMISSION_NOT_APPROVED", "Approval required",
                    "Only approved applications can be converted into enrolled students (ACC-005).");
            }

            if (record is null)
            {
                record = new AdmissionEnrollmentRecord
                {
                    TenantId = tenantId,
                    ApplicationId = admissionId,
                    EnrollmentReference = $"ENR-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}",
                    IdempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : request.IdempotencyKey.Trim(),
                    Status = "Pending",
                    AttemptCount = 1,
                    CreatedByUserId = session.UserId,
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now
                };
                crmDb.AdmissionEnrollmentRecords.Add(record);
            }
            else
            {
                record.Status = "Pending";
                record.AttemptCount++;
                record.ErrorMessage = null;
                record.UpdatedAtUtc = now;
            }

            await crmDb.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        string admissionNumber = record.AdmissionNumber ?? await platformService.AllocateAdmissionNumberAsync(tenantId, ct);
        if (record.AdmissionNumber is null)
        {
            await using var numTx = await crmDb.Database.BeginTransactionAsync(ct);
            var rec = await crmDb.AdmissionEnrollmentRecords.FirstAsync(r => r.Id == record.Id, ct);
            rec.AdmissionNumber = admissionNumber;
            rec.UpdatedAtUtc = clock.UtcNow;
            await crmDb.SaveChangesAsync(ct);
            await numTx.CommitAsync(ct);
        }

        int rel = (admission.PrimaryGuardianRelationship ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "father" => 1,
            "mother" => 2,
            "legalguardian" or "legal guardian" => 3,
            "grandparent" => 4,
            "other" => 5,
            _ => 3
        };

        EnrolledStudentPortResult enrolled;
        try
        {
            enrolled = await studentService.EnrollFromAdmissionAsync(new EnrollApplicantPortRequest(
                TenantId: tenantId,
                BranchId: admission.BranchId,
                AdmissionId: admission.Id,
                AdmissionNumber: admissionNumber,
                FirstName: admission.ApplicantFirstName,
                LastName: admission.ApplicantLastName,
                DateOfBirth: admission.DateOfBirth,
                Gender: admission.Gender,
                StudentEmail: admission.ApplicantEmail,
                StudentPhone: admission.ApplicantPhone,
                AcademicSessionName: admission.AcademicSessionName,
                ClassName: admission.TargetClassName,
                SectionName: admission.TargetSectionName,
                CourseName: admission.TargetCourseName,
                BatchName: admission.TargetBatchName,
                PrimaryGuardianName: admission.PrimaryGuardianName,
                PrimaryGuardianRelationship: rel,
                PrimaryGuardianPhone: admission.PrimaryGuardianPhone,
                PrimaryGuardianEmail: admission.PrimaryGuardianEmail,
                PrimaryGuardianLinkedUserId: request.PrimaryGuardianLinkedUserId,
                ActorUserId: session.UserId), ct);
        }
        catch (Exception ex)
        {
            await using var failTx = await crmDb.Database.BeginTransactionAsync(ct);
            var rec = await crmDb.AdmissionEnrollmentRecords.FirstAsync(r => r.Id == record.Id, ct);
            rec.Status = "Failed";
            rec.ErrorMessage = ex.Message[..Math.Min(1000, ex.Message.Length)];
            rec.UpdatedAtUtc = clock.UtcNow;
            await crmDb.SaveChangesAsync(ct);
            await failTx.CommitAsync(ct);
            throw;
        }

        now = clock.UtcNow;
        await using (var tx = await crmDb.Database.BeginTransactionAsync(ct))
        {
            var admToUpdate = await crmDb.Admissions.FirstAsync(a => a.Id == admissionId, ct);
            admToUpdate.Status = AdmissionStatus.Enrolled;
            admToUpdate.EnrolledStudentId = enrolled.StudentId;
            admToUpdate.AssignedAdmissionNumber = enrolled.AdmissionNumber;
            admToUpdate.UpdatedByUserId = session.UserId;
            admToUpdate.UpdatedAtUtc = now;

            var rec = await crmDb.AdmissionEnrollmentRecords.FirstAsync(r => r.Id == record.Id, ct);
            rec.StudentId = enrolled.StudentId;
            rec.GuardianId = enrolled.GuardianId;
            rec.EnrollmentId = enrolled.EnrollmentId;
            rec.AdmissionNumber = enrolled.AdmissionNumber;
            rec.Status = "Completed";
            rec.ErrorMessage = null;
            rec.UpdatedAtUtc = now;

            crmDb.AdmissionReviews.Add(new AdmissionReview
            {
                TenantId = tenantId,
                AdmissionId = admToUpdate.Id,
                ReviewerUserId = session.UserId,
                FromStatus = AdmissionStatus.Approved,
                ToStatus = AdmissionStatus.Enrolled,
                Action = "Enroll",
                Remarks = $"Enrolled as {enrolled.AdmissionNumber}",
                ReviewedAtUtc = now
            });
            RecordStatusHistory(tenantId, "application", admToUpdate.Id, nameof(AdmissionStatus.Approved), nameof(AdmissionStatus.Enrolled), session.UserId, enrolled.AdmissionNumber, now);

            if (admToUpdate.LeadId.HasValue)
            {
                var lead = await crmDb.Leads.FirstOrDefaultAsync(l => l.Id == admToUpdate.LeadId.Value, ct);
                if (lead is not null)
                {
                    string prevLead = lead.Status.ToString();
                    lead.Status = LeadStatus.Converted;
                    lead.UpdatedAtUtc = now;
                    RecordStatusHistory(tenantId, "lead", lead.Id, prevLead, LeadStatus.Converted.ToString(), session.UserId, $"Enrolled as {enrolled.AdmissionNumber}", now);
                    await RecomputeLeadScoreAsync(lead, ct);
                }
            }

            await crmDb.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        var integrationEvent = new AdmissionEnrolledIntegrationEvent(
            tenantId,
            admission.BranchId,
            admission.Id,
            admission.ApplicationNumber,
            enrolled.StudentId,
            enrolled.AdmissionNumber,
            enrolled.GuardianId,
            enrolled.EnrollmentId,
            admission.AcademicSessionName,
            admission.TargetClassName,
            admission.TargetBatchName,
            admission.TargetCourseName,
            $"{admission.ApplicantFirstName} {admission.ApplicantLastName}".Trim(),
            admission.PrimaryGuardianEmail,
            admission.PrimaryGuardianPhone,
            session.UserId,
            now);

        await audit.RecordAsync(tenantId, admission.BranchId, session.UserId, "user",
            "admission.enrolled", "student", enrolled.StudentId.ToString("D"), "succeeded",
            enrolled.AdmissionNumber, correlationId, null,
            outboxEventType: CrmModuleInfo.EnrolledEventType,
            outboxPayloadJson: JsonSerializer.Serialize(integrationEvent),
            cancellationToken: ct);

        return ServiceOutcome.Ok(new
        {
            enrolled.StudentId,
            enrolled.AdmissionNumber,
            enrolled.GuardianId,
            enrolled.EnrollmentId,
            enrollmentReference = record.EnrollmentReference,
            idempotentReplay = false
        });
    }

    // -------------------------------------------------------------------------
    // Document Upload, Secure Ticketed Download, Verify, Reject
    // -------------------------------------------------------------------------
    public async Task<ServiceOutcome> UploadAdmissionDocumentAsync(Guid admissionId, IFormFile file, string documentType, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using (var checkTx = await crmDb.Database.BeginTransactionAsync(ct))
        {
            var admCheck = await crmDb.Admissions.AsNoTracking().FirstOrDefaultAsync(a => a.Id == admissionId, ct);
            if (admCheck is null) { return ServiceOutcome.Fail(404, "ADMISSION_NOT_FOUND", "Not found", "Admission application not found."); }
            if (!authz.HasBranchAccess(admCheck.BranchId)) { return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch."); }
        }

        await using var stream = file.OpenReadStream();
        ValidatedFileInfo validated;
        try
        {
            validated = await FileUploadValidator.ValidateAsync(stream, file.FileName, file.ContentType, cancellationToken: ct);
        }
        catch (DomainException ex)
        {
            return ServiceOutcome.Fail(400, ex.ErrorCode, "Invalid upload", ex.Message);
        }

        var scan = await scanner.ScanAsync(stream, validated.OriginalFileNameSanitized, ct);
        if (scan.Status == MalwareScanStatus.Infected)
        {
            return ServiceOutcome.Fail(422, "FILE_INFECTED", "Upload rejected", "Malware detected in uploaded file.");
        }

        var stored = await storage.PutPrivateObjectAsync(tenantId, "admissions", validated.SafeExtension, stream, validated.ContentType, ct);

        var doc = new AdmissionDocument
        {
            TenantId = tenantId,
            AdmissionId = admissionId,
            DocumentType = string.IsNullOrWhiteSpace(documentType) ? "other" : documentType.Trim().ToLowerInvariant(),
            OriginalFileName = validated.OriginalFileNameSanitized,
            StorageObjectKey = stored.ObjectKey,
            ContentType = stored.ContentType,
            SizeBytes = stored.SizeBytes,
            Sha256Checksum = stored.Sha256Checksum,
            ScanStatus = scan.Status.ToString(),
            VerificationStatus = "Pending",
            UploadedByUserId = session.UserId,
            UploadedAtUtc = clock.UtcNow
        };

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        crmDb.AdmissionDocuments.Add(doc);
        crmDb.FileScanResults.Add(new FileScanResult
        {
            TenantId = tenantId,
            StorageObjectKey = stored.ObjectKey,
            EngineName = scan.EngineName,
            Verdict = scan.Status.ToString(),
            SignatureName = scan.SignatureName,
            ScannedAtUtc = scan.ScannedAtUtc
        });
        var adm = await crmDb.Admissions.FirstOrDefaultAsync(a => a.Id == admissionId, ct);
        if (adm is not null && adm.Status is AdmissionStatus.Submitted or AdmissionStatus.DocsRequested)
        {
            string from = adm.Status.ToString();
            adm.Status = AdmissionStatus.DocumentsSubmitted;
            adm.UpdatedAtUtc = clock.UtcNow;
            RecordStatusHistory(tenantId, "application", adm.Id, from, adm.Status.ToString(), session.UserId, $"Uploaded {doc.DocumentType}", clock.UtcNow);
        }
        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ServiceOutcome.Created($"/api/v1/admissions/{admissionId}/documents/{doc.Id}", new
        {
            doc.Id, doc.AdmissionId, doc.DocumentType, doc.OriginalFileName, doc.ContentType,
            doc.SizeBytes, doc.ScanStatus, doc.VerificationStatus, doc.UploadedAtUtc
        });
    }

    public async Task<ServiceOutcome> VerifyDocumentAsync(Guid admissionId, Guid documentId, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var doc = await crmDb.AdmissionDocuments.Include(d => d.Admission)
            .FirstOrDefaultAsync(d => d.Id == documentId && d.AdmissionId == admissionId, ct);
        if (doc is null) { return ServiceOutcome.Fail(404, "DOCUMENT_NOT_FOUND", "Not found", "Document not found."); }
        if (doc.Admission is not null && !authz.HasBranchAccess(doc.Admission.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }
        if (doc.ScanStatus == nameof(MalwareScanStatus.Infected))
        {
            return ServiceOutcome.Fail(403, "DOCUMENT_QUARANTINED", "Blocked", "Infected documents cannot be verified.");
        }

        doc.VerificationStatus = "Verified";
        doc.RejectionReason = null;
        doc.ReuploadRequested = false;
        doc.VerifiedByUserId = session.UserId;
        doc.VerifiedAtUtc = now;

        // Auto-promote application to DocumentsVerified once all required docs are verified.
        if (doc.Admission is not null && doc.Admission.Status is AdmissionStatus.Submitted or AdmissionStatus.DocumentsSubmitted or AdmissionStatus.DocsRequested)
        {
            var requiredTypes = await crmDb.AdmissionChecklistTemplates.AsNoTracking()
                .Where(c => c.TenantId == tenantId && c.IsRequired)
                .Select(c => c.DocumentType)
                .ToListAsync(ct);

            var allDocs = await crmDb.AdmissionDocuments.AsNoTracking()
                .Where(d => d.AdmissionId == admissionId)
                .Select(d => new { d.Id, d.DocumentType, d.VerificationStatus })
                .ToListAsync(ct);

            bool allVerified = requiredTypes.Count > 0 && requiredTypes.All(rt =>
                allDocs.Any(d => d.DocumentType.Equals(rt, StringComparison.OrdinalIgnoreCase)
                    && (d.Id == documentId || d.VerificationStatus == "Verified")));
            if (allVerified)
            {
                string prev = doc.Admission.Status.ToString();
                doc.Admission.Status = AdmissionStatus.DocumentsVerified;
                doc.Admission.UpdatedAtUtc = now;
                RecordStatusHistory(tenantId, "application", doc.Admission.Id, prev, nameof(AdmissionStatus.DocumentsVerified), session.UserId, "All mandatory documents verified", now);
            }
        }

        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, doc.Admission?.BranchId, session.UserId, "user",
            "admission.document_verified", "admission_document", doc.Id.ToString("D"), "succeeded", doc.DocumentType, correlationId, null, cancellationToken: ct);

        return ServiceOutcome.Ok(new { doc.Id, doc.DocumentType, doc.VerificationStatus, doc.VerifiedAtUtc });
    }

    public async Task<ServiceOutcome> RejectDocumentAsync(Guid admissionId, Guid documentId, RejectDocumentRequest request, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }
        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return ServiceOutcome.Fail(400, "REASON_REQUIRED", "Reason required", "Provide a rejection reason.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var doc = await crmDb.AdmissionDocuments.Include(d => d.Admission)
            .FirstOrDefaultAsync(d => d.Id == documentId && d.AdmissionId == admissionId, ct);
        if (doc is null) { return ServiceOutcome.Fail(404, "DOCUMENT_NOT_FOUND", "Not found", "Document not found."); }
        if (doc.Admission is not null && !authz.HasBranchAccess(doc.Admission.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }

        doc.VerificationStatus = "Rejected";
        doc.RejectionReason = request.Reason.Trim();
        doc.ReuploadRequested = request.RequestReupload;
        doc.VerifiedByUserId = session.UserId;
        doc.VerifiedAtUtc = now;

        if (request.RequestReupload && doc.Admission is not null && doc.Admission.Status is not (AdmissionStatus.Enrolled or AdmissionStatus.Withdrawn or AdmissionStatus.Rejected))
        {
            string prev = doc.Admission.Status.ToString();
            doc.Admission.Status = AdmissionStatus.DocsRequested;
            doc.Admission.UpdatedAtUtc = now;
            RecordStatusHistory(tenantId, "application", doc.Admission.Id, prev, nameof(AdmissionStatus.DocsRequested), session.UserId, request.Reason, now);
        }

        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, doc.Admission?.BranchId, session.UserId, "user",
            "admission.document_rejected", "admission_document", doc.Id.ToString("D"), "succeeded", request.Reason, correlationId, null, cancellationToken: ct);

        return ServiceOutcome.Ok(new { doc.Id, doc.DocumentType, doc.VerificationStatus, doc.RejectionReason, doc.ReuploadRequested });
    }

    public async Task<ServiceOutcome> GetAdmissionDocumentDownloadUrlAsync(Guid admissionId, Guid documentId, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var doc = await crmDb.AdmissionDocuments.AsNoTracking()
            .Include(d => d.Admission)
            .FirstOrDefaultAsync(d => d.Id == documentId && d.AdmissionId == admissionId && d.TenantId == tenantId, ct);
        if (doc is null) { return ServiceOutcome.Fail(404, "DOCUMENT_NOT_FOUND", "Not found", "Document not found."); }
        if (doc.Admission is not null && !authz.HasBranchAccess(doc.Admission.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }
        if (doc.ScanStatus == nameof(MalwareScanStatus.Infected))
        {
            return ServiceOutcome.Fail(403, "DOCUMENT_QUARANTINED", "Access blocked", "Infected documents cannot be downloaded.");
        }

        var url = await storage.CreatePresignedDownloadUrlAsync(tenantId, doc.StorageObjectKey, TimeSpan.FromMinutes(5), ct);
        await audit.RecordAsync(tenantId, doc.Admission?.BranchId, session.UserId, "user",
            "admission.document_downloaded", "admission_document", doc.Id.ToString("D"), "succeeded", doc.DocumentType, correlationId, null, cancellationToken: ct);

        return ServiceOutcome.Ok(new { downloadUrl = url, expiresInSeconds = 300, doc.ScanStatus, doc.OriginalFileName, doc.ContentType });
    }

    private static string[] DeserializeOrDefault(string? json, string[] fallback)
    {
        if (string.IsNullOrWhiteSpace(json)) { return fallback; }
        try
        {
            var arr = JsonSerializer.Deserialize<string[]>(json);
            return arr is { Length: > 0 } ? arr : fallback;
        }
        catch { return fallback; }
    }

    private static List<AdmissionDomainRules.ScoreBreakdownItem> DeserializeScoreFactors(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) { return []; }
        try { return JsonSerializer.Deserialize<List<AdmissionDomainRules.ScoreBreakdownItem>>(json) ?? []; }
        catch { return []; }
    }
}
