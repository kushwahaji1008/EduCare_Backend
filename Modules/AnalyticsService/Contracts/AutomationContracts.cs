namespace EduCore.Modules.Automation.Contracts;

public enum CustomFieldDataType
{
    Text = 1,
    Number = 2,
    Date = 3,
    Boolean = 4,
    Select = 5
}

public enum WorkflowTriggerType
{
    Event = 1,
    Schedule = 2
}

public enum ExportJobStatus
{
    PendingApproval = 1,
    Queued = 2,
    Completed = 3,
    Rejected = 4,
    Failed = 5
}

public enum AiDraftStatus
{
    PendingHumanReview = 1,
    ApprovedForPublish = 2,
    Rejected = 3
}

public sealed record LlmCompletionResult(string ProviderModel, string Content);

/// <summary>
/// Real LLM provider adapter contract (FR-AI-001/002).
/// Never fakes AI outputs — fails loudly when provider credentials are missing.
/// </summary>
public interface ILlmClient
{
    Task<LlmCompletionResult> GenerateDraftAsync(string systemPrompt, string userPrompt, CancellationToken ct = default);
}

public static class AutomationModuleInfo
{
    public const string Name = "Automation";
    public const string TargetRelease = "R9";
}
