using EduCore.BuildingBlocks.Abstractions.Security;
using EduCore.Modules.Identity.Contracts;
using EduCore.Modules.Identity.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Modules.Identity.Persistence;

/// <summary>
/// Idempotently seeds least-privilege permissions and system role templates matching SRS §3.
/// </summary>
public static class IdentityCatalogSeeder
{
    public static async Task SeedAsync(IdentityDbContext db, CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
            // System role seeding runs strictly as educore_owner inside a transaction-local platform scope (SEC-TEN-002).
            await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.platform_scope', 'true', true);", cancellationToken);

            // Remap legacy 7-role platform codes to the canonical 8 SaaS control-plane roles (idempotent).
            await db.Database.ExecuteSqlRawAsync("""
                UPDATE public.users
                   SET platform_role_code = CASE platform_role_code
                       WHEN 'PlatformOperationsManager' THEN 'PlatformOpsManager'
                       WHEN 'PlatformBillingManager' THEN 'PlatformBilling'
                       WHEN 'PlatformSupportAgent' THEN 'PlatformSupport'
                       WHEN 'PlatformSecurityManager' THEN 'PlatformSecurityAuditor'
                       WHEN 'PlatformAuditor' THEN 'PlatformSecurityAuditor'
                       ELSE platform_role_code
                   END
                 WHERE platform_role_code IN (
                     'PlatformOperationsManager',
                     'PlatformBillingManager',
                     'PlatformSupportAgent',
                     'PlatformSecurityManager',
                     'PlatformAuditor'
                 );
                """, cancellationToken);

            var permissionSpecs = new (string Code, string Module, string Description)[]
        {
            (PermissionCodes.PlatformTenantsRead, "platform", "View tenants in SaaS control plane"),
            (PermissionCodes.PlatformTenantsManage, "platform", "Update tenant status, grace period, or suspension"),
            (PermissionCodes.PlatformFeaturesRead, "platform", "View the 18 canonical feature catalog entries for the Plan Builder"),
            (PermissionCodes.PlatformPlansRead, "platform", "View SaaS plans, pricing tiers, add-ons, and limits"),
            (PermissionCodes.PlatformPlansManage, "platform", "Manage SaaS plans, pricing tiers, trials, and feature mappings"),
            (PermissionCodes.PlatformEntitlementsOverride, "platform", "Grant or revoke per-tenant add-on feature overrides"),
            (PermissionCodes.PlatformAnalyticsRead, "platform", "View platform tenant and subscription analytics"),
            (PermissionCodes.PlatformStaffRead, "platform", "View SaaS platform staff and role matrix"),
            (PermissionCodes.PlatformStaffManage, "platform", "Create, update, and deactivate SaaS platform staff"),
            (PermissionCodes.PlatformDiagnosticsRead, "platform", "View system telemetry, DB/RLS health, and diagnostics"),
            (PermissionCodes.PlatformSecurityRead, "platform", "View platform security policies, sessions, and sensitive data-access logs"),
            (PermissionCodes.PlatformDatabasesManage, "platform", "Provision, map, migrate, and verify dedicated tenant databases"),
            (PermissionCodes.PlatformTenantsOffboard, "platform", "[Reserved] Approve permanent tenant offboarding and data erasure"),
            (PermissionCodes.PlatformTenantsExportApprove, "platform", "[Reserved] Approve governed tenant data exports"),
            (PermissionCodes.PlatformSecurityPolicyManage, "platform", "[Reserved] Configure global MFA, session, password, and IP allowlist policies"),
            (PermissionCodes.PlatformSupportAccessRequest, "platform", "[Reserved] Request ticket-linked time-limited support access into a tenant"),
            (PermissionCodes.PlatformSupportAccessApprove, "platform", "[Reserved] Approve or reject time-limited support-access requests"),
            (PermissionCodes.PlatformNoticesRead, "platform", "[Reserved] View platform maintenance notices and service status banners"),
            (PermissionCodes.PlatformNoticesManage, "platform", "[Reserved] Publish platform maintenance notices and outage banners"),
            (PermissionCodes.PlatformTicketsRead, "platform", "[Reserved] View customer support ticket queues"),
            (PermissionCodes.PlatformTicketsManage, "platform", "[Reserved] Triage, reply to, and resolve customer support tickets"),
            (PermissionCodes.PlatformBillingInvoicesManage, "platform", "[Reserved] Manage SaaS invoices, renewals, upgrades, and payment reconciliations"),
            (PermissionCodes.PlatformBillingRefundsApprove, "platform", "[Reserved] Process and approve SaaS subscription refunds and credit notes"),
            (PermissionCodes.PlatformBillingReportsRead, "platform", "[Reserved] View and export MRR, ARR, churn, and GST SaaS finance reports"),
            (PermissionCodes.PlatformFeatureFlagsManage, "platform", "[Reserved] Manage feature flags, gradual rollouts, and runtime config toggles"),
            (PermissionCodes.PlatformJobsRetry, "platform", "[Reserved] Monitor outbox/DLQ workers and retry failed non-financial jobs"),
            (PermissionCodes.PlatformIntegrationsLogsRead, "platform", "[Reserved] View sanitized webhook, SMS, WhatsApp, GPS, and email delivery logs"),
            (PermissionCodes.PlatformVulnerabilitiesRead, "platform", "[Reserved] View dependency and container vulnerability scans and alerts"),
            (PermissionCodes.PlatformAuditExport, "platform", "[Reserved] Export signed compliance evidence reports (DPDP/CERT-In/drills)"),
            (PermissionCodes.PlatformSalesTrialsManage, "platform", "[Reserved] Create and track SaaS demo/trial tenants and conversion funnels"),
            (PermissionCodes.PlatformSalesPartnersManage, "platform", "[Reserved] Manage reseller, franchise, and referral partner attribution and commissions"),
            (PermissionCodes.PlatformResellersApprove, "platform", "[Reserved] Approve reseller/partner onboarding and branch-expansion requests"),
            (PermissionCodes.TenantSettingsRead, "tenant", "Read institution settings"),
            (PermissionCodes.TenantSettingsWrite, "tenant", "Update institution settings"),
            (PermissionCodes.BranchesRead, "tenant", "List and view branches"),
            (PermissionCodes.BranchesWrite, "tenant", "Create or update branches"),
            (PermissionCodes.OnboardingManage, "tenant", "Complete onboarding checklist steps"),
            (PermissionCodes.InvitationsManage, "tenant", "Invite members and revoke invitations"),
            (PermissionCodes.SubscriptionRead, "tenant", "View subscription plan, entitlements, and usage"),
            (PermissionCodes.SubscriptionManage, "tenant", "Manage subscription changes or cancellations"),
            (PermissionCodes.TenantEntitlementsRead, "tenant", "Read active resolved tenant feature entitlements and remaining quotas"),
            (PermissionCodes.OffboardingManage, "tenant", "Request data exports and tenant offboarding"),
            (PermissionCodes.UsersRead, "iam", "List members and roles"),
            (PermissionCodes.UsersManage, "iam", "Assign roles and branch access to members"),
            (PermissionCodes.RolesRead, "iam", "View roles and permissions"),
            (PermissionCodes.RolesManage, "iam", "Create custom roles and edit role permissions"),
            (PermissionCodes.SecurityPolicyManage, "iam", "Configure tenant MFA, session, and lockout policies"),
            (PermissionCodes.AuditRead, "audit", "Read tenant-scoped immutable audit logs"),
            (PermissionCodes.AdmissionsManage, "crm", "Manage enquiries and admission applications"),
            (PermissionCodes.StudentsRead, "students", "View permitted student profiles"),
            (PermissionCodes.StudentsWrite, "students", "Create and update student records"),
            (PermissionCodes.AttendanceMark, "attendance", "Mark assigned class/batch attendance"),
            (PermissionCodes.AttendanceApprove, "attendance", "Approve attendance corrections"),
            (PermissionCodes.FinanceRead, "finance", "View fee structures, invoices, and reports"),
            (PermissionCodes.FinanceCollect, "finance", "Record fee collections and receipts"),
            (PermissionCodes.FinanceAccountingManage, "finance", "Manage fee categories/structures, chart of accounts, and balanced journals"),
            (PermissionCodes.FinanceApprove, "finance", "Approve refunds, waivers, concessions, and receipt cancellations"),
            (PermissionCodes.HrRead, "hr", "View employee records and leaves"),
            (PermissionCodes.HrWrite, "hr", "Create, update, and separate employees, departments, shifts, and leave types"),
            (PermissionCodes.HrLeaveApprove, "hr", "Approve or reject employee leave requests"),
            (PermissionCodes.HrPayrollPrepare, "hr", "Prepare payroll runs"),
            (PermissionCodes.HrPayrollApprove, "hr", "Approve payroll runs and reveal masked compensation"),
            (PermissionCodes.HrPayrollExecute, "hr", "Execute approved payroll runs with payment references"),
            (PermissionCodes.AcademicsRead, "academics", "View academic sessions, classes, batches, subjects, and published timetable"),
            (PermissionCodes.AcademicsManage, "academics", "Manage sessions, classes, batches, and timetables"),
            (PermissionCodes.ExamsRead, "exams", "View published exams, schedules, and permitted report cards"),
            (PermissionCodes.ExamsMarksWrite, "exams", "Enter or import exam marks and submit for review"),
            (PermissionCodes.ExamsManage, "exams", "Manage exams, blueprints, question bank, and grading scales"),
            (PermissionCodes.ExamsPublish, "exams", "Approve and publish reviewed exam results"),
            (PermissionCodes.LmsManage, "learning", "Manage LMS courses, modules, lessons, homework, grading, doubts, and AI drafts"),
            (PermissionCodes.CampusLibraryManage, "campus", "Manage library catalog, loans, renewals, returns, and audits"),
            (PermissionCodes.CampusTransportManage, "campus", "Manage transport vehicles, routes, and student assignments"),
            (PermissionCodes.CampusHostelsManage, "campus", "Manage hostels, rooms, and bed allocations"),
            (PermissionCodes.CampusInventoryRead, "campus", "View inventory assets and maintenance tickets"),
            (PermissionCodes.CampusInventoryManage, "campus", "Manage inventory assets, stock transactions, and maintenance tickets"),
            (PermissionCodes.CampusVisitorsManage, "campus", "Check in and check out campus visitors"),
            (PermissionCodes.CampusGatepassRequest, "campus", "Request student/visitor gate passes"),
            (PermissionCodes.CampusGatepassApprove, "campus", "Approve and redeem gate passes"),
            (PermissionCodes.CommsNoticesPublish, "comms", "Broadcast notices and announcements"),
            (PermissionCodes.ReportsRead, "reports", "View and run standard role-scoped reports"),
            (PermissionCodes.ReportsExport, "reports", "Request and download authorized report exports"),
            (PermissionCodes.ReportsExportApprove, "reports", "Approve sensitive DLP-protected report exports"),
            (PermissionCodes.StorageUpload, "storage", "Upload validated files to private storage"),
            (PermissionCodes.StorageRead, "storage", "View file metadata and issue authorized download tickets"),
            (PermissionCodes.StorageManage, "storage", "Soft-delete and retire stored files"),
            (PermissionCodes.PortalChildRead, "portal", "Read linked child records only"),
            (PermissionCodes.PortalSelfRead, "portal", "Read own student records only")
        };

        var permissionsByCode = await db.Permissions.ToDictionaryAsync(p => p.Code, StringComparer.Ordinal, cancellationToken);
        foreach (var (code, module, description) in permissionSpecs)
        {
            if (!permissionsByCode.TryGetValue(code, out var perm))
            {
                perm = new Permission { Code = code, Module = module, Description = description };
                db.Permissions.Add(perm);
                permissionsByCode[code] = perm;
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        string[] allPlatformPerms =
        [
            PermissionCodes.PlatformTenantsRead, PermissionCodes.PlatformTenantsManage, PermissionCodes.PlatformFeaturesRead,
            PermissionCodes.PlatformPlansRead, PermissionCodes.PlatformPlansManage, PermissionCodes.PlatformEntitlementsOverride,
            PermissionCodes.PlatformAnalyticsRead, PermissionCodes.PlatformStaffRead, PermissionCodes.PlatformStaffManage, PermissionCodes.PlatformDiagnosticsRead,
            PermissionCodes.PlatformSecurityRead, PermissionCodes.PlatformDatabasesManage, PermissionCodes.PlatformTenantsOffboard, PermissionCodes.PlatformTenantsExportApprove,
            PermissionCodes.PlatformSecurityPolicyManage, PermissionCodes.PlatformSupportAccessRequest, PermissionCodes.PlatformSupportAccessApprove,
            PermissionCodes.PlatformNoticesRead, PermissionCodes.PlatformNoticesManage, PermissionCodes.PlatformTicketsRead, PermissionCodes.PlatformTicketsManage,
            PermissionCodes.PlatformBillingInvoicesManage, PermissionCodes.PlatformBillingRefundsApprove, PermissionCodes.PlatformBillingReportsRead,
            PermissionCodes.PlatformFeatureFlagsManage, PermissionCodes.PlatformJobsRetry, PermissionCodes.PlatformIntegrationsLogsRead,
            PermissionCodes.PlatformVulnerabilitiesRead, PermissionCodes.PlatformAuditExport, PermissionCodes.PlatformSalesTrialsManage,
            PermissionCodes.PlatformSalesPartnersManage, PermissionCodes.PlatformResellersApprove, PermissionCodes.AuditRead
        ];

        string[] allTenantPerms =
        [
            PermissionCodes.TenantSettingsRead, PermissionCodes.TenantSettingsWrite, PermissionCodes.BranchesRead, PermissionCodes.BranchesWrite,
            PermissionCodes.OnboardingManage, PermissionCodes.InvitationsManage, PermissionCodes.SubscriptionRead, PermissionCodes.SubscriptionManage,
            PermissionCodes.TenantEntitlementsRead,
            PermissionCodes.OffboardingManage, PermissionCodes.UsersRead, PermissionCodes.UsersManage, PermissionCodes.RolesRead, PermissionCodes.RolesManage,
            PermissionCodes.SecurityPolicyManage, PermissionCodes.AuditRead, PermissionCodes.AdmissionsManage, PermissionCodes.StudentsRead, PermissionCodes.StudentsWrite,
            PermissionCodes.AttendanceMark, PermissionCodes.AttendanceApprove, PermissionCodes.FinanceRead, PermissionCodes.FinanceCollect,
            PermissionCodes.FinanceAccountingManage, PermissionCodes.FinanceApprove, PermissionCodes.HrRead, PermissionCodes.HrWrite, PermissionCodes.HrLeaveApprove,
            PermissionCodes.HrPayrollPrepare, PermissionCodes.HrPayrollApprove, PermissionCodes.HrPayrollExecute, PermissionCodes.AcademicsRead, PermissionCodes.AcademicsManage,
            PermissionCodes.ExamsRead, PermissionCodes.ExamsMarksWrite, PermissionCodes.ExamsManage, PermissionCodes.ExamsPublish, PermissionCodes.LmsManage,
            PermissionCodes.CampusLibraryManage, PermissionCodes.CampusTransportManage, PermissionCodes.CampusHostelsManage, PermissionCodes.CampusInventoryRead,
            PermissionCodes.CampusInventoryManage, PermissionCodes.CampusVisitorsManage, PermissionCodes.CampusGatepassRequest, PermissionCodes.CampusGatepassApprove,
            PermissionCodes.CommsNoticesPublish, PermissionCodes.ReportsRead, PermissionCodes.ReportsExport, PermissionCodes.ReportsExportApprove,
            PermissionCodes.StorageUpload, PermissionCodes.StorageRead, PermissionCodes.StorageManage
        ];

        var roleSpecs = new (string Code, string Name, string Description, bool IsPrivileged, string[] Perms)[]
        {
            (RoleCodes.PlatformSuperAdmin, "Platform Super Admin", "Full SaaS control-plane access across tenants, plans, billing, ops, security, internal staff, and compliance (tenant support access remains ticket-linked and audited)", true, allPlatformPerms),
            (RoleCodes.PlatformOpsManager, "Platform Operations Manager", "Tenant lifecycle, onboarding, grace periods, suspensions, support-access approvals, maintenance notices, health/usage metrics, and reseller/branch approvals", true,
                [PermissionCodes.PlatformTenantsRead, PermissionCodes.PlatformTenantsManage, PermissionCodes.PlatformDatabasesManage, PermissionCodes.PlatformFeaturesRead, PermissionCodes.PlatformPlansRead, PermissionCodes.PlatformAnalyticsRead, PermissionCodes.PlatformDiagnosticsRead, PermissionCodes.PlatformSupportAccessApprove, PermissionCodes.PlatformNoticesRead, PermissionCodes.PlatformNoticesManage, PermissionCodes.PlatformTicketsRead, PermissionCodes.PlatformResellersApprove]),
            (RoleCodes.PlatformBilling, "Platform Billing & Finance", "SaaS subscription plans, 18 feature toggles, add-ons, overrides, trials, invoices, renewals, refunds/credit notes, and MRR/ARR/GST finance reporting", true,
                [PermissionCodes.PlatformTenantsRead, PermissionCodes.PlatformFeaturesRead, PermissionCodes.PlatformPlansRead, PermissionCodes.PlatformPlansManage, PermissionCodes.PlatformEntitlementsOverride, PermissionCodes.PlatformAnalyticsRead, PermissionCodes.PlatformBillingInvoicesManage, PermissionCodes.PlatformBillingRefundsApprove, PermissionCodes.PlatformBillingReportsRead]),
            (RoleCodes.PlatformSupport, "Platform Support Agent", "Support ticket handling, basic read-only tenant metadata, ticket-linked support-access requests, status banners, and sanitized delivery status logs", true,
                [PermissionCodes.PlatformTenantsRead, PermissionCodes.PlatformPlansRead, PermissionCodes.PlatformTicketsRead, PermissionCodes.PlatformTicketsManage, PermissionCodes.PlatformSupportAccessRequest, PermissionCodes.PlatformNoticesRead, PermissionCodes.PlatformIntegrationsLogsRead]),
            (RoleCodes.PlatformDeveloper, "Platform Developer / SRE", "Feature flags, API telemetry, health/RLS diagnostics, worker/outbox/DLQ retries, tenant DB migrations, sanitized integration logs, and vulnerability scans", true,
                [PermissionCodes.PlatformTenantsRead, PermissionCodes.PlatformDiagnosticsRead, PermissionCodes.PlatformDatabasesManage, PermissionCodes.PlatformAnalyticsRead, PermissionCodes.PlatformFeatureFlagsManage, PermissionCodes.PlatformJobsRetry, PermissionCodes.PlatformIntegrationsLogsRead, PermissionCodes.PlatformVulnerabilitiesRead]),
            (RoleCodes.PlatformSecurityAuditor, "Security & Compliance Auditor", "Strictly read-only access to global security audit logs, staff/MFA/permission events, diagnostics, vulnerability registers, and signed compliance exports", true,
                [PermissionCodes.PlatformTenantsRead, PermissionCodes.PlatformFeaturesRead, PermissionCodes.PlatformAnalyticsRead, PermissionCodes.PlatformSecurityRead, PermissionCodes.PlatformStaffRead, PermissionCodes.PlatformDiagnosticsRead, PermissionCodes.PlatformVulnerabilitiesRead, PermissionCodes.PlatformAuditExport, PermissionCodes.AuditRead]),
            (RoleCodes.PlatformSales, "Sales / Partner Manager", "SaaS demo/trial tenant tracking, conversion funnels, partner/referral attribution and commissions, and read-only plan/pricing catalog (MFA optional)", false,
                [PermissionCodes.PlatformFeaturesRead, PermissionCodes.PlatformPlansRead, PermissionCodes.PlatformAnalyticsRead, PermissionCodes.PlatformSalesTrialsManage, PermissionCodes.PlatformSalesPartnersManage]),
            (RoleCodes.PlatformViewer, "Support Lead / Read-Only Viewer", "Strictly read-only access to tenant directory summaries, subscription statuses, high-level KPIs, support queues, and service status banners (MFA optional)", false,
                [PermissionCodes.PlatformTenantsRead, PermissionCodes.PlatformFeaturesRead, PermissionCodes.PlatformPlansRead, PermissionCodes.PlatformAnalyticsRead, PermissionCodes.PlatformTicketsRead, PermissionCodes.PlatformNoticesRead]),
            (RoleCodes.TenantOwner, "Tenant Owner", "Institution owner with full tenant authority", true, allTenantPerms),
            (RoleCodes.TenantAdmin, "Tenant Admin", "Delegated institution administrator", true,
                [PermissionCodes.TenantSettingsRead, PermissionCodes.TenantSettingsWrite, PermissionCodes.BranchesRead, PermissionCodes.BranchesWrite, PermissionCodes.OnboardingManage, PermissionCodes.InvitationsManage, PermissionCodes.SubscriptionRead, PermissionCodes.TenantEntitlementsRead, PermissionCodes.UsersRead, PermissionCodes.UsersManage, PermissionCodes.RolesRead, PermissionCodes.AuditRead, PermissionCodes.AdmissionsManage, PermissionCodes.StudentsRead, PermissionCodes.StudentsWrite, PermissionCodes.AttendanceMark, PermissionCodes.AttendanceApprove, PermissionCodes.AcademicsRead, PermissionCodes.AcademicsManage, PermissionCodes.ExamsRead, PermissionCodes.ExamsMarksWrite, PermissionCodes.ExamsManage, PermissionCodes.ExamsPublish, PermissionCodes.LmsManage, PermissionCodes.CampusLibraryManage, PermissionCodes.CampusTransportManage, PermissionCodes.CampusHostelsManage, PermissionCodes.CampusInventoryRead, PermissionCodes.CampusInventoryManage, PermissionCodes.CampusVisitorsManage, PermissionCodes.CampusGatepassRequest, PermissionCodes.CampusGatepassApprove, PermissionCodes.CommsNoticesPublish, PermissionCodes.ReportsRead, PermissionCodes.ReportsExport, PermissionCodes.StorageUpload, PermissionCodes.StorageRead, PermissionCodes.StorageManage]),
            (RoleCodes.Principal, "Principal / Director", "Academic and staff supervision", true,
                [PermissionCodes.TenantSettingsRead, PermissionCodes.BranchesRead, PermissionCodes.TenantEntitlementsRead, PermissionCodes.UsersRead, PermissionCodes.StudentsRead, PermissionCodes.AttendanceApprove, PermissionCodes.HrRead, PermissionCodes.HrLeaveApprove, PermissionCodes.AcademicsRead, PermissionCodes.AcademicsManage, PermissionCodes.ExamsRead, PermissionCodes.ExamsMarksWrite, PermissionCodes.ExamsManage, PermissionCodes.ExamsPublish, PermissionCodes.LmsManage, PermissionCodes.CampusLibraryManage, PermissionCodes.CampusInventoryRead, PermissionCodes.CommsNoticesPublish, PermissionCodes.ReportsRead, PermissionCodes.ReportsExport, PermissionCodes.StorageRead, PermissionCodes.AuditRead]),
            (RoleCodes.BranchManager, "Branch Manager", "Branch-scoped operations and approvals", true,
                [PermissionCodes.TenantSettingsRead, PermissionCodes.BranchesRead, PermissionCodes.TenantEntitlementsRead, PermissionCodes.UsersRead, PermissionCodes.InvitationsManage, PermissionCodes.AdmissionsManage, PermissionCodes.StudentsRead, PermissionCodes.StudentsWrite, PermissionCodes.HrRead, PermissionCodes.HrLeaveApprove, PermissionCodes.AttendanceApprove, PermissionCodes.FinanceRead, PermissionCodes.AcademicsRead, PermissionCodes.AcademicsManage, PermissionCodes.ExamsRead, PermissionCodes.CampusLibraryManage, PermissionCodes.CampusTransportManage, PermissionCodes.CampusHostelsManage, PermissionCodes.CampusInventoryRead, PermissionCodes.CampusInventoryManage, PermissionCodes.CampusVisitorsManage, PermissionCodes.CampusGatepassRequest, PermissionCodes.CampusGatepassApprove, PermissionCodes.CommsNoticesPublish, PermissionCodes.ReportsRead, PermissionCodes.ReportsExport, PermissionCodes.StorageUpload, PermissionCodes.StorageRead]),
            (RoleCodes.Accountant, "Accountant", "Fee collections, invoices, accounting, and finance records", true,
                [PermissionCodes.BranchesRead, PermissionCodes.TenantEntitlementsRead, PermissionCodes.FinanceRead, PermissionCodes.FinanceCollect, PermissionCodes.FinanceAccountingManage, PermissionCodes.HrPayrollExecute, PermissionCodes.CampusInventoryRead, PermissionCodes.ReportsRead, PermissionCodes.ReportsExport, PermissionCodes.StorageUpload, PermissionCodes.StorageRead, PermissionCodes.SubscriptionRead]),
            (RoleCodes.HrManager, "HR Manager", "Employees, leaves, shifts, and payroll preparation", true,
                [PermissionCodes.BranchesRead, PermissionCodes.TenantEntitlementsRead, PermissionCodes.HrRead, PermissionCodes.HrWrite, PermissionCodes.HrLeaveApprove, PermissionCodes.HrPayrollPrepare, PermissionCodes.ReportsRead, PermissionCodes.StorageUpload, PermissionCodes.StorageRead]),
            (RoleCodes.Teacher, "Teacher / Faculty", "Assigned class/batch teaching, attendance, LMS, and marks entry", false,
                [PermissionCodes.BranchesRead, PermissionCodes.TenantEntitlementsRead, PermissionCodes.AcademicsRead, PermissionCodes.StudentsRead, PermissionCodes.AttendanceMark, PermissionCodes.ExamsRead, PermissionCodes.ExamsMarksWrite, PermissionCodes.LmsManage, PermissionCodes.CommsNoticesPublish, PermissionCodes.StorageUpload, PermissionCodes.StorageRead]),
            (RoleCodes.Receptionist, "Receptionist / Counsellor", "Enquiries, follow-ups, admissions, visitors, and gate pass requests", false,
                [PermissionCodes.BranchesRead, PermissionCodes.TenantEntitlementsRead, PermissionCodes.AdmissionsManage, PermissionCodes.StudentsRead, PermissionCodes.CampusVisitorsManage, PermissionCodes.CampusGatepassRequest, PermissionCodes.StorageUpload, PermissionCodes.StorageRead]),
            (RoleCodes.Parent, "Parent / Guardian", "Linked children only", false,
                [PermissionCodes.PortalChildRead, PermissionCodes.TenantEntitlementsRead, PermissionCodes.AcademicsRead, PermissionCodes.ExamsRead, PermissionCodes.StorageRead]),
            (RoleCodes.Student, "Student", "Own records only", false,
                [PermissionCodes.PortalSelfRead, PermissionCodes.TenantEntitlementsRead, PermissionCodes.AcademicsRead, PermissionCodes.ExamsRead, PermissionCodes.StorageRead])
        };

        var systemRoles = await db.Roles
            .Include(r => r.RolePermissions)
            .Where(r => r.TenantId == null && r.IsSystem)
            .ToDictionaryAsync(r => r.Code, StringComparer.Ordinal, cancellationToken);

        foreach (var (code, name, description, isPrivileged, perms) in roleSpecs)
        {
            if (!systemRoles.TryGetValue(code, out var role))
            {
                role = new Role
                {
                    TenantId = null,
                    Code = code,
                    Name = name,
                    Description = description,
                    IsSystem = true,
                    IsPrivileged = isPrivileged,
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now
                };
                db.Roles.Add(role);
                await db.SaveChangesAsync(cancellationToken);
                systemRoles[code] = role;
            }

            else if (RoleCodes.IsPlatformRole(code))
            {
                role.Name = name;
                role.Description = description;
                role.IsPrivileged = isPrivileged;
                role.UpdatedAtUtc = now;
            }

            var desiredPermIds = perms.Select(p => permissionsByCode[p].Id).ToHashSet();
            var existingPermIds = role.RolePermissions.Select(rp => rp.PermissionId).ToHashSet();
            foreach (Guid permId in desiredPermIds)
            {
                if (!existingPermIds.Contains(permId))
                {
                    db.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionId = permId });
                }
            }

            // Reconcile stale grants on the 8 global platform roles so least-privilege removals take effect immediately.
            if (RoleCodes.IsPlatformRole(code))
            {
                foreach (var stale in role.RolePermissions.Where(rp => !desiredPermIds.Contains(rp.PermissionId)).ToList())
                {
                    db.RolePermissions.Remove(stale);
                }
            }
        }

            await db.SaveChangesAsync(cancellationToken);

            // Clean up obsolete unused global platform role templates from the earlier 7-role layout.
            await db.Database.ExecuteSqlRawAsync("""
                DELETE FROM public.role_permissions rp
                 USING public.roles r
                 WHERE rp.role_id = r.id
                   AND r.tenant_id IS NULL
                   AND r.is_system = true
                   AND r.code IN ('PlatformOperationsManager', 'PlatformBillingManager', 'PlatformSupportAgent', 'PlatformSecurityManager', 'PlatformAuditor')
                   AND NOT EXISTS (SELECT 1 FROM public.user_roles ur WHERE ur.role_id = r.id);

                DELETE FROM public.roles r
                 WHERE r.tenant_id IS NULL
                   AND r.is_system = true
                   AND r.code IN ('PlatformOperationsManager', 'PlatformBillingManager', 'PlatformSupportAgent', 'PlatformSecurityManager', 'PlatformAuditor')
                   AND NOT EXISTS (SELECT 1 FROM public.user_roles ur WHERE ur.role_id = r.id);
                """, cancellationToken);

            await tx.CommitAsync(cancellationToken);
        });
    }
}
