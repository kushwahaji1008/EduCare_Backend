namespace EduCare.Modules.Platform.Models;

// Developer / SRE controls
public sealed record UpsertFeatureFlagRequest(
    string DisplayName,
    string? Description,
    bool IsEnabled,
    int RolloutPercent = 100,
    string Environment = "all");

// Sales / Partner controls
public sealed record CreatePartnerRequest(
    string Code,
    string Name,
    string PartnerType,
    string ContactName,
    string ContactEmail,
    decimal CommissionRatePercent);

public sealed record DecidePartnerStatusRequest(
    string Status); // Active or Suspended

public sealed record CreateTrialLeadRequest(
    string InstitutionName,
    string ContactName,
    string ContactEmail,
    string? Phone,
    string DesiredPlanCode,
    Guid? PartnerId,
    decimal EstimatedMonthlyValue,
    int TrialDays = 14,
    string? Notes = null);

public sealed record UpdateTrialLeadRequest(
    string? Stage,
    string? DesiredPlanCode,
    Guid? PartnerId,
    Guid? LinkedTenantId,
    decimal? EstimatedMonthlyValue,
    string? Notes);

public sealed record RecordPartnerCommissionRequest(
    Guid PartnerId,
    Guid? TrialLeadId,
    string EntryType, // Accrual or Payout
    string PeriodLabel,
    decimal BasisAmount,
    decimal? PayoutAmount,
    string? Currency,
    string? Reference);
