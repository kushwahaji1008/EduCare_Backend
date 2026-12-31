using System.Globalization;
using System.Text.Json;
using EduCare.BuildingBlocks.Domain.Exceptions;
using EduCare.Modules.Automation.Contracts;

namespace EduCare.Modules.Automation.Domain;

// --- Dynamic Custom Fields & Approval Flows (FR-DYN-001..002) ---
public sealed class CustomFieldDefinition
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string EntityType { get; set; } = "Student";
    public string FieldKey { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public CustomFieldDataType DataType { get; set; } = CustomFieldDataType.Text;
    public bool IsRequired { get; set; }
    public string? OptionsJson { get; set; }
    public bool AllowExport { get; set; } = true;
    public string? ReadPermissionCode { get; set; }
}

public sealed class CustomFieldValue
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid CustomFieldDefinitionId { get; set; }
    public Guid EntityId { get; set; }
    public string ValueJson { get; set; } = "null";
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class ApprovalFlowTemplate
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string StepsJson { get; set; } = "[]";
    public bool IsActive { get; set; } = true;
}

// --- Workflows & Bounded Execution Audit (FR-AUT-001..003) ---
public sealed class WorkflowDefinition
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public int Version { get; set; } = 1;
    public string Name { get; set; } = string.Empty;
    public WorkflowTriggerType TriggerType { get; set; } = WorkflowTriggerType.Event;
    public string EventTypeOrCron { get; set; } = string.Empty;
    public string ConditionsJson { get; set; } = "{}";
    public string ActionsJson { get; set; } = "[]";
    public string ServiceIdentity { get; set; } = "educare-workflow-svc";
    public string BoundedPermissionCsv { get; set; } = "comms.send";
    public bool IsActive { get; set; } = true;
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class WorkflowExecution
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid WorkflowDefinitionId { get; set; }
    public int WorkflowVersion { get; set; }
    public string TriggerRef { get; set; } = string.Empty;
    public string ServiceIdentity { get; set; } = "educare-workflow-svc";
    public string Status { get; set; } = "Queued"; // Queued, Running, Succeeded, Failed
    public int RetryCount { get; set; }
    public string? ErrorDiagnostics { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public ICollection<WorkflowStepExecution> Steps { get; init; } = [];
}

public sealed class WorkflowStepExecution
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid WorkflowExecutionId { get; set; }
    public int StepIndex { get; set; }
    public string ActionType { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending"; // Pending, Succeeded, Failed
    public string? Diagnostics { get; set; }
    public DateTimeOffset ExecutedAtUtc { get; set; }
}

// --- Async Reports, Sensitive Exports & DLP (FR-REP-001..003, SEC-DLP-001, ACC-010) ---
public sealed class ReportExportJob
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string ReportType { get; set; } = string.Empty; // Students, FinanceInvoices, Attendance, AuditLogs, PayrollSummary
    public string Format { get; set; } = "csv"; // csv, xlsx, pdf
    public string FiltersJson { get; set; } = "{}";
    public Guid RequestedByUserId { get; set; }
    public bool RequiresApproval { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public ExportJobStatus Status { get; set; } = ExportJobStatus.Queued;
    public int RowCount { get; set; }
    public string WatermarkText { get; set; } = string.Empty;
    public string? OutputObjectKey { get; set; }
    public Guid? OutputFileId { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
}

// --- AI Tool Boundaries & Human Review (FR-AI-001..003) ---
public sealed class AiContentDraft
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string ContentType { get; set; } = "LessonSummary";
    public string PromptSummary { get; set; } = string.Empty;
    public string GeneratedContent { get; set; } = string.Empty;
    public string ProviderModel { get; set; } = string.Empty;
    public bool RequiresHumanReview { get; set; } = true;
    public AiDraftStatus Status { get; set; } = AiDraftStatus.PendingHumanReview;
    public Guid RequestedByUserId { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
}

public sealed class AiToolInvocationLog
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid UserId { get; set; }
    public string ToolName { get; set; } = string.Empty;
    public bool Allowed { get; set; }
    public string? Reason { get; set; }
    public DateTimeOffset InvokedAtUtc { get; set; }
}

// --- Pure Governance & Validation Engines (Zero IO, Unit-Tested) ---
public static class CustomFieldValidator
{
    public static void Validate(CustomFieldDefinition def, string rawValue)
    {
        if (def.IsRequired && string.IsNullOrWhiteSpace(rawValue))
        {
            throw new DomainException("CUSTOM_FIELD_REQUIRED", $"Custom field '{def.FieldKey}' is required.");
        }

        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return;
        }

