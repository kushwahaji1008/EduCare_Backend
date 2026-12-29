using EduCore.Modules.Analytics.Contracts;
using System.Globalization;
using System.Text;
using System.Text.Json;
using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.BuildingBlocks.Domain.Exceptions;
using EduCore.Modules.Automation.Contracts;
using EduCore.Modules.Automation.Domain;
using EduCore.Modules.Automation.Persistence;

namespace EduCore.Modules.Analytics.Models;

public sealed record CreateCustomFieldRequest(string EntityType, string FieldKey, string Label, CustomFieldDataType DataType, bool IsRequired, string? OptionsJson, bool AllowExport, string? ReadPermissionCode);

public sealed record SetCustomFieldValueRequest(Guid EntityId, string RawValue);

public sealed record CreateApprovalFlowRequest(string Code, string EntityType, string StepsJson);

public sealed record CreateWorkflowRequest(string Code, string Name, WorkflowTriggerType TriggerType, string EventTypeOrCron, string ConditionsJson, IReadOnlyList<string> ActionTypes, string BoundedPermissionCsv);

public sealed record TriggerWorkflowRequest(string TriggerRef);

public sealed record RequestExportRequest(string ReportType, string? FiltersJson);

public sealed record DecideExportRequest(bool Approve);

public sealed record InvokeAiToolRequest(string ToolName);

public sealed record GenerateAiDraftRequest(string ContentType, string PromptSummary, string UserPrompt);

public sealed record DecideAiDraftRequest(bool Approve);
