using System.Globalization;
using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Ports;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Caching;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Analytics.Domain;
using EduCare.Modules.Analytics.Models;
using EduCare.Modules.Automation.Contracts;
using EduCare.Modules.Automation.Domain;
using EduCare.Modules.Automation.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Analytics.Services;

public sealed class AnalyticsIntelligenceService(
    IAuthorizationPolicyContext authz,
    AutomationDbContext db,
    IClock clock,
    IAuditEventRecorder audit,
    IDistributedCacheService cache,
    IAnalyticsReadPort readPort,
    AiTokenMeteringService metering,
    ILlmClient llmClient)
{
    private static readonly TimeSpan KpiCacheTtl = TimeSpan.FromMinutes(5);

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckAuthenticated(IAuthorizationPolicyContext ctx)
    {
        var session = ctx.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA required", "Enroll MFA before accessing analytics.")); }
        if (!session.ActiveTenantId.HasValue) { return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active tenant.")); }
        return (session, null);
    }

    private AnalyticsReportPermissionsPortDto BuildPermissions() => new(
        authz.HasPermission(PermissionCodes.StudentsRead),
        authz.HasPermission(PermissionCodes.AdmissionsManage),
        authz.HasPermission(PermissionCodes.AttendanceApprove) || authz.HasPermission(PermissionCodes.AttendanceMark),
        authz.HasPermission(PermissionCodes.AcademicsRead) || authz.HasPermission(PermissionCodes.AcademicsManage),
        authz.HasPermission(PermissionCodes.ExamsRead) || authz.HasPermission(PermissionCodes.ExamsManage),
        authz.HasPermission(PermissionCodes.LmsManage),
        authz.HasPermission(PermissionCodes.FinanceRead),
        authz.HasPermission(PermissionCodes.HrRead),
        authz.HasPermission(PermissionCodes.HrPayrollPrepare) || authz.HasPermission(PermissionCodes.HrPayrollApprove) || authz.HasPermission(PermissionCodes.HrPayrollExecute),
        authz.HasPermission(PermissionCodes.CampusInventoryRead));

    // ─── EXECUTIVE DASHBOARD ────────────────────────────────────────────────

    public async Task<ServiceOutcome> GetExecutiveDashboardAsync(Guid? branchId, DateOnly? fromDate, DateOnly? toDate, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        Guid? effectiveBranch = branchId ?? session.ActiveBranchId;
        if (effectiveBranch.HasValue && !authz.HasBranchAccess(effectiveBranch.Value))
        {
            return ServiceOutcome.Fail(403, "REPORT_ACCESS_DENIED", "Branch denied", "You do not have access to the requested branch.");
        }

        string roleKey = string.Join("-", session.Roles.OrderBy(r => r, StringComparer.OrdinalIgnoreCase));
        if (string.IsNullOrWhiteSpace(roleKey)) { roleKey = "member"; }
        string cacheKey = AnalyticsIntelligenceRules.BuildKpiCacheKey(tenantId, effectiveBranch, roleKey);

        if (!fromDate.HasValue && !toDate.HasValue)
        {
            try
            {
                var cached = await cache.GetAsync<ExecutiveDashboardPortDto>(cacheKey, ct);
                if (cached is not null) { return ServiceOutcome.Ok(cached); }
            }
            catch { /* graceful cache bypass */ }
        }

        var dto = await readPort.GetExecutiveDashboardAsync(tenantId, effectiveBranch, fromDate, toDate, BuildPermissions(), ct);

        if (!fromDate.HasValue && !toDate.HasValue)
        {
            try { await cache.SetAsync(cacheKey, dto, KpiCacheTtl, ct); } catch { /* ignore */ }
        }
        return ServiceOutcome.Ok(dto);
    }

    // ─── REPORT BUILDER & SAVED REPORTS ─────────────────────────────────────

    public ServiceOutcome GetReportCatalog()
    {
        var (_, err) = CheckAuthenticated(authz);
        if (err is not null) { return err; }
        var allowed = AnalyticsIntelligenceRules.ReportCatalog.Where(r => authz.HasPermission(r.RequiredPermission)).ToList();
        return ServiceOutcome.Ok(allowed);
    }

    public async Task<ServiceOutcome> RunReportAsync(RunReportRequest req, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        var spec = AnalyticsIntelligenceRules.FindReport(req.ReportType);
        if (spec is null)
        {
            return ServiceOutcome.Fail(400, "INVALID_REPORT_TYPE", "Unknown report", $"Report type '{req.ReportType}' is not supported.");
        }
        if (!authz.HasPermission(spec.RequiredPermission))
        {
            return ServiceOutcome.Fail(403, "REPORT_ACCESS_DENIED", "Access denied", $"Missing required permission '{spec.RequiredPermission}' for '{spec.ReportType}' report.");
        }

        var selectedCols = (req.Columns ?? spec.Columns)
            .Where(c => spec.Columns.Contains(c, StringComparer.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (selectedCols.Count == 0) { selectedCols = [.. spec.Columns]; }

        var result = await readPort.RunReportAsync(
            session.ActiveTenantId!.Value,
            session.ActiveBranchId,
            spec.ReportType,
            req.Filters,
            selectedCols,
            req.Search,
            req.SortBy,
            req.SortDir,
            Math.Max(1, req.Page),
            Math.Clamp(req.PageSize, 1, 100),
            ct);
        return ServiceOutcome.Ok(result);
    }

    public async Task<ServiceOutcome> ListSavedReportsAsync(CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var rows = await db.SavedReports.AsNoTracking()
            .Where(r => r.OwnerUserId == session.UserId || r.IsShared)
            .OrderByDescending(r => r.CreatedAtUtc)
            .Take(100)
            .ToListAsync(ct);
        return ServiceOutcome.Ok(rows);
    }

    public async Task<ServiceOutcome> CreateSavedReportAsync(SaveReportRequest req, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        var spec = AnalyticsIntelligenceRules.FindReport(req.ReportType);
        if (spec is null) { return ServiceOutcome.Fail(400, "INVALID_REPORT_TYPE", "Unknown report", "Invalid report type."); }
        if (!authz.HasPermission(spec.RequiredPermission)) { return ServiceOutcome.Fail(403, "REPORT_ACCESS_DENIED", "Access denied", "You lack permission for this report."); }
        if (!AnalyticsIntelligenceRules.IsValidCronExpression(req.ScheduleCron))
        {
            return ServiceOutcome.Fail(400, "INVALID_SCHEDULE", "Invalid schedule", "Schedule cron must have 5 space-separated fields.");
        }

        var row = new SavedReport
        {
            TenantId = session.ActiveTenantId!.Value,
            BranchId = session.ActiveBranchId,
            Name = req.Name.Trim(),
            ReportType = spec.ReportType,
            FiltersJson = JsonSerializer.Serialize(req.Filters ?? new Dictionary<string, string>()),
            ColumnsJson = JsonSerializer.Serialize(req.Columns ?? spec.Columns),
            ScheduleCron = string.IsNullOrWhiteSpace(req.ScheduleCron) ? null : req.ScheduleCron.Trim(),
            IsShared = req.IsShared && authz.HasPermission(PermissionCodes.ReportsRead),
            OwnerUserId = session.UserId,
            CreatedAtUtc = clock.UtcNow
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.SavedReports.Add(row);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/analytics/reports/saved/{row.Id}", row);
    }

    public async Task<ServiceOutcome> UpdateSavedReportAsync(Guid id, SaveReportRequest req, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        if (!AnalyticsIntelligenceRules.IsValidCronExpression(req.ScheduleCron))
        {
            return ServiceOutcome.Fail(400, "INVALID_SCHEDULE", "Invalid schedule", "Schedule cron must have 5 fields.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var row = await db.SavedReports.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (row is null) { return ServiceOutcome.Fail(404, "REPORT_NOT_FOUND", "Not found", "Saved report not found."); }
        if (row.OwnerUserId != session.UserId && !authz.HasPermission(PermissionCodes.TenantSettingsWrite))
        {
            return ServiceOutcome.Fail(403, "REPORT_ACCESS_DENIED", "Access denied", "Only the report owner or admin may modify it.");
        }

        row.Name = req.Name.Trim();
        row.FiltersJson = JsonSerializer.Serialize(req.Filters ?? new Dictionary<string, string>());
        row.ColumnsJson = JsonSerializer.Serialize(req.Columns ?? []);
        row.ScheduleCron = string.IsNullOrWhiteSpace(req.ScheduleCron) ? null : req.ScheduleCron.Trim();
        row.IsShared = req.IsShared;
        row.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(row);
    }

    public async Task<ServiceOutcome> DeleteSavedReportAsync(Guid id, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var row = await db.SavedReports.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (row is null) { return ServiceOutcome.Fail(404, "REPORT_NOT_FOUND", "Not found", "Saved report not found."); }
        if (row.OwnerUserId != session.UserId && !authz.HasPermission(PermissionCodes.TenantSettingsWrite))
        {
            return ServiceOutcome.Fail(403, "REPORT_ACCESS_DENIED", "Access denied", "Only the report owner or admin may delete it.");
        }
        db.SavedReports.Remove(row);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(new { deleted = true });
    }

    // ─── ASYNC EXPORTS ──────────────────────────────────────────────────────

    public async Task<ServiceOutcome> CreateExportAsync(CreateAnalyticsExportRequest req, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        var spec = AnalyticsIntelligenceRules.FindReport(req.ReportType);
        if (spec is null) { return ServiceOutcome.Fail(400, "INVALID_REPORT_TYPE", "Unknown report", "Invalid report type."); }
        if (!authz.HasPermission(spec.RequiredPermission) || !authz.HasPermission(PermissionCodes.ReportsExport))
        {
            return ServiceOutcome.Fail(403, "REPORT_ACCESS_DENIED", "Access denied", "You lack export permission for this report.");
        }

        string fmt = req.Format.Trim().ToLowerInvariant();
        if (fmt is not ("csv" or "xlsx" or "pdf"))
        {
            return ServiceOutcome.Fail(400, "INVALID_FORMAT", "Unsupported format", "Format must be csv, xlsx, or pdf.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        bool requiresApproval = ExportDlpPolicy.RequiresApproval(spec.ReportType);
        var job = new ReportExportJob
        {
            TenantId = tenantId,
            ReportType = spec.ReportType,
            Format = fmt,
            FiltersJson = JsonSerializer.Serialize(req.Filters ?? new Dictionary<string, string>()),
            RequestedByUserId = session.UserId,
            RequiresApproval = requiresApproval,
            Status = requiresApproval ? ExportJobStatus.PendingApproval : ExportJobStatus.Queued,
            WatermarkText = ExportDlpPolicy.BuildWatermark(tenantId, session.Email, now),
            CreatedAtUtc = now
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.ReportExportJobs.Add(job);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, session.ActiveBranchId, session.UserId, "user", "analytics.export_requested", "report_export_job",
            job.Id.ToString("D"), "succeeded", $"{spec.ReportType}:{fmt}", correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/analytics/exports/{job.Id}", job);
    }

    public async Task<ServiceOutcome> GetExportJobAsync(Guid jobId, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var job = await db.ReportExportJobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == jobId, ct);
        if (job is null) { return ServiceOutcome.Fail(404, "EXPORT_NOT_FOUND", "Not found", "Export job not found."); }
        if (job.RequestedByUserId != session.UserId && !authz.HasPermission(PermissionCodes.ReportsExportApprove))
        {
            return ServiceOutcome.Fail(403, "REPORT_ACCESS_DENIED", "Access denied", "Not authorized to inspect this export job.");
        }
        return ServiceOutcome.Ok(job);
    }

    // ─── AUTOMATION WORKFLOW RULES ──────────────────────────────────────────

    public async Task<ServiceOutcome> ListAutomationRulesAsync(CancellationToken ct)
    {
        var (_, err) = CheckAuthenticated(authz);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.AutomationRules.AsNoTracking().OrderByDescending(r => r.CreatedAtUtc).Take(100).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateAutomationRuleAsync(UpsertAutomationRuleRequest req, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        if (!authz.HasPermission(PermissionCodes.TenantSettingsWrite))
        {
            return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Missing permission to manage automation rules.");
        }

        var (valid, validationErr) = AnalyticsIntelligenceRules.ValidateAutomationDefinition(req.TriggerKey, req.ConditionsJson, req.ActionsJson);
        if (!valid)
        {
            return ServiceOutcome.Fail(422, "INVALID_AUTOMATION_CONDITION", "Invalid rule", validationErr!);
        }

        var rule = new AutomationRule
        {
            TenantId = session.ActiveTenantId!.Value,
            Name = req.Name.Trim(),
            Version = 1,
            TriggerType = string.Equals(req.TriggerType.Trim(), "scheduled", StringComparison.OrdinalIgnoreCase) ? "scheduled" : "event",
            TriggerKey = req.TriggerKey.Trim(),
            ConditionsJson = string.IsNullOrWhiteSpace(req.ConditionsJson) ? "{}" : req.ConditionsJson.Trim(),
            ActionsJson = req.ActionsJson.Trim(),
            IsActive = req.IsActive,
            CreatedByUserId = session.UserId,
            CreatedAtUtc = clock.UtcNow
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.AutomationRules.Add(rule);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/automations/rules/{rule.Id}", rule);
    }

    public async Task<ServiceOutcome> UpdateAutomationRuleAsync(Guid id, UpsertAutomationRuleRequest req, CancellationToken ct)
    {
        var (_, err) = CheckAuthenticated(authz);
        if (err is not null) { return err; }
        if (!authz.HasPermission(PermissionCodes.TenantSettingsWrite)) { return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Missing permission."); }
        var (valid, validationErr) = AnalyticsIntelligenceRules.ValidateAutomationDefinition(req.TriggerKey, req.ConditionsJson, req.ActionsJson);
        if (!valid) { return ServiceOutcome.Fail(422, "INVALID_AUTOMATION_CONDITION", "Invalid rule", validationErr!); }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var rule = await db.AutomationRules.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (rule is null) { return ServiceOutcome.Fail(404, "RULE_NOT_FOUND", "Not found", "Automation rule not found."); }
        rule.Name = req.Name.Trim();
        rule.TriggerType = string.Equals(req.TriggerType.Trim(), "scheduled", StringComparison.OrdinalIgnoreCase) ? "scheduled" : "event";
        rule.TriggerKey = req.TriggerKey.Trim();
        rule.ConditionsJson = req.ConditionsJson.Trim();
        rule.ActionsJson = req.ActionsJson.Trim();
        rule.IsActive = req.IsActive;
        rule.Version++;
        rule.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(rule);
    }

    public async Task<ServiceOutcome> PatchAutomationRuleAsync(Guid id, PatchAutomationRuleRequest req, CancellationToken ct)
    {
        var (_, err) = CheckAuthenticated(authz);
        if (err is not null) { return err; }
        if (!authz.HasPermission(PermissionCodes.TenantSettingsWrite)) { return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Missing permission."); }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var rule = await db.AutomationRules.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (rule is null) { return ServiceOutcome.Fail(404, "RULE_NOT_FOUND", "Not found", "Automation rule not found."); }
        if (req.IsActive.HasValue) { rule.IsActive = req.IsActive.Value; }
        if (!string.IsNullOrWhiteSpace(req.Name)) { rule.Name = req.Name.Trim(); }
        rule.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(rule);
    }

    public async Task<ServiceOutcome> ListAutomationRuleLogsAsync(Guid ruleId, CancellationToken ct)
    {
        var (_, err) = CheckAuthenticated(authz);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.AutomationExecutionLogs.AsNoTracking()
            .Where(l => l.RuleId == ruleId)
            .OrderByDescending(l => l.ExecutedAtUtc)
            .Take(100)
            .ToListAsync(ct));
    }

    public async Task<ServiceOutcome> RetryAutomationRuleAsync(Guid ruleId, CancellationToken ct)
    {
        var (_, err) = CheckAuthenticated(authz);
        if (err is not null) { return err; }
        if (!authz.HasPermission(PermissionCodes.TenantSettingsWrite)) { return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Missing permission."); }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var rule = await db.AutomationRules.AsNoTracking().FirstOrDefaultAsync(r => r.Id == ruleId, ct);
        if (rule is null) { return ServiceOutcome.Fail(404, "RULE_NOT_FOUND", "Not found", "Automation rule not found."); }
        var log = new AutomationExecutionLog
        {
            TenantId = rule.TenantId,
            RuleId = rule.Id,
            RuleVersion = rule.Version,
            TriggerPayloadJson = "{\"source\":\"manual_retry\"}",
            Status = "retrying",
            AttemptCount = 1,
            ExecutedAtUtc = clock.UtcNow
        };
        db.AutomationExecutionLogs.Add(log);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(log);
    }

    // ─── AI ANALYTICS ASSISTANT, DRAFTS & METERING ──────────────────────────

    public async Task<ServiceOutcome> QueryAiAssistantAsync(AiAnalyticsQueryRequest req, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        string lower = req.Prompt.Trim();

        string reportType = lower switch
        {
            var s when s.Contains("overdue", StringComparison.OrdinalIgnoreCase) || s.Contains("fee", StringComparison.OrdinalIgnoreCase) || s.Contains("collection", StringComparison.OrdinalIgnoreCase) => "OverdueFees",
            var s when s.Contains("attendance", StringComparison.OrdinalIgnoreCase) => "Attendance",
            var s when s.Contains("admission", StringComparison.OrdinalIgnoreCase) || s.Contains("conversion", StringComparison.OrdinalIgnoreCase) => "Admissions",
            var s when s.Contains("exam", StringComparison.OrdinalIgnoreCase) || s.Contains("grade", StringComparison.OrdinalIgnoreCase) => "Examinations",
            var s when s.Contains("payroll", StringComparison.OrdinalIgnoreCase) || s.Contains("salary", StringComparison.OrdinalIgnoreCase) => "PayrollSummary",
            _ => "Students"
        };

        var spec = AnalyticsIntelligenceRules.FindReport(reportType)!;
        if (!authz.HasPermission(spec.RequiredPermission))
        {
            await using var mtx = await db.Database.BeginTransactionAsync(ct);
            await metering.TryConsumeAsync(tenantId, session.UserId, "analytics_query", req.Prompt, 0, 0, "blocked_permission", ct);
            await mtx.CommitAsync(ct);
            return ServiceOutcome.Fail(403, "REPORT_ACCESS_DENIED", "Access denied", $"You do not have permission to query '{spec.ReportType}' data.");
        }

        var data = await readPort.RunReportAsync(tenantId, req.BranchId ?? session.ActiveBranchId, spec.ReportType, null, spec.Columns, null, null, null, 1, 20, ct);
        string summary = $"Retrieved {data.TotalRows} record(s) from allowlisted tool '{spec.ReportType}'. Interpretation is strictly scoped to your current role and branch permissions.";

        int inTok = AnalyticsIntelligenceRules.EstimateTokens(req.Prompt);
        int outTok = AnalyticsIntelligenceRules.EstimateTokens(summary) + Math.Min(400, data.Rows.Count * 12);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var reserve = await metering.TryConsumeAsync(tenantId, session.UserId, "analytics_query", req.Prompt, inTok, outTok, "completed", ct);
        await tx.CommitAsync(ct);
        if (!reserve.Allowed)
        {
            return ServiceOutcome.Fail(403, "AI_TOKEN_LIMIT_REACHED", "AI quota reached", $"Monthly AI token quota exhausted ({reserve.UsedTokens}/{reserve.LimitTokens}).");
        }

        return ServiceOutcome.Ok(new
        {
            toolUsed = spec.ReportType,
            summary,
            retrievedData = data,
            tokensUsed = inTok + outTok,
            quota = new { used = reserve.UsedTokens, limit = reserve.LimitTokens, remaining = Math.Max(0, reserve.LimitTokens - reserve.UsedTokens) }
        });
    }

    public async Task<ServiceOutcome> GenerateAiDraftAsync(AiDraftContentRequest req, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        await using (var qtx = await db.Database.BeginTransactionAsync(ct))
        {
            var quota = await metering.GetOrResetQuotaAsync(tenantId, ct);
            if (quota.TokensUsedCurrentMonth >= quota.MonthlyLimitTokens)
            {
                await metering.TryConsumeAsync(tenantId, session.UserId, "content_draft", req.Prompt, 0, 0, "quota_exceeded", ct);
                await qtx.CommitAsync(ct);
                return ServiceOutcome.Fail(403, "AI_TOKEN_LIMIT_REACHED", "AI quota reached", "Monthly AI token quota exhausted.");
            }
        }

        var llm = await llmClient.GenerateDraftAsync(
            "You are an educational content assistant. Produce a clean structured draft clearly labeled for human review.",
            $"Type: {req.ContentType}\nPrompt: {req.Prompt}",
            ct);

        int inTok = AnalyticsIntelligenceRules.EstimateTokens(req.Prompt);
        int outTok = AnalyticsIntelligenceRules.EstimateTokens(llm.Content);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await metering.TryConsumeAsync(tenantId, session.UserId, "content_draft", req.Prompt, inTok, outTok, "completed", ct);
        var draft = new AiContentDraft
        {
            TenantId = tenantId,
            ContentType = req.ContentType.Trim(),
            PromptSummary = AnalyticsIntelligenceRules.RedactPromptSummary(req.Prompt),
            GeneratedContent = llm.Content.Length > 7900 ? llm.Content[..7900] : llm.Content,
            ProviderModel = llm.ProviderModel,
            RequiresHumanReview = true,
            Status = AiDraftStatus.PendingHumanReview,
            RequestedByUserId = session.UserId,
            CreatedAtUtc = clock.UtcNow
        };
        db.AiContentDrafts.Add(draft);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ServiceOutcome.Created($"/api/v1/ai/drafts/{draft.Id}", new
        {
            draft,
            requiresHumanReview = true,
            notice = "AI Draft — Review before publishing"
        });
    }

    public async Task<ServiceOutcome> GetAiUsageAsync(CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var quota = await metering.GetOrResetQuotaAsync(tenantId, ct);
        var logs = await db.AiUsageLogs.AsNoTracking().OrderByDescending(l => l.CreatedAtUtc).Take(100).ToListAsync(ct);
        var breakdown = logs.Where(l => l.Status == "completed")
            .GroupBy(l => l.FeatureType)
            .Select(g => new { featureType = g.Key, totalTokens = g.Sum(x => x.TotalTokens), count = g.Count() })
            .ToList();

        int remaining = Math.Max(0, quota.MonthlyLimitTokens - quota.TokensUsedCurrentMonth);
        decimal pct = quota.MonthlyLimitTokens == 0 ? 0m : decimal.Round(quota.TokensUsedCurrentMonth * 100m / quota.MonthlyLimitTokens, 1);

        return ServiceOutcome.Ok(new
        {
            periodKey = quota.PeriodKey,
            usedTokens = quota.TokensUsedCurrentMonth,
            allocatedTokens = quota.MonthlyLimitTokens,
            remainingTokens = remaining,
            usagePercent = pct,
            breakdown,
            logs
        });
    }
}
