using System.Text;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.Modules.Crm.Contracts;
using EduCare.Modules.Crm.Domain;
using EduCare.Modules.Crm.Models;
using EduCare.Modules.Crm.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Crm.Services;

/// <summary>
/// Real database-backed CRM analytics, KPI dashboard metrics, safe CSV export (CWE-1236 protected),
/// and validated duplicate-safe bulk lead import.
/// </summary>
public sealed class AdmissionsAnalyticsAndImportService(
    CrmDbContext crmDb,
    IAuthorizationPolicyContext authz,
    IAuditEventRecorder audit,
    IClock clock)
{
    private (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) Authorize(Guid? branchId = null)
    {
        var session = authz.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA required", "Enroll TOTP MFA before accessing admissions analytics.")); }
        if (session.IsPlatformMode || !session.ActiveTenantId.HasValue) { return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant.")); }
        if (!authz.HasPermission(PermissionCodes.AdmissionsManage)) { return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Missing required permission 'admissions.manage'.")); }
        if (branchId.HasValue && !authz.HasBranchAccess(branchId.Value)) { return (null, ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.")); }
        return (session, null);
    }

    public async Task<ServiceOutcome> GetOverviewAsync(Guid? branchId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken ct)
    {
        var (session, err) = Authorize(branchId);
        if (err is not null || session is null) { return err!; }

        DateTimeOffset now = clock.UtcNow;
        DateTimeOffset todayStart = new(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero);
        DateTimeOffset todayEnd = todayStart.AddDays(1);
        DateTimeOffset monthStart = new(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);

        var leadsQ = crmDb.Leads.AsNoTracking().AsQueryable();
        var followUpsQ = crmDb.FollowUps.AsNoTracking().AsQueryable();
        var demosQ = crmDb.DemoSessions.AsNoTracking().AsQueryable();
        var appsQ = crmDb.Admissions.AsNoTracking().AsQueryable();

        if (!session.AllBranchesAllowed)
        {
            leadsQ = leadsQ.Where(l => l.BranchId == null || session.AllowedBranchIds.Contains(l.BranchId.Value));
            followUpsQ = followUpsQ.Where(f => f.BranchId == null || session.AllowedBranchIds.Contains(f.BranchId.Value));
            demosQ = demosQ.Where(d => d.BranchId == null || session.AllowedBranchIds.Contains(d.BranchId.Value));
            appsQ = appsQ.Where(a => session.AllowedBranchIds.Contains(a.BranchId));
        }

        if (branchId.HasValue)
        {
            leadsQ = leadsQ.Where(l => l.BranchId == branchId.Value);
            followUpsQ = followUpsQ.Where(f => f.BranchId == branchId.Value);
            demosQ = demosQ.Where(d => d.BranchId == branchId.Value);
            appsQ = appsQ.Where(a => a.BranchId == branchId.Value);
        }

        if (fromUtc.HasValue)
        {
            DateTimeOffset f = fromUtc.Value.ToUniversalTime();
            leadsQ = leadsQ.Where(l => l.CreatedAtUtc >= f);
            appsQ = appsQ.Where(a => a.CreatedAtUtc >= f);
        }

        if (toUtc.HasValue)
        {
            DateTimeOffset t = toUtc.Value.ToUniversalTime();
            leadsQ = leadsQ.Where(l => l.CreatedAtUtc <= t);
            appsQ = appsQ.Where(a => a.CreatedAtUtc <= t);
        }

        int totalLeads = await leadsQ.CountAsync(ct);
        int newToday = await leadsQ.CountAsync(l => l.CreatedAtUtc >= todayStart && l.CreatedAtUtc < todayEnd, ct);
        int unassigned = await leadsQ.CountAsync(l => l.AssignedCounsellorUserId == null && l.Status != LeadStatus.Lost && l.Status != LeadStatus.Withdrawn && l.Status != LeadStatus.Converted, ct);
        int converted = await leadsQ.CountAsync(l => l.Status == LeadStatus.Converted, ct);

        int followUpsDueToday = await leadsQ.CountAsync(l =>
            l.NextFollowUpAtUtc != null && l.NextFollowUpAtUtc >= todayStart && l.NextFollowUpAtUtc < todayEnd
            && l.Status != LeadStatus.Converted && l.Status != LeadStatus.Lost && l.Status != LeadStatus.Withdrawn, ct);
        int overdueFollowUps = await leadsQ.CountAsync(l =>
            l.NextFollowUpAtUtc != null && l.NextFollowUpAtUtc < now
            && l.Status != LeadStatus.Converted && l.Status != LeadStatus.Lost && l.Status != LeadStatus.Withdrawn, ct);

        int upcomingDemos = await demosQ.CountAsync(d => d.ScheduledAtUtc >= now && (d.Status == "Scheduled" || d.Status == "Rescheduled"), ct);
        int totalDemos = await demosQ.CountAsync(ct);
        int attendedDemos = await demosQ.CountAsync(d => d.Status == "Attended", ct);

        int appsInReview = await appsQ.CountAsync(a => a.Status == AdmissionStatus.Submitted || a.Status == AdmissionStatus.UnderReview || a.Status == AdmissionStatus.DocumentsSubmitted || a.Status == AdmissionStatus.DocumentsVerified, ct);
        int approvedApps = await appsQ.CountAsync(a => a.Status == AdmissionStatus.Approved, ct);
        int enrolledThisMonth = await appsQ.CountAsync(a => a.Status == AdmissionStatus.Enrolled && a.UpdatedAtUtc >= monthStart, ct);
        int totalAppsDecided = await appsQ.CountAsync(a => a.Status == AdmissionStatus.Approved || a.Status == AdmissionStatus.Rejected || a.Status == AdmissionStatus.Enrolled, ct);
        int totalAppsApprovedOrEnrolled = await appsQ.CountAsync(a => a.Status == AdmissionStatus.Approved || a.Status == AdmissionStatus.Enrolled, ct);

        int totalFollowUps = await followUpsQ.CountAsync(ct);
        int completedFollowUps = await followUpsQ.CountAsync(f => f.Status == "Completed", ct);

        var byStatus = await leadsQ.GroupBy(l => l.Status).Select(g => new { status = g.Key.ToString(), count = g.Count() }).ToListAsync(ct);
        var byScoreBand = await leadsQ.GroupBy(l => l.LeadScoreBand).Select(g => new { band = g.Key, count = g.Count() }).ToListAsync(ct);

        return ServiceOutcome.Ok(new
        {
            totalLeads,
            newLeadsToday = newToday,
            unassignedLeads = unassigned,
            followUpsDueToday,
            overdueFollowUps,
            upcomingDemos,
            applicationsInReview = appsInReview,
            approvedApplications = approvedApps,
            enrolledStudentsThisMonth = enrolledThisMonth,
            convertedLeads = converted,
            conversionRatePercent = totalLeads == 0 ? 0 : Math.Round(converted * 100.0 / totalLeads, 2),
            demoAttendanceRatePercent = totalDemos == 0 ? 0 : Math.Round(attendedDemos * 100.0 / totalDemos, 2),
            followUpCompletionRatePercent = totalFollowUps == 0 ? 0 : Math.Round(completedFollowUps * 100.0 / totalFollowUps, 2),
            applicationApprovalRatePercent = totalAppsDecided == 0 ? 0 : Math.Round(totalAppsApprovedOrEnrolled * 100.0 / totalAppsDecided, 2),
            byStatus,
            byScoreBand
        });
    }

    public async Task<ServiceOutcome> GetFunnelAsync(Guid? branchId, CancellationToken ct)
    {
        var (session, err) = Authorize(branchId);
        if (err is not null || session is null) { return err!; }

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var leadsQ = crmDb.Leads.AsNoTracking().AsQueryable();
        var appsQ = crmDb.Admissions.AsNoTracking().AsQueryable();
        if (!session.AllBranchesAllowed)
        {
            leadsQ = leadsQ.Where(l => l.BranchId == null || session.AllowedBranchIds.Contains(l.BranchId.Value));
            appsQ = appsQ.Where(a => session.AllowedBranchIds.Contains(a.BranchId));
        }
        if (branchId.HasValue)
        {
            leadsQ = leadsQ.Where(l => l.BranchId == branchId.Value);
            appsQ = appsQ.Where(a => a.BranchId == branchId.Value);
        }

        // Distinct lead counts to avoid double-counting leads that moved across stages.
        int totalLeads = await leadsQ.CountAsync(ct);
        int contacted = await leadsQ.CountAsync(l => l.Status != LeadStatus.New && l.Status != LeadStatus.Lost && l.Status != LeadStatus.Withdrawn, ct);
        int demoAttended = await crmDb.DemoSessions.AsNoTracking()
            .Where(d => d.Status == "Attended" && leadsQ.Select(l => l.Id).Contains(d.LeadId))
            .Select(d => d.LeadId).Distinct().CountAsync(ct);
        int applied = await appsQ.CountAsync(a => a.Status != AdmissionStatus.Draft && a.Status != AdmissionStatus.Withdrawn, ct);
        int approved = await appsQ.CountAsync(a => a.Status == AdmissionStatus.Approved || a.Status == AdmissionStatus.Enrolled, ct);
        int enrolled = await appsQ.CountAsync(a => a.Status == AdmissionStatus.Enrolled, ct);
        int convertedLeads = await leadsQ.CountAsync(l => l.Status == LeadStatus.Converted, ct);

        var byStatus = await leadsQ.GroupBy(l => l.Status).Select(g => new { status = g.Key.ToString(), count = g.Count() }).ToListAsync(ct);
        var lostReasons = await leadsQ.Where(l => l.Status == LeadStatus.Lost && l.LostReason != null)
            .GroupBy(l => l.LostReason!).Select(g => new { reason = g.Key, count = g.Count() }).OrderByDescending(x => x.count).ToListAsync(ct);
        var counsellorPerf = await leadsQ.Where(l => l.AssignedCounsellorUserId != null)
            .GroupBy(l => l.AssignedCounsellorUserId!.Value)
            .Select(g => new { counsellorUserId = g.Key, total = g.Count(), converted = g.Count(l => l.Status == LeadStatus.Converted) })
            .ToListAsync(ct);

        return ServiceOutcome.Ok(new
        {
            totalLeads,
            convertedLeads,
            conversionRatePercent = totalLeads == 0 ? 0 : Math.Round(convertedLeads * 100.0 / totalLeads, 2),
            stages = new[]
            {
                new { stage = "Enquiry", count = totalLeads },
                new { stage = "Contacted", count = contacted },
                new { stage = "Demo Attended", count = demoAttended },
                new { stage = "Applied", count = applied },
                new { stage = "Approved", count = approved },
                new { stage = "Enrolled", count = enrolled }
            },
            byStatus,
            lostReasons,
            counsellorPerformance = counsellorPerf
        });
    }

    public async Task<ServiceOutcome> GetSourceReportAsync(Guid? branchId, CancellationToken ct)
    {
        var (session, err) = Authorize(branchId);
        if (err is not null || session is null) { return err!; }
        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);

        var query = crmDb.Leads.AsNoTracking().Include(l => l.Source).AsQueryable();
        if (!session.AllBranchesAllowed) { query = query.Where(l => l.BranchId == null || session.AllowedBranchIds.Contains(l.BranchId.Value)); }
        if (branchId.HasValue) { query = query.Where(l => l.BranchId == branchId.Value); }

        var rows = await query.GroupBy(l => l.Source != null ? l.Source.Name : l.CaptureChannel)
            .Select(g => new
            {
                source = g.Key,
                totalLeads = g.Count(),
                applied = g.Count(l => l.Status == LeadStatus.Applied || l.Status == LeadStatus.Converted),
                converted = g.Count(l => l.Status == LeadStatus.Converted),
                lost = g.Count(l => l.Status == LeadStatus.Lost)
            })
            .OrderByDescending(x => x.totalLeads)
            .ToListAsync(ct);

        return ServiceOutcome.Ok(rows);
    }

    public async Task<ServiceOutcome> GetBranchReportAsync(CancellationToken ct)
    {
        var (session, err) = Authorize();
        if (err is not null || session is null) { return err!; }
        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);

        var leadsQ = crmDb.Leads.AsNoTracking().AsQueryable();
        var appsQ = crmDb.Admissions.AsNoTracking().AsQueryable();
        if (!session.AllBranchesAllowed)
        {
            leadsQ = leadsQ.Where(l => l.BranchId == null || session.AllowedBranchIds.Contains(l.BranchId.Value));
            appsQ = appsQ.Where(a => session.AllowedBranchIds.Contains(a.BranchId));
        }

        var leads = await leadsQ.GroupBy(l => l.BranchId)
            .Select(g => new { branchId = g.Key, leads = g.Count(), converted = g.Count(l => l.Status == LeadStatus.Converted) }).ToListAsync(ct);
        var apps = await appsQ.GroupBy(a => a.BranchId)
            .Select(g => new { branchId = g.Key, applications = g.Count(), enrolled = g.Count(a => a.Status == AdmissionStatus.Enrolled) }).ToListAsync(ct);

        return ServiceOutcome.Ok(new { leadsByBranch = leads, admissionsByBranch = apps });
    }

    public async Task<ServiceOutcome> GetCounsellorReportAsync(Guid? branchId, CancellationToken ct)
    {
        var (session, err) = Authorize(branchId);
        if (err is not null || session is null) { return err!; }
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var leadsQ = crmDb.Leads.AsNoTracking().Where(l => l.AssignedCounsellorUserId != null);
        if (!session.AllBranchesAllowed) { leadsQ = leadsQ.Where(l => l.BranchId == null || session.AllowedBranchIds.Contains(l.BranchId.Value)); }
        if (branchId.HasValue) { leadsQ = leadsQ.Where(l => l.BranchId == branchId.Value); }

        var leadStats = await leadsQ.GroupBy(l => l.AssignedCounsellorUserId!.Value)
            .Select(g => new
            {
                counsellorUserId = g.Key,
                assignedLeads = g.Count(),
                contactedLeads = g.Count(l => l.LastContactedAtUtc != null || l.Status != LeadStatus.New),
                overdueFollowUps = g.Count(l => l.NextFollowUpAtUtc != null && l.NextFollowUpAtUtc < now && l.Status != LeadStatus.Converted && l.Status != LeadStatus.Lost && l.Status != LeadStatus.Withdrawn),
                applicationsGenerated = g.Count(l => l.Status == LeadStatus.Applied || l.Status == LeadStatus.Converted),
                admissionsCompleted = g.Count(l => l.Status == LeadStatus.Converted)
            })
            .OrderByDescending(x => x.admissionsCompleted)
            .ToListAsync(ct);

        return ServiceOutcome.Ok(leadStats);
    }

    public async Task<ServiceOutcome> GetLostReasonsReportAsync(Guid? branchId, CancellationToken ct)
    {
        var (session, err) = Authorize(branchId);
        if (err is not null || session is null) { return err!; }
        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);

        var leadsQ = crmDb.Leads.AsNoTracking().Where(l => l.Status == LeadStatus.Lost);
        if (!session.AllBranchesAllowed) { leadsQ = leadsQ.Where(l => l.BranchId == null || session.AllowedBranchIds.Contains(l.BranchId.Value)); }
        if (branchId.HasValue) { leadsQ = leadsQ.Where(l => l.BranchId == branchId.Value); }

        var rows = await leadsQ.GroupBy(l => l.LostReason ?? "Unspecified")
            .Select(g => new { reason = g.Key, count = g.Count() })
            .OrderByDescending(x => x.count)
            .ToListAsync(ct);

        return ServiceOutcome.Ok(rows);
    }

    public async Task<ServiceOutcome> ExportLeadsCsvAsync(Guid? branchId, LeadStatus? status, string correlationId, CancellationToken ct)
    {
        var (session, err) = Authorize(branchId);
        if (err is not null || session is null) { return err!; }

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var query = crmDb.Leads.AsNoTracking().Include(l => l.Source).AsQueryable();
        if (!session.AllBranchesAllowed) { query = query.Where(l => l.BranchId == null || session.AllowedBranchIds.Contains(l.BranchId.Value)); }
        if (branchId.HasValue) { query = query.Where(l => l.BranchId == branchId.Value); }
        if (status.HasValue) { query = query.Where(l => l.Status == status.Value); }

        var leads = await query.OrderByDescending(l => l.CreatedAtUtc).Take(5000).ToListAsync(ct);
        var sb = new StringBuilder();
        sb.AppendLine("InquiryNumber,StudentName,GuardianName,Phone,Email,TargetProgram,Source,Status,Priority,Score,ScoreBand,LostReason,CreatedAtUtc");
        foreach (var l in leads)
        {
            sb.AppendJoin(',',
                AdmissionDomainRules.EscapeCsvCell(l.InquiryNumber),
                AdmissionDomainRules.EscapeCsvCell(l.StudentName),
                AdmissionDomainRules.EscapeCsvCell(l.GuardianName),
                AdmissionDomainRules.EscapeCsvCell(l.Phone),
                AdmissionDomainRules.EscapeCsvCell(l.Email),
                AdmissionDomainRules.EscapeCsvCell(l.TargetProgram),
                AdmissionDomainRules.EscapeCsvCell(l.Source?.Name ?? l.CaptureChannel),
                AdmissionDomainRules.EscapeCsvCell(l.Status.ToString()),
                AdmissionDomainRules.EscapeCsvCell(l.Priority.ToString()),
                l.LeadScore.ToString(global::System.Globalization.CultureInfo.InvariantCulture),
                AdmissionDomainRules.EscapeCsvCell(l.LeadScoreBand),
                AdmissionDomainRules.EscapeCsvCell(l.LostReason),
                AdmissionDomainRules.EscapeCsvCell(l.CreatedAtUtc.ToString("O"))).AppendLine();
        }

        await audit.RecordAsync(session.ActiveTenantId!.Value, branchId ?? session.ActiveBranchId, session.UserId, "user",
            "leads.exported_csv", "lead", "bulk", "succeeded", $"{leads.Count} rows", correlationId, null, cancellationToken: ct);

        return ServiceOutcome.Ok(new { fileName = $"educare-leads-{clock.UtcNow:yyyyMMdd}.csv", rowCount = leads.Count, contentCsv = sb.ToString() });
    }

    public async Task<ServiceOutcome> ConfirmLeadImportAsync(ConfirmLeadImportRequest request, string correlationId, CancellationToken ct)
    {
        var (session, err) = Authorize(request.BranchId);
        if (err is not null || session is null) { return err!; }
        if (request.Rows is null || request.Rows.Count == 0 || request.Rows.Count > 500)
        {
            return ServiceOutcome.Fail(400, "INVALID_IMPORT", "Invalid import batch", "Provide between 1 and 500 rows.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        Guid? branchId = request.BranchId ?? session.ActiveBranchId;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var existingPhones = (await crmDb.Leads.AsNoTracking()
            .Where(l => l.TenantId == tenantId && l.Status != LeadStatus.Lost && l.Status != LeadStatus.Withdrawn && l.Status != LeadStatus.Converted)
            .Select(l => l.NormalizedPhone)
            .ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);

        int imported = 0;
        int skippedDuplicates = 0;
        var rowErrors = new List<object>();

        for (int i = 0; i < request.Rows.Count; i++)
        {
            var r = request.Rows[i];
            if (string.IsNullOrWhiteSpace(r.StudentName) || string.IsNullOrWhiteSpace(r.Phone))
            {
                rowErrors.Add(new { row = i + 1, error = "StudentName and Phone are required." });
                continue;
            }

            string norm = AdmissionDomainRules.NormalizePhone(r.Phone);
            if (norm.Length is < 7 or > 15)
            {
                rowErrors.Add(new { row = i + 1, error = $"Invalid phone '{r.Phone}'." });
                continue;
            }

            if (!existingPhones.Add(norm))
            {
                skippedDuplicates++;
                continue;
            }

            LeadPriority prio = Enum.TryParse<LeadPriority>(r.Priority, ignoreCase: true, out var parsedPrio) ? parsedPrio : LeadPriority.Medium;
            var score = AdmissionDomainRules.ComputeLeadScore("import", prio, r.TargetProgram, LeadStatus.New, 0, false, false, null, now);

            crmDb.Leads.Add(new Lead
            {
                TenantId = tenantId,
                BranchId = branchId,
                SourceId = request.SourceId,
                InquiryNumber = $"IMP-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}",
                StudentName = r.StudentName.Trim(),
                GuardianName = r.GuardianName?.Trim(),
                Phone = r.Phone.Trim(),
                NormalizedPhone = norm,
                Email = r.Email?.Trim().ToLowerInvariant(),
                TargetProgram = r.TargetProgram?.Trim(),
                CaptureChannel = "import",
                Status = LeadStatus.New,
                Priority = prio,
                LeadScore = score.Score,
                LeadScoreBand = score.Band,
                ScoreBreakdownJson = score.BreakdownJson,
                Notes = r.Notes?.Trim(),
                CreatedByUserId = session.UserId,
                UpdatedByUserId = session.UserId,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            });
            imported++;
        }

        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, branchId, session.UserId, "user",
            "leads.imported_csv", "lead", "bulk", "succeeded", $"imported={imported},duplicates={skippedDuplicates},errors={rowErrors.Count}", correlationId, null, cancellationToken: ct);

        return ServiceOutcome.Ok(new { importedCount = imported, skippedDuplicateCount = skippedDuplicates, errorCount = rowErrors.Count, errors = rowErrors });
    }
}
