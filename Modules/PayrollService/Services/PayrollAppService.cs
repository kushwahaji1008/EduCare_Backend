using System.Globalization;
using System.Text;
using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Ports;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Application.Storage;
using EduCare.BuildingBlocks.Common.Pdf;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Payroll.Contracts;
using EduCare.Modules.Payroll.Domain;
using EduCare.Modules.Payroll.Models;
using EduCare.Modules.Payroll.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace EduCare.Modules.Payroll.Services;

public sealed class PayrollAppService(
    IAuthorizationPolicyContext authz,
    PayrollDbContext db,
    IClock clock,
    IAuditEventRecorder audit,
    PayrollCacheHelper cache,
    IEmployeeDirectoryPort employeePort,
    IEmployeeAvailabilityPort availabilityPort,
    IEmployeeAttendanceSummaryPort attendancePort,
    IEmployeeBankExportPort bankPort,
    IServiceProvider serviceProvider)
{
    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckAuthenticated(IAuthorizationPolicyContext ctx)
    {
        var session = ctx.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA required", "Enroll MFA before accessing payroll.")); }
        if (!session.ActiveTenantId.HasValue) { return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active tenant.")); }
        return (session, null);
    }

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckPermission(IAuthorizationPolicyContext ctx, string permissionCode)
    {
        var (session, err) = CheckAuthenticated(ctx);
        if (err is not null || session is null) { return (null, err); }
        if (!ctx.HasPermission(permissionCode)) { return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'.")); }
        return (session, null);
    }

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    private static void RecomputeRunTotals(PayrollRun run)
    {
        run.TotalGross = decimal.Round(run.Items.Sum(i => i.GrossEarnings), 2);
        run.TotalDeductions = decimal.Round(run.Items.Sum(i => i.TotalDeductions), 2);
        run.TotalEmployerContributions = decimal.Round(run.Items.Sum(i => i.EmployerContributions), 2);
        run.TotalNetPay = decimal.Round(run.Items.Where(i => !i.IsPaymentOnHold).Sum(i => i.NetPayable), 2);
    }

    // ─── DASHBOARD & RUNS ───────────────────────────────────────────────────

    public async Task<ServiceOutcome> GetDashboardAsync(CancellationToken ct)
    {
        var (_, err) = CheckAuthenticated(authz);
        if (err is not null) { return err; }
        bool isPayrollUser = authz.HasPermission(PermissionCodes.HrPayrollPrepare) || authz.HasPermission(PermissionCodes.HrPayrollApprove) || authz.HasPermission(PermissionCodes.HrPayrollExecute);
        if (!isPayrollUser) { return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Payroll dashboard requires payroll permission."); }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var runs = await db.PayrollRuns.AsNoTracking().Include(r => r.Items).OrderByDescending(r => r.Year).ThenByDescending(r => r.Month).Take(12).ToListAsync(ct);
        int activeStatutoryCount = await db.StatutoryRuleConfigs.AsNoTracking().CountAsync(r => r.IsActive, ct);
        var latest = runs.FirstOrDefault(r => r.Status != PayrollRunStatus.Rejected);

        return ServiceOutcome.Ok(new
        {
            latestPeriod = latest is null ? null : $"{latest.Year}-{latest.Month:D2}",
            totalEmployeesInLatest = latest?.Items.Count ?? 0,
            totalGross = latest?.TotalGross ?? 0m,
            totalDeductions = latest?.TotalDeductions ?? 0m,
            totalNetPay = latest?.TotalNetPay ?? 0m,
            pendingApprovals = runs.Count(r => r.Status == PayrollRunStatus.PendingApproval),
            executedRuns = runs.Count(r => r.Status == PayrollRunStatus.Executed),
            activeStatutoryRules = activeStatutoryCount,
            statutoryConfigurationWarning = activeStatutoryCount == 0
                ? "No statutory rules (PF/ESI/PT/TDS) configured for this tenant. Configure rules before assuming statutory compliance."
                : null,
            trend = runs.Where(r => r.Status != PayrollRunStatus.Rejected).OrderBy(r => r.Year).ThenBy(r => r.Month)
                .Select(r => new { period = $"{r.Year}-{r.Month:D2}", r.TotalGross, r.TotalNetPay, status = r.Status.ToString() })
        });
    }

    public async Task<ServiceOutcome> ListPayrollRunsAsync(CancellationToken ct)
    {
        var (_, err) = CheckAuthenticated(authz);
        if (err is not null) { return err; }
        if (!authz.HasPermission(PermissionCodes.HrPayrollPrepare) && !authz.HasPermission(PermissionCodes.HrPayrollApprove) && !authz.HasPermission(PermissionCodes.HrPayrollExecute))
        {
            return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Missing payroll view permission.");
        }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var runs = await db.PayrollRuns.AsNoTracking().Include(r => r.Items)
            .OrderByDescending(r => r.Year).ThenByDescending(r => r.Month).Take(50).ToListAsync(ct);
        return ServiceOutcome.Ok(runs);
    }

    public async Task<ServiceOutcome> GetPayrollRunAsync(Guid runId, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        if (!authz.HasPermission(PermissionCodes.HrPayrollPrepare) && !authz.HasPermission(PermissionCodes.HrPayrollApprove) && !authz.HasPermission(PermissionCodes.HrPayrollExecute))
        {
            return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Missing payroll view permission.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var run = await db.PayrollRuns.AsNoTracking().Include(r => r.Items).FirstOrDefaultAsync(r => r.Id == runId, ct);
        return run is null ? ServiceOutcome.Fail(404, "PAYROLL_RUN_NOT_FOUND", "Not found", "Payroll run not found.") : ServiceOutcome.Ok(run);
    }

    public async Task<ServiceOutcome> PreparePayrollRunAsync(PreparePayrollRunRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollPrepare);
        if (authErr is not null || session is null) { return authErr!; }
        int month = Math.Clamp(req.Month, 1, 12);
        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        bool activeExists = await db.PayrollRuns.AsNoTracking().AnyAsync(
            r => r.TenantId == tenantId && r.BranchId == req.BranchId && r.Year == req.Year && r.Month == month && r.Status != PayrollRunStatus.Rejected, ct);
        if (activeExists)
        {
            return ServiceOutcome.Fail(409, "PAYROLL_RUN_EXISTS", "Duplicate payroll run", $"An active payroll run already exists for {req.Year}-{month:D2}.");
        }

        var run = new PayrollRun
        {
            TenantId = tenantId,
            BranchId = req.BranchId,
            RunCode = $"PR-{req.Year}{month:D2}-{Guid.CreateVersion7().ToString("N")[..5].ToUpperInvariant()}",
            Year = req.Year,
            Month = month,
            Currency = req.Currency.Trim().ToUpperInvariant(),
            MonthlyDivisor = req.MonthlyDivisor,
            OvertimeHourlyRate = Math.Max(0m, req.OvertimeHourlyRate),
            Status = PayrollRunStatus.Calculated,
            PreparedByUserId = session.UserId,
            CreatedAtUtc = now
        };

        if (req.Items is { Count: > 0 })
        {
            if (req.Items.Any(i => i.GrossEarnings < 0m || i.TotalDeductions < 0m || i.GrossEarnings < i.TotalDeductions))
            {
                return ServiceOutcome.Fail(400, "INVALID_PAYROLL_ITEMS", "Invalid items", "Items require non-negative earnings, deductions, and net payable.");
            }
            int daysInMonth = DateTime.DaysInMonth(req.Year, month);
            foreach (var input in req.Items)
            {
                var emp = await employeePort.GetEmployeeByIdAsync(tenantId, input.EmployeeId, ct);
                run.Items.Add(new PayrollItem
                {
                    TenantId = tenantId, PayrollRunId = run.Id, EmployeeId = input.EmployeeId,
                    EmployeeCode = emp?.EmployeeCode ?? input.EmployeeId.ToString("N")[..6].ToUpperInvariant(),
                    EmployeeName = emp?.FullName ?? "Employee",
                    DepartmentName = emp?.DepartmentName, DesignationName = emp?.DesignationName,
                    PayableDays = daysInMonth, GrossEarnings = decimal.Round(input.GrossEarnings, 2),
                    TotalDeductions = decimal.Round(input.TotalDeductions, 2),
                    NetPayable = decimal.Round(input.GrossEarnings - input.TotalDeductions, 2),
                    PayslipReference = $"PS-{req.Year}{month:D2}-{Guid.CreateVersion7().ToString("N")[..5].ToUpperInvariant()}"
                });
            }
        }
        else
        {
            // Automated calculation from HR directory + Attendance summaries + effective Salary Assignments + Statutory Rules
            var employees = await employeePort.ListActiveEmployeesAsync(tenantId, req.BranchId, false, ct);
            var periodStart = new DateOnly(req.Year, month, 1);
            int daysInMonth = DateTime.DaysInMonth(req.Year, month);
            var periodEnd = new DateOnly(req.Year, month, daysInMonth);

            var assignments = await db.EmployeeSalaryAssignments.AsNoTracking()
                .Where(a => a.EffectiveFrom <= periodEnd && (a.EffectiveTo == null || a.EffectiveTo >= periodStart))
                .ToListAsync(ct);
            var structures = await db.SalaryStructures.AsNoTracking().Include(s => s.Items).ToDictionaryAsync(s => s.Id, ct);
            var components = await db.SalaryComponents.AsNoTracking().ToDictionaryAsync(c => c.Id, ct);
            var statutoryRules = (await db.StatutoryRuleConfigs.AsNoTracking()
                .Where(r => r.IsActive && r.EffectiveFrom <= periodEnd && (r.EffectiveTo == null || r.EffectiveTo >= periodStart))
                .ToListAsync(ct))
                .Select(r => new StatutoryRuleInput(r.Code, r.Name, r.ContributionSide, r.RatePercent, r.WageCeiling, r.ThresholdAmount, r.MaxContribution))
                .ToList();

            foreach (var emp in employees)
            {
                var assignment = assignments.Where(a => a.EmployeeId == emp.EmployeeId).OrderByDescending(a => a.EffectiveFrom).FirstOrDefault();
                if (assignment is null || !structures.TryGetValue(assignment.SalaryStructureId, out var structure))
                {
                    continue;
                }

                var att = await attendancePort.GetMonthlySummaryAsync(tenantId, emp.EmployeeId, req.Year, month, ct);
                var calcInputs = structure.Items.OrderBy(i => i.SortOrder)
                    .Where(i => components.ContainsKey(i.SalaryComponentId))
                    .Select(i =>
                    {
                        var c = components[i.SalaryComponentId];
                        var cType = string.Equals(c.ComponentType, "Deduction", StringComparison.OrdinalIgnoreCase)
                            ? SalaryComponentType.Deduction : SalaryComponentType.Earning;
                        return new CalculationLineInput(c.Id, c.Code, c.Name, cType, c.CalculationType, i.Value, i.FormulaExpression ?? c.FormulaExpression, c.IsTaxable, c.EligibleForLop);
                    }).ToList();

                var calc = PayrollDomainRules.CalculateEmployeePayroll(
                    calcInputs, daysInMonth, att.LopDays, att.ApprovedOvertimeHours, req.OvertimeHourlyRate, 0m, 0m, statutoryRules, req.MonthlyDivisor);

                run.Items.Add(new PayrollItem
                {
                    TenantId = tenantId, PayrollRunId = run.Id, EmployeeId = emp.EmployeeId,
                    EmployeeCode = emp.EmployeeCode, EmployeeName = emp.FullName,
                    DepartmentName = emp.DepartmentName, DesignationName = emp.DesignationName,
                    PayableDays = calc.PayableDays, LopDays = calc.LopDays, OvertimeHours = att.ApprovedOvertimeHours,
                    GrossEarnings = calc.TotalEarnings, TotalDeductions = calc.TotalDeductions,
                    EmployerContributions = calc.EmployerContributions, NetPayable = calc.NetPayable,
                    SnapshotJson = JsonSerializer.Serialize(calc),
                    PayslipReference = $"PS-{req.Year}{month:D2}-{Guid.CreateVersion7().ToString("N")[..5].ToUpperInvariant()}"
                });
            }
            if (run.Items.Count == 0)
            {
                return ServiceOutcome.Fail(400, "NO_ASSIGNED_EMPLOYEES", "No eligible employees", "No active employees have an effective salary assignment for this period. Assign salaries first or pass explicit items.");
            }
        }

        RecomputeRunTotals(run);
        db.PayrollRuns.Add(run);
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            await tx.RollbackAsync(ct);
            return ServiceOutcome.Fail(409, "PAYROLL_RUN_EXISTS", "Duplicate payroll run", $"An active payroll run already exists for {req.Year}-{month:D2}.");
        }

        await audit.RecordAsync(tenantId, req.BranchId, session.UserId, "user", "payroll.prepared", "payroll_run", run.Id.ToString("D"), "succeeded", run.RunCode, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/payroll/runs/{run.Id}", run);
    }

    public async Task<ServiceOutcome> AdjustPayrollItemAsync(Guid runId, Guid itemId, AdjustPayrollItemRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollPrepare);
        if (authErr is not null || session is null) { return authErr!; }
        if (string.IsNullOrWhiteSpace(req.Reason)) { return ServiceOutcome.Fail(400, "REASON_REQUIRED", "Reason required", "Provide an adjustment reason."); }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var run = await db.PayrollRuns.Include(r => r.Items).FirstOrDefaultAsync(r => r.Id == runId, ct);
        if (run is null) { return ServiceOutcome.Fail(404, "PAYROLL_RUN_NOT_FOUND", "Not found", "Payroll run not found."); }
        if (!PayrollDomainRules.CanModifyRun(run.Status))
        {
            return ServiceOutcome.Fail(409, "PAYROLL_RUN_LOCKED", "Run locked", "Adjustments are not allowed once submitted, approved, or executed.");
        }

        var item = run.Items.FirstOrDefault(i => i.Id == itemId);
        if (item is null) { return ServiceOutcome.Fail(404, "PAYROLL_ITEM_NOT_FOUND", "Not found", "Payroll line item not found."); }

        string adjType = req.AdjustmentType.Trim();
        if (adjType.Equals("Hold", StringComparison.OrdinalIgnoreCase))
        {
            item.IsPaymentOnHold = true;
            item.HoldReason = req.Reason.Trim();
        }
        else if (adjType.Equals("Unhold", StringComparison.OrdinalIgnoreCase))
        {
            item.IsPaymentOnHold = false;
            item.HoldReason = null;
        }
        else if (adjType.Equals("Fine", StringComparison.OrdinalIgnoreCase) || adjType.Equals("Deduction", StringComparison.OrdinalIgnoreCase))
        {
            item.AdjustmentDeductions += Math.Abs(decimal.Round(req.Amount, 2));
            item.TotalDeductions += Math.Abs(decimal.Round(req.Amount, 2));
            item.NetPayable = Math.Max(0m, decimal.Round(item.GrossEarnings - item.TotalDeductions, 2));
        }
        else
        {
            item.AdjustmentEarnings += Math.Abs(decimal.Round(req.Amount, 2));
            item.GrossEarnings += Math.Abs(decimal.Round(req.Amount, 2));
            item.NetPayable = Math.Max(0m, decimal.Round(item.GrossEarnings - item.TotalDeductions, 2));
        }

        db.PayrollRunAdjustments.Add(new PayrollRunAdjustment
        {
            TenantId = tenantId, PayrollRunId = runId, PayrollItemId = itemId,
            AdjustmentType = adjType, Amount = decimal.Round(req.Amount, 2),
            Reason = req.Reason.Trim(), CreatedByUserId = session.UserId, CreatedAtUtc = clock.UtcNow
        });
        RecomputeRunTotals(run);
        run.UpdatedAtUtc = clock.UtcNow;

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await cache.InvalidateRunAsync(tenantId, runId, ct);

        await audit.RecordAsync(tenantId, run.BranchId, session.UserId, "user", "payroll.item_adjusted", "payroll_item", itemId.ToString("D"), "succeeded", adjType, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(new { item, run.TotalGross, run.TotalDeductions, run.TotalNetPay });
    }

    public async Task<ServiceOutcome> SubmitPayrollRunAsync(Guid runId, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollPrepare);
        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var run = await db.PayrollRuns.FirstOrDefaultAsync(r => r.Id == runId, ct);
        if (run is null) { return ServiceOutcome.Fail(404, "PAYROLL_RUN_NOT_FOUND", "Not found", "Payroll run not found."); }
        if (!PayrollDomainRules.CanSubmitRun(run.Status)) { return ServiceOutcome.Fail(409, "PAYROLL_RUN_LOCKED", "Invalid state", "Only calculated payroll runs can be submitted for approval."); }

        run.Status = PayrollRunStatus.PendingApproval;
        run.SubmittedAtUtc = clock.UtcNow;
        run.UpdatedAtUtc = run.SubmittedAtUtc;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await cache.InvalidateRunAsync(tenantId, runId, ct);

        await audit.RecordAsync(tenantId, run.BranchId, session.UserId, "user", "payroll.submitted", "payroll_run", runId.ToString("D"), "succeeded", run.RunCode, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(run);
    }

    public async Task<ServiceOutcome> ApprovePayrollRunAsync(Guid runId, string? remarks, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollApprove);
        if (authErr is not null || session is null) { return authErr!; }
        if (!authz.HasRecentStepUp(TimeSpan.FromMinutes(10)))
        {
            return ServiceOutcome.Fail(403, "STEP_UP_REQUIRED", "Step-up required", "Step-up authentication is required to approve payroll.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var run = await db.PayrollRuns.FirstOrDefaultAsync(r => r.Id == runId, ct);
        if (run is null) { return ServiceOutcome.Fail(404, "PAYROLL_RUN_NOT_FOUND", "Not found", "Payroll run not found."); }
        if (!PayrollDomainRules.CanApproveOrRejectRun(run.Status))
        {
            return ServiceOutcome.Fail(409, "PAYROLL_RUN_LOCKED", "Invalid state", "Only runs pending approval can be approved.");
        }
        if (PayrollDomainRules.IsMakerCheckerViolation(run.PreparedByUserId, session.UserId))
        {
            return ServiceOutcome.Fail(403, "MAKER_CHECKER_VIOLATION", "Separation of duties", "The user who prepared a payroll run cannot approve it.");
        }

        run.Status = PayrollRunStatus.Approved;
        run.ApprovedByUserId = session.UserId;
        run.DecisionNotes = remarks?.Trim();
        run.ApprovedAtUtc = clock.UtcNow;
        run.UpdatedAtUtc = run.ApprovedAtUtc;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await cache.InvalidateRunAsync(tenantId, runId, ct);

        await audit.RecordAsync(tenantId, run.BranchId, session.UserId, "user", "payroll.approved", "payroll_run", runId.ToString("D"), "succeeded", run.RunCode, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(run);
    }

    public async Task<ServiceOutcome> RejectPayrollRunAsync(Guid runId, string? remarks, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollApprove);
        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var run = await db.PayrollRuns.FirstOrDefaultAsync(r => r.Id == runId, ct);
        if (run is null) { return ServiceOutcome.Fail(404, "PAYROLL_RUN_NOT_FOUND", "Not found", "Payroll run not found."); }
        if (!PayrollDomainRules.CanApproveOrRejectRun(run.Status))
        {
            return ServiceOutcome.Fail(409, "PAYROLL_RUN_LOCKED", "Invalid state", "Only runs pending approval can be rejected.");
        }

        run.Status = PayrollRunStatus.Rejected;
        run.ApprovedByUserId = session.UserId;
        run.DecisionNotes = remarks?.Trim();
        run.ApprovedAtUtc = clock.UtcNow;
        run.UpdatedAtUtc = run.ApprovedAtUtc;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await cache.InvalidateRunAsync(tenantId, runId, ct);

        await audit.RecordAsync(tenantId, run.BranchId, session.UserId, "user", "payroll.rejected", "payroll_run", runId.ToString("D"), "succeeded", run.RunCode, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(run);
    }

    public async Task<ServiceOutcome> ExecutePayrollRunAsync(Guid runId, ExecutePayrollRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollExecute);
        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var run = await db.PayrollRuns.Include(r => r.Items).FirstOrDefaultAsync(r => r.Id == runId, ct);
        if (run is null) { return ServiceOutcome.Fail(404, "PAYROLL_RUN_NOT_FOUND", "Not found", "Payroll run not found."); }

        if (run.Status == PayrollRunStatus.Executed)
        {
            return ServiceOutcome.Ok(new { idempotentReplay = true, run });
        }
        if (!PayrollDomainRules.CanExecuteRun(run.Status))
        {
            return ServiceOutcome.Fail(409, "APPROVAL_REQUIRED", "Approval required", "Only approved payroll runs may be executed.");
        }

        var bankMap = await bankPort.GetBankDetailsForEmployeesAsync(tenantId, run.Items.Select(i => i.EmployeeId).ToList(), includeDecryptedNumbers: false, ct);
        var objectStorage = serviceProvider.GetService<IObjectStorageService>();
        DateTimeOffset now = clock.UtcNow;

        foreach (var item in run.Items)
        {
            if (bankMap.TryGetValue(item.EmployeeId, out var bank))
            {
                item.BankAccountLast4 = bank.BankAccountLast4;
            }
            if (objectStorage is not null && string.IsNullOrWhiteSpace(item.PayslipObjectKey))
            {
                try
                {
                    byte[] pdf = BuildPayslipPdfBytes(run, item);
                    using var ms = new MemoryStream(pdf);
                    var stored = await objectStorage.PutPrivateObjectAsync(tenantId, "payroll-payslips", ".pdf", ms, "application/pdf", ct);
                    item.PayslipObjectKey = stored.ObjectKey;
                }
                catch (Exception) { /* Best-effort S3 archival when storage credentials are absent */ }
            }
        }

        run.Status = PayrollRunStatus.Executed;
        run.ExecutedByUserId = session.UserId;
        run.PaymentReference = req.PaymentReference.Trim();
        run.ExecutedAtUtc = now;
        run.UpdatedAtUtc = now;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await cache.InvalidateRunAsync(tenantId, runId, ct);

        await audit.RecordAsync(tenantId, run.BranchId, session.UserId, "user", "payroll.executed", "payroll_run", runId.ToString("D"), "succeeded", run.PaymentReference, correlationId, null,
            outboxEventType: "PayrollExecutedIntegrationEvent",
            outboxPayloadJson: JsonSerializer.Serialize(new
            {
                eventId = Guid.CreateVersion7(),
                tenantId,
                payrollRunId = run.Id,
                run.BranchId,
                run.Year,
                run.Month,
                run.TotalGross,
                run.TotalDeductions,
                run.TotalEmployerContributions,
                run.TotalNetPay,
                run.PaymentReference,
                executedAtUtc = now
            }),
            cancellationToken: ct);
        return ServiceOutcome.Ok(new { idempotentReplay = false, run });
    }

    // ─── BANK EXPORT (STEP-UP + APPEND-ONLY LOG) ───────────────────────────

    public async Task<ServiceOutcome> ExportBankTransferCsvAsync(Guid runId, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollExecute);
        if (authErr is not null || session is null) { return authErr!; }
        if (!authz.HasRecentStepUp(TimeSpan.FromMinutes(10)))
        {
            return ServiceOutcome.Fail(403, "STEP_UP_REQUIRED", "Step-up required", "Step-up authentication is required to export bank transfer files.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var run = await db.PayrollRuns.AsNoTracking().Include(r => r.Items).FirstOrDefaultAsync(r => r.Id == runId, ct);
        if (run is null) { return ServiceOutcome.Fail(404, "PAYROLL_RUN_NOT_FOUND", "Not found", "Payroll run not found."); }
        if (run.Status != PayrollRunStatus.Executed)
        {
            return ServiceOutcome.Fail(409, "APPROVAL_REQUIRED", "Executed run required", "Bank transfer files may only be exported for executed payroll runs.");
        }

        var payableItems = run.Items.Where(i => !i.IsPaymentOnHold && i.NetPayable > 0m).ToList();
        var bankMap = await bankPort.GetBankDetailsForEmployeesAsync(tenantId, payableItems.Select(i => i.EmployeeId).ToList(), includeDecryptedNumbers: true, ct);

        var sb = new StringBuilder();
        sb.AppendLine("EmployeeCode,AccountHolderName,BankName,AccountNumber,IFSC,NetAmount,Currency,Reference");
        decimal totalPayout = 0m;
        int exported = 0;
        foreach (var item in payableItems)
        {
            if (!bankMap.TryGetValue(item.EmployeeId, out var bank) || string.IsNullOrWhiteSpace(bank.BankAccountNumber))
            {
                continue;
            }
            sb.AppendLine(string.Join(",",
                PayrollDomainRules.CsvEscape(item.EmployeeCode),
                PayrollDomainRules.CsvEscape(bank.AccountHolderName ?? item.EmployeeName),
                PayrollDomainRules.CsvEscape(bank.BankName),
                PayrollDomainRules.CsvEscape(bank.BankAccountNumber),
                PayrollDomainRules.CsvEscape(bank.IfscCode),
                item.NetPayable.ToString("0.00", CultureInfo.InvariantCulture),
                PayrollDomainRules.CsvEscape(run.Currency),
                PayrollDomainRules.CsvEscape(run.PaymentReference ?? run.RunCode)));
            totalPayout += item.NetPayable;
            exported++;
        }

        db.PayrollBankExportLogs.Add(new PayrollBankExportLog
        {
            TenantId = tenantId, PayrollRunId = runId, ExportedByUserId = session.UserId,
            EmployeeCount = exported, TotalPayout = totalPayout, Format = "NEFT_CSV",
            CorrelationId = correlationId, ExportedAtUtc = clock.UtcNow
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, run.BranchId, session.UserId, "user", "payroll.bank_export_downloaded", "payroll_run",
            runId.ToString("D"), "succeeded", $"{exported} employee(s)", correlationId, null, cancellationToken: ct);
        return ServiceOutcome.File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"neft-payout-{run.RunCode}.csv");
    }

    // ─── PAYSLIP SELF-SERVICE & PDF ─────────────────────────────────────────

    public async Task<ServiceOutcome> ListMyPayslipsAsync(CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        Guid? employeeId = await availabilityPort.FindLinkedEmployeeIdAsync(tenantId, session.UserId, ct);
        if (!employeeId.HasValue) { return ServiceOutcome.Ok(Array.Empty<object>()); }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var rows = await (
            from i in db.PayrollItems.AsNoTracking()
            join r in db.PayrollRuns.AsNoTracking() on i.PayrollRunId equals r.Id
            where i.EmployeeId == employeeId.Value && r.Status == PayrollRunStatus.Executed
            orderby r.Year descending, r.Month descending
            select new
            {
                i.Id, i.PayslipReference, r.RunCode, r.Year, r.Month, r.Currency,
                i.PayableDays, i.LopDays, i.GrossEarnings, i.TotalDeductions, i.NetPayable,
                i.IsPaymentOnHold, status = r.Status.ToString(), r.ExecutedAtUtc
            }).ToListAsync(ct);
        return ServiceOutcome.Ok(rows);
    }

    public async Task<ServiceOutcome> GetPayslipPdfAsync(Guid itemId, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var item = await db.PayrollItems.AsNoTracking().FirstOrDefaultAsync(i => i.Id == itemId, ct);
        if (item is null) { return ServiceOutcome.Fail(404, "PAYSLIP_NOT_FOUND", "Not found", "Payslip not found."); }

        bool isPayrollStaff = authz.HasPermission(PermissionCodes.HrPayrollPrepare) || authz.HasPermission(PermissionCodes.HrPayrollApprove) || authz.HasPermission(PermissionCodes.HrPayrollExecute);
        if (!isPayrollStaff)
        {
            Guid? ownEmpId = await availabilityPort.FindLinkedEmployeeIdAsync(tenantId, session.UserId, ct);
            if (!ownEmpId.HasValue || ownEmpId.Value != item.EmployeeId)
            {
                return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "You may only download your own payslip.");
            }
        }

        var run = await db.PayrollRuns.AsNoTracking().FirstAsync(r => r.Id == item.PayrollRunId, ct);
        byte[] pdf = BuildPayslipPdfBytes(run, item);
        return ServiceOutcome.File(pdf, "application/pdf", $"payslip-{item.PayslipReference}.pdf");
    }

    private static byte[] BuildPayslipPdfBytes(PayrollRun run, PayrollItem item)
    {
        var lines = new List<string>
        {
            $"Payslip Ref: {item.PayslipReference}",
            $"Run Code: {run.RunCode}   Period: {run.Year}-{run.Month:D2}",
            $"Employee: {item.EmployeeName} ({item.EmployeeCode})",
            $"Department: {item.DepartmentName ?? "N/A"}   Designation: {item.DesignationName ?? "N/A"}",
            $"Payable Days: {item.PayableDays:0.0}   LOP Days: {item.LopDays:0.0}   OT Hours: {item.OvertimeHours:0.0}",
            $"Gross Earnings: {run.Currency} {item.GrossEarnings:F2}",
            $"Total Deductions: {run.Currency} {item.TotalDeductions:F2}",
            $"Net Payable: {run.Currency} {item.NetPayable:F2}",
            $"Bank Account: {(string.IsNullOrWhiteSpace(item.BankAccountLast4) ? "N/A" : $"XXXX-XXXX-{item.BankAccountLast4}")}",
            $"Status: {(item.IsPaymentOnHold ? "ON HOLD" : run.Status.ToString())}"
        };
        return SimplePdfBuilder.BuildSinglePageTextPdf("EduCare Official Employee Payslip", lines);
    }
}
