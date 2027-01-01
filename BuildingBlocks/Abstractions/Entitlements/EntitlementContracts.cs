namespace EduCare.BuildingBlocks.Abstractions.Entitlements;

/// <summary>
/// Canonical 18 SaaS feature entitlement keys enforced dynamically via plan_features
/// and tenant_feature_overrides. Modules must NEVER hardcode plan names (e.g. "Pro").
/// </summary>
public static class EntitlementKeys
{
    public const string Core = "service.core";
    public const string Admissions = "service.admissions";
    public const string AcademicSchool = "service.academic.school";
    public const string AcademicCoaching = "service.academic.coaching";
    public const string AcademicTimetable = "service.academic.timetable";
    public const string AttendanceCore = "service.attendance.core";
    public const string AttendanceDevices = "service.attendance.devices";
    public const string ExamCore = "service.exam.core";
    public const string ExamOmr = "service.exam.omr";
    public const string LearningLms = "service.learning.lms";
    public const string FinanceFees = "service.finance.fees";
    public const string FinanceOnlinePayments = "service.finance.online_payments";
    public const string FinanceAccounting = "service.finance.accounting";
    public const string HrPayroll = "service.hr.payroll";
    public const string CampusLibrary = "service.campus.library";
    public const string CampusOperations = "service.campus.operations";
    public const string CommsPortals = "service.comms.portals";
    public const string AnalyticsIntelligence = "service.analytics.intelligence";

    public static readonly string[] All =
    [
        Core,
        Admissions,
        AcademicSchool,
        AcademicCoaching,
        AcademicTimetable,
        AttendanceCore,
        AttendanceDevices,
        ExamCore,
        ExamOmr,
        LearningLms,
        FinanceFees,
        FinanceOnlinePayments,
        FinanceAccounting,
        HrPayroll,
        CampusLibrary,
        CampusOperations,
        CommsPortals,
        AnalyticsIntelligence
    ];

    public sealed record FeatureSeedSpec(
        string Key,
        string ModuleName,
        string DisplayName,
        string Category,
        bool IsMetered,
        string? MeterUnit,
        int SortOrder);

    public static readonly IReadOnlyList<FeatureSeedSpec> Catalog =
    [
        new(Core, "Platform, Identity, Student, Storage", "Core Institution Platform", "Base", true, "students,branches,gb", 1),
        new(Admissions, "AdmissionsService", "CRM & Admissions Pipeline", "Add-on", false, null, 2),
        new(AcademicSchool, "AcademicService", "School Academics (Classes/Sections)", "Add-on", false, null, 3),
        new(AcademicCoaching, "AcademicService", "Coaching Academics (Courses/Batches)", "Add-on", false, null, 4),
        new(AcademicTimetable, "AcademicService", "Timetable & Substitutions", "Add-on", false, null, 5),
        new(AttendanceCore, "AttendanceService", "Student & Staff Attendance", "Add-on", false, null, 6),
        new(AttendanceDevices, "AttendanceService", "Biometric / RFID / QR Device Sync", "Add-on", false, null, 7),
        new(ExamCore, "ExamService", "Exams, Grading & Report Cards", "Add-on", false, null, 8),
        new(ExamOmr, "ExamService", "OMR Sheet Import & Scoring", "Add-on", false, null, 9),
        new(LearningLms, "LearningService", "LMS, Homework & Doubt Desk", "Add-on", false, null, 10),
        new(FinanceFees, "FinanceService", "Fees, Invoices & Receipts", "Add-on", false, null, 11),
        new(FinanceOnlinePayments, "FinanceService", "Online Payment Gateway", "Add-on", false, null, 12),
        new(FinanceAccounting, "FinanceService", "Double-Entry Accounting & Expenses", "Add-on", false, null, 13),
        new(HrPayroll, "HrService, PayrollService", "HR, Leaves & Payroll Runs", "Add-on", false, null, 14),
        new(CampusLibrary, "CampusService", "Library Management", "Add-on", false, null, 15),
        new(CampusOperations, "CampusService", "Transport, Hostels, Assets & Visitors", "Add-on", false, null, 16),
        new(CommsPortals, "NotificationService, StudentService", "Communications & Role Portals", "Add-on + Metered", true, "credits", 17),
        new(AnalyticsIntelligence, "AnalyticsService", "Workflows, Reports & AI Intelligence", "Add-on + Metered", true, "tokens", 18)
    ];

    public static bool IsKnown(string? key) =>
        !string.IsNullOrWhiteSpace(key) && All.Contains(key, StringComparer.Ordinal);
}

public sealed record ResolvedFeatureEntitlement(
    string Key,
    bool IsEnabled,
    long? LimitValue,
    string Source,
    DateTimeOffset? ExpiresAtUtc);

public sealed record ResolvedTenantEntitlements(
    Guid TenantId,
    string? PlanCode,
    string? TenantStatus,
    IReadOnlyDictionary<string, ResolvedFeatureEntitlement> Features,
    IReadOnlyDictionary<string, long> UsageCurrent,
    IReadOnlyDictionary<string, long> UsageLimits,
    DateTimeOffset ResolvedAtUtc,
    string? SubscriptionStatus = null,
    DateTimeOffset? TrialEndsAtUtc = null,
    bool IsTrialExpired = false);

public interface IEntitlementResolver
{
    Task<ResolvedTenantEntitlements> ResolveAsync(Guid tenantId, CancellationToken cancellationToken = default);
    Task<bool> IsEnabledAsync(Guid tenantId, string featureKey, CancellationToken cancellationToken = default);
    Task InvalidateTenantAsync(Guid tenantId, CancellationToken cancellationToken = default);
    Task InvalidatePlanAsync(Guid planId, CancellationToken cancellationToken = default);
}
