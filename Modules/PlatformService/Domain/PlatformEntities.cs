using System.Text.Json.Serialization;
using EduCare.Modules.Platform.Contracts;

namespace EduCare.Modules.Platform.Domain;

public sealed class FeatureCatalogItem
{
    public string Key { get; set; } = string.Empty;
    public string ModuleName { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Category { get; set; } = "Add-on"; // Base, Add-on, Add-on + Metered
    public bool IsMetered { get; set; }
    public string? MeterUnit { get; set; }
    public int SortOrder { get; set; }
}

public sealed class SubscriptionPlan
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string BillingInterval { get; set; } = "monthly";
    public decimal PriceAmount { get; set; }
    public decimal MonthlyPrice { get; set; }
    public decimal AnnualPrice { get; set; }
    public string Currency { get; set; } = "INR";
    public int TrialDays { get; set; } = 14;
    public int MaxBranches { get; set; } = 1;
    public int MaxStudents { get; set; } = 250;
    public int MaxEmployees { get; set; } = 15;
    public int MaxStorageMb { get; set; } = 2048;
    public bool IsActive { get; set; } = true;
    public bool IsPublic { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    public ICollection<PlanFeature> Features { get; init; } = [];
}

public sealed class PlanFeature
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid PlanId { get; set; }
    public string FeatureKey { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
    public long? LimitValue { get; set; }

    [JsonIgnore]

    public SubscriptionPlan? Plan { get; set; }
}

public sealed class TenantFeatureOverride
{
    public Guid TenantId { get; set; }
    public string FeatureKey { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
    public long? LimitValue { get; set; }
    public string Source { get; set; } = "Addon"; // Addon, CustomDeal, Trial, Revoked
    public DateTimeOffset? ExpiresAtUtc { get; set; }
    public string? Reason { get; set; }
    public Guid UpdatedByUserId { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class SubscriptionAddon
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string FeatureKey { get; set; } = string.Empty;
    public decimal PriceAmount { get; set; }
    public string Currency { get; set; } = "INR";
    public bool IsActive { get; set; } = true;
}

public sealed class Tenant
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public string Slug { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public InstitutionType InstitutionType { get; set; }
    public string ContactEmail { get; set; } = string.Empty;
    public DateTimeOffset? EmailVerifiedAtUtc { get; set; }
    public TenantStatus Status { get; set; } = TenantStatus.PendingVerification;
    public string DefaultTimezone { get; set; } = "Asia/Kolkata";
    public string DefaultCurrency { get; set; } = "INR";
    public string Locale { get; set; } = "en-IN";
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    public TenantSettings? Settings { get; set; }
    public ICollection<Branch> Branches { get; init; } = [];
}

public sealed class TenantSettings
{
    public Guid TenantId { get; init; }
    public string BrandingDisplayName { get; set; } = string.Empty;
    public string? SupportEmail { get; set; }
    public string? SupportPhone { get; set; }
    public int WorkingDaysMask { get; set; } = 63; // Mon-Sat
    public int AcademicYearStartMonth { get; set; } = 4; // April (India baseline)
    public string DateFormat { get; set; } = "dd MMM yyyy";
    public string? GstNumber { get; set; }
    public string PrimaryColorHex { get; set; } = "#0f172a";
    public string? LogoObjectKey { get; set; }
    public int AttendanceThresholdPercent { get; set; } = 75;
    public int LateFeeGraceDays { get; set; } = 5;
    public DateTimeOffset UpdatedAtUtc { get; set; }

    [JsonIgnore]

    public Tenant? Tenant { get; set; }
}

public sealed class Branch
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? AddressLine { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string CountryCode { get; set; } = "IN";
    public string TimezoneId { get; set; } = "Asia/Kolkata";
    public bool IsPrimary { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public string? UpdatedBy { get; set; }

    [JsonIgnore]

    public Tenant? Tenant { get; set; }
}

public sealed class TenantOnboardingStep
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string StepKey { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsCompleted { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public Guid? CompletedByUserId { get; set; }
}

public sealed class TenantSubscription
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid PlanId { get; set; }
    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Trialing;
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? TrialEndsAtUtc { get; set; }
    public DateTimeOffset CurrentPeriodStartUtc { get; set; }
    public DateTimeOffset CurrentPeriodEndUtc { get; set; }
    public DateTimeOffset? GracePeriodEndsAtUtc { get; set; }
    public DateTimeOffset? CancelledAtUtc { get; set; }
    public string? CancelReason { get; set; }
    public bool AutoRenew { get; set; } = true;
    public DateTimeOffset UpdatedAtUtc { get; set; }

    [JsonIgnore]

    public SubscriptionPlan? Plan { get; set; }
}

public sealed class FeatureEntitlement
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string FeatureKey { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
    public string Source { get; set; } = "Plan";
    public DateTimeOffset? ExpiresAtUtc { get; set; }
}

public sealed class TenantUsage
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string MetricKey { get; set; } = string.Empty;
    public long CurrentValue { get; set; }
    public long LimitValue { get; set; }
    public DateTimeOffset MeasuredAtUtc { get; set; }
}

public sealed class SubscriptionInvoice
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid SubscriptionId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string Currency { get; set; } = "INR";
    public decimal SubtotalAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public string Status { get; set; } = "Issued"; // Never an IsPaid boolean
    public DateTimeOffset PeriodStartUtc { get; set; }
    public DateTimeOffset PeriodEndUtc { get; set; }
    public DateTimeOffset IssuedAtUtc { get; set; }
    public DateTimeOffset DueAtUtc { get; set; }
}

public sealed class TenantInvitation
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid? BranchId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string RoleCode { get; set; } = string.Empty;
    public string TokenHash { get; set; } = string.Empty;
    public Guid InvitedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public DateTimeOffset? AcceptedAtUtc { get; set; }
    public DateTimeOffset? RevokedAtUtc { get; set; }
}

public sealed class TenantOffboardingRequest
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid RequestedByUserId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Status { get; set; } = "Requested";
    public Guid? ExportJobId { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public DateTimeOffset? ScheduledDeletionAfterUtc { get; set; }
}

public sealed class DataExportJob
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid RequestedByUserId { get; set; }
    public string ExportType { get; set; } = "tenant_full_export";
    public string Status { get; set; } = "Queued";
    public string? StorageObjectKey { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public string? ErrorMessage { get; set; }
}

public sealed class TenantDomain
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Hostname { get; set; } = string.Empty;
    public string VerificationTokenHash { get; set; } = string.Empty;
    public string Status { get; set; } = "PendingVerification"; // PendingVerification, Verified, Active, Disabled, Failed
    public bool IsPrimary { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? VerifiedAtUtc { get; set; }
    public DateTimeOffset? LastCheckedAtUtc { get; set; }
    public string? VerificationError { get; set; }
}

public sealed class InstitutionHoliday
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid? BranchId { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateOnly Date { get; set; }
    public string Category { get; set; } = "Public"; // Public, Institutional, Vacation
    public bool IsOptional { get; set; }
    public string? Description { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class TenantTemplate
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string TemplateKey { get; set; } = string.Empty;
    public string Channel { get; set; } = "email"; // email, sms, document
    public string Locale { get; set; } = "en-IN";
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class AdmissionNumberSequence
{
    public Guid TenantId { get; init; }
    public string Prefix { get; set; } = "ADM";
    public int NextNumber { get; set; } = 1;
    public int PaddingDigits { get; set; } = 5;
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class PlatformSupportTicket
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public string TicketNumber { get; set; } = string.Empty;
    public Guid TenantId { get; set; }
    public Guid CreatedByUserId { get; set; }
    public string CreatedByEmail { get; set; } = string.Empty;
    public Guid? AssignedToUserId { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string Category { get; set; } = "Technical"; // Technical, Billing, Security, Onboarding, FeatureRequest
    public string Priority { get; set; } = "Normal"; // Low, Normal, High, Critical
    public string Status { get; set; } = "Open"; // Open, InProgress, WaitingOnTenant, Resolved, Closed
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public DateTimeOffset? ResolvedAtUtc { get; set; }

    [JsonIgnore]
    public ICollection<PlatformSupportTicketMessage> Messages { get; init; } = [];

    [JsonIgnore]
    public ICollection<PlatformSupportAccessGrant> AccessGrants { get; init; } = [];
}

public sealed class PlatformSupportTicketMessage
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid TicketId { get; set; }
    public Guid AuthorUserId { get; set; }
    public string AuthorType { get; set; } = "tenant"; // tenant, platform
    public string AuthorDisplayName { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public bool IsInternalNote { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }

    [JsonIgnore]
    public PlatformSupportTicket? Ticket { get; set; }
}

public sealed class PlatformSupportAccessGrant
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid TicketId { get; set; }
    public Guid RequestedByUserId { get; set; }
    public string RequestedByEmail { get; set; } = string.Empty;
    public Guid? ApprovedByUserId { get; set; }
    public Guid? RevokedByUserId { get; set; }
    public string Scope { get; set; } = "ReadOnlyDiagnostics"; // ReadOnlyDiagnostics, ConfigurationAssist
    public string Reason { get; set; } = string.Empty;
    public int DurationMinutes { get; set; } = 60; // 15..240
    public string Status { get; set; } = "Pending"; // Pending, Approved, Rejected, Revoked
    public string? DecisionReason { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
    public DateTimeOffset? ExpiresAtUtc { get; set; }
    public DateTimeOffset? RevokedAtUtc { get; set; }

    [JsonIgnore]
    public PlatformSupportTicket? Ticket { get; set; }
}

public sealed class PlatformNotice
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string Severity { get; set; } = "Info"; // Info, Maintenance, Degraded, Outage
    public bool IsPublished { get; set; }
    public DateTimeOffset StartsAtUtc { get; set; }
    public DateTimeOffset? EndsAtUtc { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class SubscriptionInvoiceTransaction
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid InvoiceId { get; set; }
    public string TransactionType { get; set; } = "Payment"; // Payment, Refund, CreditNote
    public string Status { get; set; } = "Posted"; // PendingApproval, Posted, Rejected
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "INR";
    public string? PaymentReference { get; set; }
    public string? Notes { get; set; }
    public Guid? RelatedTransactionId { get; set; }
    public Guid RequestedByUserId { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }

    [JsonIgnore]
    public SubscriptionInvoice? Invoice { get; set; }
}

public sealed class PlatformFeatureFlag
{
    public string Key { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
    public int RolloutPercent { get; set; } = 100; // 0..100
    public string Environment { get; set; } = "all"; // all, development, staging, production
    public Guid UpdatedByUserId { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class PlatformPartner
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string PartnerType { get; set; } = "Referral"; // Reseller, Franchise, Referral
    public string ContactName { get; set; } = string.Empty;
    public string ContactEmail { get; set; } = string.Empty;
    public decimal CommissionRatePercent { get; set; } = 10m;
    public string Status { get; set; } = "PendingApproval"; // PendingApproval, Active, Suspended
    public Guid? ApprovedByUserId { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class PlatformTrialLead
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public string InstitutionName { get; set; } = string.Empty;
    public string ContactName { get; set; } = string.Empty;
    public string ContactEmail { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string DesiredPlanCode { get; set; } = "STARTER";
    public string Stage { get; set; } = "Lead"; // Lead, DemoScheduled, TrialActive, Converted, Lost
    public Guid AssignedSalesUserId { get; set; }
    public Guid? PartnerId { get; set; }
    public Guid? LinkedTenantId { get; set; }
    public DateTimeOffset? TrialEndsAtUtc { get; set; }
    public decimal EstimatedMonthlyValue { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class PlatformPartnerCommission
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid PartnerId { get; set; }
    public Guid? TrialLeadId { get; set; }
    public string EntryType { get; set; } = "Accrual"; // Accrual, Payout
    public string PeriodLabel { get; set; } = string.Empty;
    public decimal BasisAmount { get; set; }
    public decimal RatePercent { get; set; }
    public decimal CommissionAmount { get; set; }
    public string Currency { get; set; } = "INR";
    public string? Reference { get; set; }
    public Guid RecordedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
