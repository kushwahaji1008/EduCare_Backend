namespace EduCore.BuildingBlocks.Abstractions.Security;

public interface ICurrentUser
{
    bool IsAuthenticated { get; }
    Guid? UserId { get; }
    string? Email { get; }
    Guid? ActiveTenantId { get; }
    Guid? ActiveBranchId { get; }
    bool IsPlatformMode { get; }
    IReadOnlyCollection<string> Roles { get; }
    IReadOnlyCollection<string> Permissions { get; }
    bool HasPermission(string permissionCode);
    bool HasBranchAccess(Guid branchId);
    bool HasRecentStepUp(TimeSpan maxAge);
}

public interface IPermissionAuthorizer
{
    bool IsAuthorized(ICurrentUser user, string permissionCode, Guid? branchId = null);
}

public interface IResourceAuthorizer<in TResource>
{
    Task<bool> CanAccessAsync(ICurrentUser user, TResource resource, string action, CancellationToken cancellationToken = default);
}

public interface ISecretConfigurationValidator
{
    void ValidateRequired(string sectionName, params (string EnvKey, string? Value)[] keys);
}

public interface IAuditEventRecorder
{
    Task RecordAsync(
        Guid? tenantId,
        Guid? branchId,
        Guid? actorUserId,
        string actorType,
        string action,
        string resourceType,
        string resourceId,
        string outcome,
        string? reason,
        string correlationId,
        string? ipAddressHash,
        string? metadataJson = null,
        string? outboxEventType = null,
        string? outboxPayloadJson = null,
        CancellationToken cancellationToken = default);
}

public static class RoleCodes
{
    public const string PlatformSuperAdmin = "PlatformSuperAdmin";
    public const string PlatformOpsManager = "PlatformOpsManager";
    public const string PlatformBilling = "PlatformBilling";
    public const string PlatformSupport = "PlatformSupport";
    public const string PlatformDeveloper = "PlatformDeveloper";
    public const string PlatformSecurityAuditor = "PlatformSecurityAuditor";
    public const string PlatformSales = "PlatformSales";
    public const string PlatformViewer = "PlatformViewer";

    public const string TenantOwner = "TenantOwner";
    public const string TenantAdmin = "TenantAdmin";
    public const string Principal = "Principal";
    public const string BranchManager = "BranchManager";
    public const string Accountant = "Accountant";
    public const string HrManager = "HrManager";
    public const string Teacher = "Teacher";
    public const string Receptionist = "Receptionist";
    public const string Parent = "Parent";
    public const string Student = "Student";

    public static readonly string[] AllPlatformRoles =
    [
        PlatformSuperAdmin,
        PlatformOpsManager,
        PlatformBilling,
        PlatformSupport,
        PlatformDeveloper,
        PlatformSecurityAuditor,
        PlatformSales,
        PlatformViewer
    ];

    public static readonly string[] MfaRequiredPlatformRoles =
    [
        PlatformSuperAdmin,
        PlatformOpsManager,
        PlatformBilling,
        PlatformSupport,
        PlatformDeveloper,
        PlatformSecurityAuditor
    ];

    public static readonly string[] PrivilegedTenantRoles =
        [TenantOwner, TenantAdmin, Principal, BranchManager, Accountant, HrManager];

    public static bool IsPlatformRole(string? roleCode) =>
        !string.IsNullOrWhiteSpace(roleCode) && AllPlatformRoles.Contains(roleCode, StringComparer.OrdinalIgnoreCase);

    public static bool RequiresMfaForPlatformRole(string? roleCode) =>
        !string.IsNullOrWhiteSpace(roleCode) && MfaRequiredPlatformRoles.Contains(roleCode, StringComparer.OrdinalIgnoreCase);
}

public static class PermissionCodes
{
    // Active SaaS control-plane permissions (enforced on live API endpoints)
    public const string PlatformTenantsRead = "platform.tenants.read";
    public const string PlatformTenantsManage = "platform.tenants.manage";
    public const string PlatformFeaturesRead = "platform.features.read";
    public const string PlatformPlansRead = "platform.plans.read";
    public const string PlatformPlansManage = "platform.plans.manage";
    public const string PlatformEntitlementsOverride = "platform.entitlements.override";
    public const string PlatformAnalyticsRead = "platform.analytics.read";
    public const string PlatformStaffRead = "platform.staff.read";
    public const string PlatformStaffManage = "platform.staff.manage";
    public const string PlatformDiagnosticsRead = "platform.diagnostics.read";
    public const string PlatformSecurityRead = "platform.security.read";
    public const string PlatformDatabasesManage = "platform.databases.manage";

