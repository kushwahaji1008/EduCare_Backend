namespace EduCare.Modules.Analytics.Models;

public sealed record RunReportRequest(
    string ReportType,
    IReadOnlyDictionary<string, string>? Filters = null,
    IReadOnlyList<string>? Columns = null,
    string? Search = null,
    string? SortBy = null,
    string? SortDir = null,
    int Page = 1,
    int PageSize = 25);

public sealed record SaveReportRequest(
    string Name,
    string ReportType,
    IReadOnlyDictionary<string, string>? Filters = null,
    IReadOnlyList<string>? Columns = null,
    string? ScheduleCron = null,
    bool IsShared = false);

public sealed record CreateAnalyticsExportRequest(
    string ReportType,
    string Format = "csv",
    IReadOnlyDictionary<string, string>? Filters = null);

public sealed record UpsertAutomationRuleRequest(
    string Name,
    string TriggerType,
    string TriggerKey,
    string ConditionsJson,
    string ActionsJson,
    bool IsActive = true);

public sealed record PatchAutomationRuleRequest(bool? IsActive, string? Name = null);

public sealed record AiAnalyticsQueryRequest(string Prompt, Guid? BranchId = null);

public sealed record AiDraftContentRequest(string ContentType, string Prompt);
