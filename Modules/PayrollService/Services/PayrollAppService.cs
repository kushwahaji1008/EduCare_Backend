using EduCore.BuildingBlocks.Abstractions.Security;

using EduCore.BuildingBlocks.Domain.Abstractions;

using EduCore.BuildingBlocks.Security;

using EduCore.Modules.Payroll.Contracts;

using EduCore.Modules.Payroll.Domain;

using EduCore.Modules.Payroll.Persistence;

using Microsoft.AspNetCore.Http;

using Microsoft.EntityFrameworkCore;

using EduCore.BuildingBlocks.Application.Results;
using EduCore.BuildingBlocks.Common.Pdf;
using EduCore.Modules.Payroll.Models;



namespace EduCore.Modules.Payroll.Services;



public sealed class PayrollAppService(IAuthorizationPolicyContext authz, PayrollDbContext db, IClock clock, IAuditEventRecorder audit)

{


    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckAuthenticated(IAuthorizationPolicyContext ctx, bool allowDuringMfaSetup = false)
    {
        var session = ctx.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired && !allowDuringMfaSetup) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA enrollment required", "Your role requires MFA enrollment before accessing this resource.")); }
        return (session, null);
    }

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckPermission(IAuthorizationPolicyContext ctx, string permissionCode, bool requireTenantScope = false, bool requirePlatformScope = false)
    {
        var (session, err) = CheckAuthenticated(ctx);
        if (err is not null || session is null) { return (null, err); }
        if (requirePlatformScope && !session.IsPlatformMode) { return (null, ServiceOutcome.Fail(403, "PLATFORM_SCOPE_REQUIRED", "Platform scope required", "Switch to Platform Control Plane context to perform this action.")); }
        if (requireTenantScope && !session.ActiveTenantId.HasValue) { return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant scope required", "Select an active institution tenant to perform this action.")); }
        if (!ctx.HasPermission(permissionCode)) { return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'.")); }
        return (session, null);
    }


    public async Task<ServiceOutcome> ListComponentsAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollPrepare, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.SalaryComponents.AsNoTracking().OrderBy(c => c.Code).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateComponentAsync(CreateSalaryComponentRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollPrepare, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        if (req.DefaultAmount < 0m) { return ServiceOutcome.Fail( 400, "INVALID_AMOUNT", "Invalid amount", "Component default amount cannot be negative."); }
        var comp = new SalaryComponent
        {
            TenantId = session.ActiveTenantId!.Value,
            Code = req.Code.Trim().ToUpperInvariant(),
            Name = req.Name.Trim(),
            ComponentType = req.ComponentType.Trim(),
            DefaultAmount = decimal.Round(req.DefaultAmount, 4)
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.SalaryComponents.Add(comp);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/payroll/components", comp);
    }



    public async Task<ServiceOutcome> ListPayrollRunsAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollPrepare, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.PayrollRuns.AsNoTracking().Include(r => r.Items).OrderByDescending(r => r.Year).ThenByDescending(r => r.Month).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> GetPayrollRunAsync(Guid runId, CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollPrepare, requireTenantScope: true);
        if (authErr is not null)
        {
            var (_, apprErr) = CheckPermission(authz, PermissionCodes.HrPayrollApprove, requireTenantScope: true);
            if (apprErr is not null) { return apprErr; }
        }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var run = await db.PayrollRuns.AsNoTracking().Include(r => r.Items).FirstOrDefaultAsync(r => r.Id == runId, ct);
        return run is null
            ? ServiceOutcome.Fail(404, "PAYROLL_RUN_NOT_FOUND", "Not found", "Payroll run not found.")
            : ServiceOutcome.Ok(run);
    }

    public async Task<ServiceOutcome> GetPayslipPdfAsync(Guid itemId, CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollPrepare, requireTenantScope: true);
        if (authErr is not null)
        {
            var (_, apprErr) = CheckPermission(authz, PermissionCodes.HrPayrollApprove, requireTenantScope: true);
            if (apprErr is not null) { return apprErr; }
        }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var item = await db.PayrollItems.AsNoTracking().FirstOrDefaultAsync(i => i.Id == itemId, ct);
        if (item is null) { return ServiceOutcome.Fail(404, "PAYSLIP_NOT_FOUND", "Not found", "Payslip record not found."); }
        var run = await db.PayrollRuns.AsNoTracking().FirstAsync(r => r.Id == item.PayrollRunId, ct);
        var lines = new List<string>
        {
            $"Payslip Ref: {item.PayslipReference}",
            $"Period: {run.Year}-{run.Month:D2}",
            $"Employee ID: {item.EmployeeId:D}",
            $"Gross Earnings: {run.Currency} {item.GrossEarnings:F2}",
            $"Total Deductions: {run.Currency} {item.TotalDeductions:F2}",
            $"Net Payable: {run.Currency} {item.NetPayable:F2}",
            $"Run Status: {run.Status}"
        };
        byte[] pdf = SimplePdfBuilder.BuildSinglePageTextPdf("EduCore Employee Payslip", lines);
        return ServiceOutcome.File(pdf, "application/pdf", $"payslip-{item.PayslipReference}.pdf");
    }



    public async Task<ServiceOutcome> PreparePayrollRunAsync(PreparePayrollRunRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollPrepare, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        if (req.Items.Count == 0 || req.Items.Any(i => i.GrossEarnings < 0m || i.TotalDeductions < 0m || i.GrossEarnings < i.TotalDeductions))
        {
            return ServiceOutcome.Fail( 400, "INVALID_PAYROLL_ITEMS", "Invalid payroll", "Payroll run requires non-empty items with non-negative earnings, deductions, and net payable.");
        }
        Guid tenantId = session.ActiveTenantId!.Value;
        var run = new PayrollRun
        {
            TenantId = tenantId, Year = req.Year, Month = Math.Clamp(req.Month, 1, 12),
            Currency = req.Currency.Trim().ToUpperInvariant(), Status = PayrollRunStatus.Prepared,
            PreparedByUserId = session.UserId, CreatedAtUtc = clock.UtcNow
        };
        foreach (var item in req.Items)
        {
            decimal net = decimal.Round(item.GrossEarnings - item.TotalDeductions, 4);
            run.Items.Add(new PayrollItem { TenantId = tenantId, PayrollRunId = run.Id, EmployeeId = item.EmployeeId, GrossEarnings = item.GrossEarnings, TotalDeductions = item.TotalDeductions, NetPayable = net, PayslipReference = $"PS-{req.Year}{req.Month:D2}-{Guid.CreateVersion7().ToString("N")[..5].ToUpperInvariant()}" });
        }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.PayrollRuns.Add(run);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/payroll/runs", run);
    }



    public async Task<ServiceOutcome> ApprovePayrollRunAsync(Guid runId, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollApprove, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        if (!authz.HasRecentStepUp(TimeSpan.FromMinutes(10))) { return ServiceOutcome.Fail( 403, "STEP_UP_REQUIRED", "Step-up required", "Step-up auth is required to approve payroll."); }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var run = await db.PayrollRuns.FirstOrDefaultAsync(r => r.Id == runId, ct);
        if (run is null) { return ServiceOutcome.Fail( 404, "PAYROLL_NOT_FOUND", "Not found", "Payroll run not found."); }
        if (run.Status != PayrollRunStatus.Prepared) { return ServiceOutcome.Fail( 409, "PAYROLL_NOT_PREPARED", "Invalid state", "Only prepared payroll runs can be approved."); }
        if (run.PreparedByUserId == session.UserId) { return ServiceOutcome.Fail( 403, "SELF_APPROVAL_DENIED", "Separation of duties", "Payroll preparer cannot approve the same payroll run (FR-PAYR-002)."); }
        run.Status = PayrollRunStatus.Approved;
        run.ApprovedByUserId = session.UserId;
        run.ApprovedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await audit.RecordAsync(session.ActiveTenantId, null, session.UserId, "user", "payroll.approved", "payroll_run", runId.ToString("D"), "succeeded", null, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(run);
    }



    public async Task<ServiceOutcome> ExecutePayrollRunAsync(Guid runId, ExecutePayrollRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollExecute, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var run = await db.PayrollRuns.FirstOrDefaultAsync(r => r.Id == runId, ct);
        if (run is null || run.Status != PayrollRunStatus.Approved) { return ServiceOutcome.Fail( 409, "PAYROLL_NOT_APPROVED", "Approval required", "Only approved payroll runs may be executed."); }
        run.Status = PayrollRunStatus.Executed;
        run.ExecutedByUserId = session.UserId;
        run.PaymentReference = req.PaymentReference.Trim();
        run.ExecutedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(run);
    }



}