    // Reserved granular SaaS control-plane permissions (endpoints pending implementation)
    public const string PlatformTenantsOffboard = "platform.tenants.offboard";
    public const string PlatformTenantsExportApprove = "platform.tenants.export_approve";
    public const string PlatformSecurityPolicyManage = "platform.security_policy.manage";
    public const string PlatformSupportAccessRequest = "platform.support_access.request";
    public const string PlatformSupportAccessApprove = "platform.support_access.approve";
    public const string PlatformNoticesRead = "platform.notices.read";
    public const string PlatformNoticesManage = "platform.notices.manage";
    public const string PlatformTicketsRead = "platform.tickets.read";
    public const string PlatformTicketsManage = "platform.tickets.manage";
    public const string PlatformBillingInvoicesManage = "platform.billing.invoices.manage";
    public const string PlatformBillingRefundsApprove = "platform.billing.refunds.approve";
    public const string PlatformBillingReportsRead = "platform.billing.reports.read";
    public const string PlatformFeatureFlagsManage = "platform.feature_flags.manage";
    public const string PlatformJobsRetry = "platform.jobs.retry";
    public const string PlatformIntegrationsLogsRead = "platform.integrations.logs.read";
    public const string PlatformVulnerabilitiesRead = "platform.vulnerabilities.read";
    public const string PlatformAuditExport = "platform.audit.export";
    public const string PlatformSalesTrialsManage = "platform.sales.trials.manage";
    public const string PlatformSalesPartnersManage = "platform.sales.partners.manage";
    public const string PlatformResellersApprove = "platform.resellers.approve";

    public const string TenantSettingsRead = "tenant.settings.read";
    public const string TenantSettingsWrite = "tenant.settings.write";
    public const string BranchesRead = "tenant.branches.read";
    public const string BranchesWrite = "tenant.branches.write";
    public const string OnboardingManage = "tenant.onboarding.manage";
    public const string InvitationsManage = "tenant.invitations.manage";
    public const string SubscriptionRead = "tenant.subscription.read";
    public const string SubscriptionManage = "tenant.subscription.manage";
    public const string TenantEntitlementsRead = "tenant.entitlements.read";
    public const string OffboardingManage = "tenant.offboarding.manage";

    public const string UsersRead = "iam.users.read";
    public const string UsersManage = "iam.users.manage";
    public const string RolesRead = "iam.roles.read";
    public const string RolesManage = "iam.roles.manage";
    public const string SecurityPolicyManage = "iam.security_policy.manage";
    public const string AuditRead = "audit.logs.read";

    public const string AdmissionsManage = "admissions.manage";
    public const string StudentsRead = "students.read";
    public const string StudentsWrite = "students.write";
    public const string AttendanceMark = "attendance.mark";
    public const string AttendanceApprove = "attendance.approve";
    public const string FinanceRead = "finance.read";
    public const string FinanceCollect = "finance.collect";
    public const string FinanceAccountingManage = "finance.accounting.manage";
    public const string FinanceApprove = "finance.approve";
    public const string HrRead = "hr.read";
    public const string HrWrite = "hr.write";
    public const string HrLeaveApprove = "hr.leave.approve";
    public const string HrPayrollPrepare = "hr.payroll.prepare";
    public const string HrPayrollApprove = "hr.payroll.approve";
    public const string HrPayrollExecute = "hr.payroll.execute";
    public const string AcademicsRead = "academics.read";
    public const string AcademicsManage = "academics.manage";
    public const string ExamsRead = "exams.read";
    public const string ExamsMarksWrite = "exams.marks.write";
    public const string ExamsManage = "exams.manage";
    public const string ExamsPublish = "exams.publish";
    public const string LmsManage = "lms.manage";
    public const string CampusLibraryManage = "campus.library.manage";
    public const string CampusTransportManage = "campus.transport.manage";
    public const string CampusHostelsManage = "campus.hostels.manage";
    public const string CampusInventoryRead = "campus.inventory.read";
    public const string CampusInventoryManage = "campus.inventory.manage";
    public const string CampusVisitorsManage = "campus.visitors.manage";
    public const string CampusGatepassRequest = "campus.gatepass.request";
    public const string CampusGatepassApprove = "campus.gatepass.approve";
    public const string CommsNoticesPublish = "comms.notices.publish";
    public const string ReportsRead = "reports.read";
    public const string ReportsExport = "reports.export";
    public const string ReportsExportApprove = "reports.export.approve";
    public const string StorageUpload = "storage.upload";
    public const string StorageRead = "storage.read";
    public const string StorageManage = "storage.manage";
    public const string PortalChildRead = "portal.child.read";
    public const string PortalSelfRead = "portal.self.read";
}

public sealed record AuthenticatedSessionSnapshot(
    Guid SessionId,
    Guid UserId,
    string Email,
    string FullName,
    bool IsPlatformSuperAdmin,
    bool IsPlatformSupportAgent,
    bool IsPlatformMode,
    Guid? ActiveTenantId,
    Guid? ActiveBranchId,
    bool MfaVerified,
    bool MfaSetupRequired,
    DateTimeOffset? LastStepUpAtUtc,
    IReadOnlyCollection<string> Roles,
    IReadOnlyCollection<string> Permissions,
    bool AllBranchesAllowed,
    IReadOnlyCollection<Guid> AllowedBranchIds,
    bool MustChangePassword = false,
    string? PlatformRoleCode = null);

public interface ISessionAuthenticator
{
    Task<AuthenticatedSessionSnapshot?> AuthenticateSessionTokenAsync(
        string rawSessionToken,
        CancellationToken cancellationToken = default);
}

public interface IAuthorizationPolicyContext
{
    AuthenticatedSessionSnapshot? CurrentSession { get; }
    bool HasPermission(string permissionCode);
    bool HasBranchAccess(Guid branchId);
    bool HasRecentStepUp(TimeSpan maxAge);
}
