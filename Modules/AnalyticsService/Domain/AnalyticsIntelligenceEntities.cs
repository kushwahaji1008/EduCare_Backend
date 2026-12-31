namespace EduCare.Modules.Analytics.Domain;

public sealed class SavedReport
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid? BranchId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ReportType { get; set; } = "Students";
    public string FiltersJson { get; set; } = "{}";
    public string ColumnsJson { get; set; } = "[]";
    public string? ScheduleCron { get; set; }
    public bool IsShared { get; set; }
    public Guid OwnerUserId { get; set; }
    public DateTimeOffset? LastRunAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
}

public sealed class AutomationRule
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Version { get; set; } = 1;
    public string TriggerType { get; set; } = "event"; // event, scheduled
    public string TriggerKey { get; set; } = string.Empty;
    public string ConditionsJson { get; set; } = "{}";
    public string ActionsJson { get; set; } = "[]";
    public bool IsActive { get; set; } = true;
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
}

public sealed class AutomationExecutionLog
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid RuleId { get; set; }
    public int RuleVersion { get; set; }
    public string TriggerPayloadJson { get; set; } = "{}";
    public string Status { get; set; } = "succeeded"; // succeeded, skipped, failed, retrying
    public short AttemptCount { get; set; } = 1;
    public string? ErrorMessage { get; set; }
    public DateTimeOffset ExecutedAtUtc { get; set; }
}

public sealed class AiUsageLog
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid UserId { get; set; }
    public string FeatureType { get; set; } = "analytics_query"; // analytics_query, content_draft
    public string PromptSummary { get; set; } = string.Empty;
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public int TotalTokens { get; set; }
    public string Status { get; set; } = "completed"; // completed, blocked_permission, quota_exceeded, failed
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class TenantAiQuota
{
    public Guid TenantId { get; init; }
    public int MonthlyLimitTokens { get; set; } = AnalyticsIntelligenceRules.DefaultMonthlyAiTokenQuota;
    public int TokensUsedCurrentMonth { get; set; }
    public string PeriodKey { get; set; } = string.Empty; // yyyy-MM
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
