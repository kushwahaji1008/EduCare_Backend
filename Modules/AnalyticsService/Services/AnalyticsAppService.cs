using EduCare.Modules.Analytics.Contracts;

using Microsoft.AspNetCore.Http;

using EduCare.BuildingBlocks.Abstractions.Ports;

using System.Globalization;

using System.Text;

using System.Text.Json;

using EduCare.BuildingBlocks.Security;

using EduCare.BuildingBlocks.Domain.Abstractions;

using EduCare.BuildingBlocks.Domain.Exceptions;

using EduCare.Modules.Automation.Contracts;

using EduCare.Modules.Automation.Domain;

using EduCare.Modules.Automation.Persistence;

using EduCare.BuildingBlocks.Abstractions.Security;

using Microsoft.EntityFrameworkCore;

using EduCare.BuildingBlocks.Application.Results;

using EduCare.Modules.Analytics.Models;



namespace EduCare.Modules.Analytics.Services;



public sealed class AnalyticsAppService(IAuthorizationPolicyContext authz, AutomationDbContext db, IClock clock, IAuditEventRecorder audit, IAnalyticsSourcePort analyticsSource, ILlmClient llm)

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


    public async Task<ServiceOutcome> ListCustomFieldsAsync(string? entityType, CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.TenantSettingsRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.CustomFieldDefinitions.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(entityType))
        {
            string normalized = entityType.Trim();
            q = q.Where(f => f.EntityType == normalized);
        }
        return ServiceOutcome.Ok(await q.OrderBy(f => f.EntityType).ThenBy(f => f.FieldKey).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateCustomFieldAsync(CreateCustomFieldRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.TenantSettingsWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        var def = new CustomFieldDefinition
        {
            TenantId = session.ActiveTenantId!.Value, EntityType = req.EntityType.Trim(),
            FieldKey = req.FieldKey.Trim().ToLowerInvariant(), Label = req.Label.Trim(),
            DataType = req.DataType, IsRequired = req.IsRequired, OptionsJson = req.OptionsJson,
            AllowExport = req.AllowExport, ReadPermissionCode = req.ReadPermissionCode?.Trim()
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.CustomFieldDefinitions.Add(def);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/dynamic/fields", def);
    }



    public async Task<ServiceOutcome> SetCustomFieldValueAsync(Guid fieldId, SetCustomFieldValueRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.TenantSettingsWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var def = await db.CustomFieldDefinitions.AsNoTracking().FirstOrDefaultAsync(f => f.Id == fieldId, ct);
        if (def is null) { return ServiceOutcome.Fail( 404, "FIELD_NOT_FOUND", "Not found", "Custom field definition not found."); }
        try { CustomFieldValidator.Validate(def, req.RawValue); }
        catch (DomainException ex) { return ServiceOutcome.Fail( 400, ex.ErrorCode, "Validation failed", ex.Message); }

        string serialized = JsonSerializer.Serialize(req.RawValue);
        var existing = await db.CustomFieldValues.FirstOrDefaultAsync(v => v.CustomFieldDefinitionId == fieldId && v.EntityId == req.EntityId, ct);
        if (existing is null)
        {
            existing = new CustomFieldValue { TenantId = session.ActiveTenantId!.Value, CustomFieldDefinitionId = fieldId, EntityId = req.EntityId, ValueJson = serialized, UpdatedAtUtc = clock.UtcNow };
            db.CustomFieldValues.Add(existing);
        }
        else
        {
            existing.ValueJson = serialized;
            existing.UpdatedAtUtc = clock.UtcNow;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(existing);
    }



    public async Task<ServiceOutcome> ListApprovalFlowsAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.TenantSettingsRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.ApprovalFlowTemplates.AsNoTracking().OrderBy(f => f.Code).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateApprovalFlowAsync(CreateApprovalFlowRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.TenantSettingsWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        var flow = new ApprovalFlowTemplate { TenantId = session.ActiveTenantId!.Value, Code = req.Code.Trim().ToUpperInvariant(), EntityType = req.EntityType.Trim(), StepsJson = req.StepsJson };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.ApprovalFlowTemplates.Add(flow);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/dynamic/approval-flows", flow);
    }



    public async Task<ServiceOutcome> ListWorkflowsAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.TenantSettingsRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.WorkflowDefinitions.AsNoTracking().OrderBy(w => w.Code).ThenByDescending(w => w.Version).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateWorkflowAsync(CreateWorkflowRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.TenantSettingsWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        try { WorkflowPolicyGuard.ValidateActions(req.ActionTypes); }
        catch (DomainException ex) { return ServiceOutcome.Fail( 403, ex.ErrorCode, "Forbidden workflow action", ex.Message); }

        Guid tenantId = session.ActiveTenantId!.Value;
        string code = req.Code.Trim().ToUpperInvariant();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        int nextVersion = (await db.WorkflowDefinitions.AsNoTracking().Where(w => w.Code == code).Select(w => (int?)w.Version).MaxAsync(ct) ?? 0) + 1;
        var def = new WorkflowDefinition
        {
            TenantId = tenantId, Code = code, Version = nextVersion, Name = req.Name.Trim(),
            TriggerType = req.TriggerType, EventTypeOrCron = req.EventTypeOrCron.Trim(),
            ConditionsJson = req.ConditionsJson, ActionsJson = JsonSerializer.Serialize(req.ActionTypes),
            ServiceIdentity = $"educare-workflow-svc:{tenantId:N}"[..Math.Min(80, 21 + 32)],
            BoundedPermissionCsv = req.BoundedPermissionCsv.Trim(),
            CreatedByUserId = session.UserId, CreatedAtUtc = clock.UtcNow
        };
        db.WorkflowDefinitions.Add(def);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/workflows/{def.Id}", def);
    }



    public async Task<ServiceOutcome> TriggerWorkflowAsync(Guid workflowId, TriggerWorkflowRequest req, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.TenantSettingsWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var wf = await db.WorkflowDefinitions.AsNoTracking().FirstOrDefaultAsync(w => w.Id == workflowId && w.IsActive, ct);
        if (wf is null) { return ServiceOutcome.Fail( 404, "WORKFLOW_NOT_FOUND", "Not found", "Active workflow definition not found."); }

        DateTimeOffset now = clock.UtcNow;
        var actions = JsonSerializer.Deserialize<List<string>>(wf.ActionsJson) ?? [];
        var exec = new WorkflowExecution
        {
            TenantId = session.ActiveTenantId!.Value, WorkflowDefinitionId = wf.Id, WorkflowVersion = wf.Version,
            TriggerRef = req.TriggerRef.Trim(), ServiceIdentity = wf.ServiceIdentity, Status = "Queued", StartedAtUtc = now
        };
        for (int i = 0; i < actions.Count; i++)
        {
            exec.Steps.Add(new WorkflowStepExecution { TenantId = exec.TenantId, WorkflowExecutionId = exec.Id, StepIndex = i, ActionType = actions[i], Status = "Pending", ExecutedAtUtc = now });
        }
        db.WorkflowExecutions.Add(exec);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(exec.TenantId, null, session.UserId, "service-workflow", "workflow.triggered", "workflow_execution",
            exec.Id.ToString("D"), "succeeded", $"{wf.Code}:v{wf.Version}", correlationId, null,
            outboxEventType: "automation.workflow.queued",
            outboxPayloadJson: JsonSerializer.Serialize(new { exec.TenantId, exec.Id, wf.Code, wf.Version }),
            cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/workflows/executions/{exec.Id}", exec);
    }



    public async Task<ServiceOutcome> ListWorkflowExecutionsAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.AuditRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.WorkflowExecutions.AsNoTracking().Include(e => e.Steps).OrderByDescending(e => e.StartedAtUtc).Take(100).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> GetRoleScopedDashboardAsync(CancellationToken ct)

    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);

        if (authErr is not null || session is null) { return authErr!; }
        if (!session.ActiveTenantId.HasValue) { return ServiceOutcome.Fail( 403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }
        var counts = await analyticsSource.GetRoleScopedDashboardAsync(session.ActiveTenantId.Value,
            authz.HasPermission(PermissionCodes.StudentsRead), authz.HasPermission(PermissionCodes.FinanceRead),
            authz.HasPermission(PermissionCodes.ExamsManage) || authz.HasPermission(PermissionCodes.AcademicsManage),
            authz.HasPermission(PermissionCodes.TenantSettingsRead), ct);
        return ServiceOutcome.Ok(new { tenantId = counts.TenantId, totalStudents = counts.TotalStudents, totalCollections = counts.TotalCollections, totalExams = counts.TotalExams, openMaintenance = counts.OpenMaintenance });
    }

    public ServiceOutcome ListAvailableReports()
    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null || session is null) { return authErr!; }
        var catalog = new[]
        {
            new { key = "Students", name = "Student Directory & Status", requiredPermission = PermissionCodes.StudentsRead, sensitive = true },
            new { key = "AttendanceShortages", name = "Attendance Shortage Report", requiredPermission = PermissionCodes.AttendanceMark, sensitive = false },
            new { key = "FinanceInvoices", name = "Invoices & Balances", requiredPermission = PermissionCodes.FinanceRead, sensitive = true },
            new { key = "TrialBalance", name = "Trial Balance", requiredPermission = PermissionCodes.FinanceRead, sensitive = false },
            new { key = "PayrollSummary", name = "Payroll Summary", requiredPermission = PermissionCodes.HrPayrollPrepare, sensitive = true },
            new { key = "AuditLogs", name = "Audit & Security Logs", requiredPermission = PermissionCodes.AuditRead, sensitive = true }
        };
        return ServiceOutcome.Ok(catalog.Where(r => authz.HasPermission(r.requiredPermission)).ToList());
    }



    public async Task<ServiceOutcome> ListExportsAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.ReportsExport, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.ReportExportJobs.AsNoTracking().OrderByDescending(j => j.CreatedAtUtc).Take(100).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> RequestExportAsync(RequestExportRequest req, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.ReportsExport, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        bool requiresApproval = ExportDlpPolicy.RequiresApproval(req.ReportType);
        var job = new ReportExportJob
        {
            TenantId = tenantId, ReportType = req.ReportType.Trim(), FiltersJson = req.FiltersJson ?? "{}",
            RequestedByUserId = session.UserId, RequiresApproval = requiresApproval,
            Status = requiresApproval ? ExportJobStatus.PendingApproval : ExportJobStatus.Queued,
            WatermarkText = ExportDlpPolicy.BuildWatermark(tenantId, session.Email, now),
            CreatedAtUtc = now
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.ReportExportJobs.Add(job);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "report.export_requested", "report_export_job",
            job.Id.ToString("D"), "succeeded", $"{job.ReportType} (approval={requiresApproval})", correlationId, null,
            outboxEventType: requiresApproval ? null : "reports.export.queued",
            outboxPayloadJson: requiresApproval ? null : JsonSerializer.Serialize(new { tenantId, job.Id, job.ReportType }),
            cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/reports/exports/{job.Id}", job);
    }



    public async Task<ServiceOutcome> DecideExportAsync(Guid jobId, DecideExportRequest req, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.ReportsExportApprove, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var job = await db.ReportExportJobs.FirstOrDefaultAsync(j => j.Id == jobId, ct);
        if (job is null) { return ServiceOutcome.Fail( 404, "EXPORT_NOT_FOUND", "Not found", "Export job not found."); }
        if (job.Status != ExportJobStatus.PendingApproval) { return ServiceOutcome.Fail( 409, "INVALID_TRANSITION", "Invalid state", "Export job is not awaiting approval."); }
        if (job.RequestedByUserId == session.UserId) { return ServiceOutcome.Fail( 403, "SELF_APPROVAL_DENIED", "Independent approval required", "Requestor cannot approve their own sensitive export (ACC-010 / SEC-DLP-001)."); }
        job.Status = req.Approve ? ExportJobStatus.Queued : ExportJobStatus.Rejected;
        job.ApprovedByUserId = session.UserId;
        job.DecidedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await audit.RecordAsync(session.ActiveTenantId, null, session.UserId, "user", "report.export_decided", "report_export_job",
            job.Id.ToString("D"), "succeeded", job.Status.ToString(), correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(job);
    }



    public async Task<ServiceOutcome> DownloadWatermarkedExportPreviewAsync(Guid jobId, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.ReportsExport, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var job = await db.ReportExportJobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == jobId, ct);
        if (job is null) { return ServiceOutcome.Fail( 404, "EXPORT_NOT_FOUND", "Not found", "Export job not found."); }
        if (job.RequiresApproval && !job.ApprovedByUserId.HasValue)
        {
            return ServiceOutcome.Fail( 403, "EXPORT_APPROVAL_REQUIRED", "Approval required", "Sensitive export requires independent approval before download (SEC-DLP-001).");
        }

        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture, $"# {job.WatermarkText}");
        if (string.Equals(job.ReportType, "Students", StringComparison.OrdinalIgnoreCase))
        {
            sb.AppendLine("admission_number,first_name,last_name,status");
            var rows = await analyticsSource.GetStudentExportRowsAsync(100, ct);
            foreach (var r in rows)
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"{EscapeCsvCell(r.AdmissionNumber)},{EscapeCsvCell(r.FirstName)},{EscapeCsvCell(r.LastName)},{r.Status}");
            }
        }
        await audit.RecordAsync(session.ActiveTenantId, null, session.UserId, "user", "report.export_downloaded", "report_export_job",
            job.Id.ToString("D"), "succeeded", job.ReportType, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Text(sb.ToString(), "text/csv");
    }



    private static string EscapeCsvCell(string? value)
    {
        string raw = (value ?? string.Empty).Replace("\r", " ", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);
        if (raw.Length > 0 && (raw[0] == '=' || raw[0] == '+' || raw[0] == '-' || raw[0] == '@' || raw[0] == '\t'))
        {
            raw = "'" + raw;
        }
        return raw.Contains(',', StringComparison.Ordinal) || raw.Contains('"', StringComparison.Ordinal)
            ? $"\"{raw.Replace("\"", "\"\"", StringComparison.Ordinal)}\""
            : raw;
    }

    public async Task<ServiceOutcome> InvokeAiToolAsync(InvokeAiToolRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckAuthenticated(authz);
        if (authErr is not null || session is null) { return authErr!; }
        if (!session.ActiveTenantId.HasValue) { return ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }

        var (allowed, errorCode, reason) = AiGovernancePolicy.EvaluateToolAccess(req.ToolName, session.Permissions);
        await using (var logTx = await db.Database.BeginTransactionAsync(ct))
        {
            db.AiToolInvocationLogs.Add(new AiToolInvocationLog
            {
                TenantId = session.ActiveTenantId.Value, UserId = session.UserId,
                ToolName = req.ToolName.Trim(), Allowed = allowed, Reason = reason, InvokedAtUtc = clock.UtcNow
            });
            await db.SaveChangesAsync(ct);
            await logTx.CommitAsync(ct);
        }

        if (!allowed)
        {
            return ServiceOutcome.Fail(403, errorCode!, "AI boundary denied", reason!);
        }

        object result = req.ToolName.Trim().ToLowerInvariant() switch
        {
            "read_student_counts" => new { totalStudents = await analyticsSource.GetStudentCountAsync(ct) },
            "read_finance_summary" => new { totalCollections = await analyticsSource.GetFinanceCollectionsTotalAsync(ct) },
            _ => new { note = "Authorized read tool returned empty dataset." }
        };
        return ServiceOutcome.Ok(new { tool = req.ToolName, tenantId = session.ActiveTenantId.Value, result });
    }

    public async Task<ServiceOutcome> ListAiDraftsAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.LmsManage, requireTenantScope: true);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.AiContentDrafts.AsNoTracking().OrderByDescending(d => d.CreatedAtUtc).Take(100).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> GenerateAiDraftAsync(GenerateAiDraftRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.LmsManage, requireTenantScope: true);
        if (authErr is not null || session is null) { return authErr!; }
        var completion = await llm.GenerateDraftAsync(
            "You are an educational content assistant. Output drafts strictly for human teacher review before student publication.",
            req.UserPrompt, ct);
        var draft = new AiContentDraft
        {
            TenantId = session.ActiveTenantId!.Value, ContentType = req.ContentType.Trim(),
            PromptSummary = req.PromptSummary.Trim(), GeneratedContent = completion.Content,
            ProviderModel = completion.ProviderModel, Status = AiDraftStatus.PendingHumanReview,
            RequestedByUserId = session.UserId, CreatedAtUtc = clock.UtcNow
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.AiContentDrafts.Add(draft);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/ai/drafts/{draft.Id}", draft);
    }

    public async Task<ServiceOutcome> DecideAiDraftAsync(Guid draftId, DecideAiDraftRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.LmsManage, requireTenantScope: true);
        if (authErr is not null || session is null) { return authErr!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var draft = await db.AiContentDrafts.FirstOrDefaultAsync(d => d.Id == draftId, ct);
        if (draft is null) { return ServiceOutcome.Fail(404, "DRAFT_NOT_FOUND", "Not found", "AI content draft not found."); }
        if (draft.RequestedByUserId == session.UserId) { return ServiceOutcome.Fail(403, "SELF_APPROVAL_DENIED", "Independent review required", "Draft requester cannot self-approve AI learning content (FR-AI-002)."); }
        draft.Status = req.Approve ? AiDraftStatus.ApprovedForPublish : AiDraftStatus.Rejected;
        draft.ReviewedByUserId = session.UserId;
        draft.ReviewedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await audit.RecordAsync(session.ActiveTenantId, null, session.UserId, "user", "ai.draft_reviewed", "ai_content_draft",
            draft.Id.ToString("D"), "succeeded", draft.Status.ToString(), correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(draft);
    }
}
