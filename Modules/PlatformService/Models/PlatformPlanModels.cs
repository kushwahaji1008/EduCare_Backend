namespace EduCare.Modules.Platform.Models;

public sealed record PlanFeatureInput(
    string FeatureKey,
    bool IsEnabled = true,
    long? LimitValue = null);

public sealed record UpsertSubscriptionPlanRequest(
    string Code,
    string Name,
    string Description,
    string BillingInterval,
    decimal PriceAmount,
    string Currency,
    int TrialDays,
    int MaxBranches,
    int MaxStudents,
    int MaxEmployees,
    int MaxStorageMb,
    bool IsActive,
    bool IsPublic,
    decimal? MonthlyPrice = null,
    decimal? AnnualPrice = null,
    IReadOnlyList<string>? FeatureKeys = null,
    IReadOnlyList<PlanFeatureInput>? Features = null);

public sealed record UpdateSubscriptionPlanRequest(
    string Name,
    string? Description,
    string? BillingInterval,
    decimal? MonthlyPrice,
    decimal? AnnualPrice,
    string? Currency,
    int? TrialDays,
    int? MaxBranches,
    int? MaxStudents,
    int? MaxEmployees,
    int? MaxStorageMb,
    bool? IsActive,
    bool? IsPublic,
    IReadOnlyList<string>? FeatureKeys = null,
    IReadOnlyList<PlanFeatureInput>? Features = null);

public sealed record SetTenantFeatureOverrideRequest(
    string FeatureKey,
    bool IsEnabled,
    long? LimitValue = null,
    string? Source = "Addon",
    DateTimeOffset? ExpiresAtUtc = null,
    string? Reason = null);

public sealed record ChangeSubscriptionPlanRequest(
    string PlanCode,
    string BillingInterval = "monthly");

public sealed record SetPlanStatusRequest(bool IsActive);

public sealed record CancelSubscriptionRequest(string? Reason = null);