        switch (def.DataType)
        {
            case CustomFieldDataType.Number:
                if (!decimal.TryParse(rawValue, NumberStyles.Number, CultureInfo.InvariantCulture, out _))
                {
                    throw new DomainException("CUSTOM_FIELD_INVALID", $"Field '{def.FieldKey}' must be a valid decimal number.");
                }
                break;
            case CustomFieldDataType.Date:
                if (!DateOnly.TryParse(rawValue, CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                {
                    throw new DomainException("CUSTOM_FIELD_INVALID", $"Field '{def.FieldKey}' must be an ISO date (YYYY-MM-DD).");
                }
                break;
            case CustomFieldDataType.Boolean:
                if (!bool.TryParse(rawValue, out _))
                {
                    throw new DomainException("CUSTOM_FIELD_INVALID", $"Field '{def.FieldKey}' must be true or false.");
                }
                break;
            case CustomFieldDataType.Select:
                var allowed = JsonSerializer.Deserialize<List<string>>(def.OptionsJson ?? "[]") ?? [];
                if (!allowed.Contains(rawValue, StringComparer.OrdinalIgnoreCase))
                {
                    throw new DomainException("CUSTOM_FIELD_INVALID", $"Field '{def.FieldKey}' value is not in the allowed options.");
                }
                break;
        }
    }
}

public static class WorkflowPolicyGuard
{
    private static readonly HashSet<string> ForbiddenActions = new(StringComparer.OrdinalIgnoreCase)
    {
        "iam.grant_admin",
        "audit.delete",
        "platform.bypass_rls",
        "finance.delete_ledger"
    };

    public static void ValidateActions(IReadOnlyCollection<string> actionTypes)
    {
        foreach (string action in actionTypes)
        {
            if (ForbiddenActions.Contains(action.Trim()))
            {
                throw new DomainException("WORKFLOW_FORBIDDEN_ACTION",
                    $"Workflow service identity is prohibited from executing privileged action '{action}' (FR-AUT-003).");
            }
        }
    }
}

public static class ExportDlpPolicy
{
    private static readonly HashSet<string> SensitiveReports = new(StringComparer.OrdinalIgnoreCase)
    {
        "PayrollSummary",
        "AuditLogs",
        "FinanceInvoices"
    };

    public static bool RequiresApproval(string reportType) => SensitiveReports.Contains(reportType.Trim());

    public static string BuildWatermark(Guid tenantId, string actorEmail, DateTimeOffset utcNow) =>
        $"CONFIDENTIAL | tenant={tenantId:D} | actor={actorEmail} | exportedAt={utcNow:O}";
}

public static class AiGovernancePolicy
{
    private static readonly HashSet<string> ProhibitedAutonomousTools = new(StringComparer.OrdinalIgnoreCase)
    {
        "admission_decide",
        "student_promote",
        "discipline_sanction",
        "eligibility_override"
    };

    private static readonly Dictionary<string, string> RequiredToolPermissions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["read_finance_summary"] = "finance.read",
        ["read_student_counts"] = "students.read",
        ["read_attendance_summary"] = "attendance.approve",
        ["read_audit_summary"] = "audit.logs.read"
    };

    public static (bool Allowed, string? ErrorCode, string? Reason) EvaluateToolAccess(
        string toolName, IReadOnlyCollection<string> userPermissions)
    {
        if (ProhibitedAutonomousTools.Contains(toolName.Trim()))
        {
            return (false, "AI_HIGH_IMPACT_DECISION_BLOCKED",
                $"Tool '{toolName}' is prohibited from autonomous AI execution (FR-AI-003).");
        }

        if (!RequiredToolPermissions.TryGetValue(toolName.Trim(), out string? requiredPerm))
        {
            return (false, "AI_TOOL_UNKNOWN", $"Tool '{toolName}' is not registered in the allow-listed AI tool boundary.");
        }

        if (!userPermissions.Contains(requiredPerm, StringComparer.OrdinalIgnoreCase))
        {
            return (false, "AI_TOOL_FORBIDDEN", $"Missing required permission '{requiredPerm}' for AI tool '{toolName}' (FR-AI-001).");
        }

        return (true, null, null);
    }
}
