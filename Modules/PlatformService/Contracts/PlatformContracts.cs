namespace EduCare.Modules.Platform.Contracts;

/// <summary>
/// Public contract surface for the Platform & SaaS module (R1).
/// Other modules may reference this Contracts assembly only — never EduCare.Modules.Platform.
/// </summary>
public enum InstitutionType
{
    School = 1,
    Coaching = 2,
    Hybrid = 3
}

public enum TenantStatus
{
    PendingVerification = 1,
    Active = 2,
    GracePeriod = 3,
    RestrictedReadOnly = 4,
    Suspended = 5,
    Offboarding = 6,
    Closed = 7
}

public enum SubscriptionStatus
{
    Trialing = 1,
    Active = 2,
    GracePeriod = 3,
    RestrictedReadOnly = 4,
    Suspended = 5,
    Cancelled = 6
}

public static class PlatformModuleInfo
{
    public const string Name = "Platform";
    public const string TargetRelease = "R1";
}

public sealed record TenantSummaryDto(
    Guid Id,
    string Slug,
    string Name,
    InstitutionType InstitutionType,
    TenantStatus Status,
    string DefaultTimezone,
    string DefaultCurrency,
    IReadOnlyList<BranchSummaryDto> Branches);

public sealed record BranchSummaryDto(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    bool IsPrimary,
    bool IsActive,
    string TimezoneId);

public sealed record RegisteredTenantResult(
    Guid TenantId,
    string Slug,
    string Name,
    Guid PrimaryBranchId,
    string PrimaryBranchName,
    string DefaultTimezone,
    string PlanCode,
    DateTimeOffset? TrialEndsAtUtc = null);

public sealed record InvitationAcceptanceInfo(
    Guid InvitationId,
    Guid TenantId,
    Guid? BranchId,
    string Email,
    string RoleCode);

public interface ITenantProvisioningService
{
    Task<RegisteredTenantResult> ProvisionTenantAsync(
        string institutionName,
        string slug,
        InstitutionType institutionType,
        string contactEmail,
        string primaryBranchName,
        string timezoneId,
        string currency,
        string planCode,
        Guid ownerUserId,
        int? trialDaysOverride = null,
        bool activateImmediately = false,
        CancellationToken cancellationToken = default);

    Task<TenantSummaryDto?> GetTenantSummaryAsync(Guid tenantId, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, TenantSummaryDto>> GetTenantSummariesAsync(
        IReadOnlyCollection<Guid> tenantIds,
        CancellationToken cancellationToken = default);

    Task<bool> BranchBelongsToTenantAsync(Guid tenantId, Guid branchId, CancellationToken cancellationToken = default);

    Task<InvitationAcceptanceInfo?> ValidateInvitationTokenAsync(string rawToken, CancellationToken cancellationToken = default);

    Task MarkInvitationAcceptedAsync(Guid invitationId, Guid tenantId, CancellationToken cancellationToken = default);

    Task MarkTenantEmailVerifiedAsync(Guid tenantId, CancellationToken cancellationToken = default);

    Task<TenantSummaryDto?> ResolveTenantBySlugAsync(string slug, CancellationToken cancellationToken = default);

    Task<string> AllocateAdmissionNumberAsync(Guid tenantId, CancellationToken cancellationToken = default);
}

public interface IEntitlementChecker
{
    Task<bool> IsFeatureEnabledAsync(Guid tenantId, string featureKey, CancellationToken cancellationToken = default);

    Task<bool> IsTenantWriteAllowedAsync(Guid tenantId, CancellationToken cancellationToken = default);
}
