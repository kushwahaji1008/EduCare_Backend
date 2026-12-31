using EduCare.BuildingBlocks.Abstractions.Ports;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Domain.Exceptions;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Payroll.Contracts;
using EduCare.Modules.Payroll.Domain;
using EduCare.Modules.Payroll.Models;
using EduCare.Modules.Payroll.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EduCare.Modules.Payroll.Services;

public sealed class PayrollConfigService(
    IAuthorizationPolicyContext authz,
    PayrollDbContext db,
    IAuditEventRecorder audit,
    IClock clock,
    IEmployeeDirectoryPort employeePort)
{
    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckPermission(
        IAuthorizationPolicyContext ctx, string permissionCode)
    {
        var session = ctx.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA required", "Enroll MFA before accessing payroll.")); }
        if (!session.ActiveTenantId.HasValue) { return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active tenant.")); }
        if (!ctx.HasPermission(permissionCode)) { return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'.")); }
        return (session, null);
    }

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    // ─── SALARY COMPONENTS ──────────────────────────────────────────────────

    public async Task<ServiceOutcome> ListComponentsAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollPrepare);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.SalaryComponents.AsNoTracking().OrderBy(c => c.Code).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateComponentAsync(CreateSalaryComponentRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollPrepare);
        if (authErr is not null || session is null) { return authErr!; }
        if (req.DefaultAmount < 0m) { return ServiceOutcome.Fail(400, "INVALID_AMOUNT", "Invalid amount", "Component default amount cannot be negative."); }
        if (req.CalculationType == SalaryCalculationType.Formula)
        {
            try
            {
                _ = SafeArithmeticEvaluator.Evaluate(req.FormulaExpression, new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
                { ["BASIC"] = 10000m, ["GROSS"] = 20000m, ["DAYS"] = 30m, ["LOP"] = 0m, ["OT"] = 0m });
            }
            catch (DomainException ex)
            {
                return ServiceOutcome.Fail(400, ex.ErrorCode, "Invalid formula", ex.Message);
            }
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        var comp = new SalaryComponent
        {
            TenantId = tenantId,
            Code = req.Code.Trim().ToUpperInvariant(),
            Name = req.Name.Trim(),
            ComponentType = req.ComponentType.Trim(),
            CalculationType = req.CalculationType,
            DefaultAmount = decimal.Round(req.DefaultAmount, 4),
            FormulaExpression = req.FormulaExpression?.Trim(),
            IsTaxable = req.IsTaxable,
            EligibleForLop = req.EligibleForLop,
            IsActive = true,
            CreatedAtUtc = clock.UtcNow
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.SalaryComponents.Add(comp);
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            await tx.RollbackAsync(ct);
            return ServiceOutcome.Fail(409, "DUPLICATE_COMPONENT", "Duplicate code", "A salary component with this code already exists.");
        }
        await audit.RecordAsync(tenantId, null, session.UserId, "user", "payroll.component_created", "salary_component", comp.Id.ToString("D"), "succeeded", comp.Code, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Created("/api/v1/payroll/components", comp);
    }

    public async Task<ServiceOutcome> UpdateComponentAsync(Guid id, UpdateSalaryComponentRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollPrepare);
        if (authErr is not null || session is null) { return authErr!; }
        if (req.DefaultAmount < 0m) { return ServiceOutcome.Fail(400, "INVALID_AMOUNT", "Invalid amount", "Amount cannot be negative."); }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var comp = await db.SalaryComponents.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (comp is null) { return ServiceOutcome.Fail(404, "COMPONENT_NOT_FOUND", "Not found", "Salary component not found."); }
        comp.Name = req.Name.Trim();
        comp.ComponentType = req.ComponentType.Trim();
        comp.CalculationType = req.CalculationType;
        comp.DefaultAmount = decimal.Round(req.DefaultAmount, 4);
        comp.FormulaExpression = req.FormulaExpression?.Trim();
        comp.IsTaxable = req.IsTaxable;
        comp.EligibleForLop = req.EligibleForLop;
        comp.IsActive = req.IsActive;
        comp.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(session.ActiveTenantId, null, session.UserId, "user", "payroll.component_updated", "salary_component", id.ToString("D"), "succeeded", comp.Code, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(comp);
    }

    // ─── SALARY STRUCTURES ──────────────────────────────────────────────────

    public async Task<ServiceOutcome> ListStructuresAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollPrepare);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var structs = await db.SalaryStructures.AsNoTracking().Include(s => s.Items).OrderBy(s => s.Code).ToListAsync(ct);
        var comps = await db.SalaryComponents.AsNoTracking().ToDictionaryAsync(c => c.Id, ct);

        return ServiceOutcome.Ok(structs.Select(s => new
        {
            s.Id, s.Code, s.Name, s.Description, s.Currency, s.IsActive,
            items = s.Items.OrderBy(i => i.SortOrder).Select(i => new
            {
                i.Id, i.SalaryComponentId,
                code = comps.TryGetValue(i.SalaryComponentId, out var c) ? c.Code : string.Empty,
                name = c?.Name ?? string.Empty,
                componentType = c?.ComponentType ?? "Earning",
                calculationType = c?.CalculationType.ToString() ?? "Fixed",
                i.Value, i.FormulaExpression, i.SortOrder
            })
        }));
    }

    public async Task<ServiceOutcome> CreateStructureAsync(CreateSalaryStructureRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollPrepare);
        if (authErr is not null || session is null) { return authErr!; }
        var validation = new CreateSalaryStructureValidator().Validate(req);
        if (!validation.IsValid)
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Invalid structure", string.Join(" ", validation.Errors.Select(e => e.ErrorMessage)));
        }
        if (req.Items.Select(i => i.SalaryComponentId).Distinct().Count() != req.Items.Count)
        {
            return ServiceOutcome.Fail(400, "DUPLICATE_STRUCTURE_COMPONENT", "Duplicate component", "A salary structure cannot repeat the same component.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        var structure = new SalaryStructure
        {
            TenantId = tenantId,
            Code = req.Code.Trim().ToUpperInvariant(),
            Name = req.Name.Trim(),
            Description = req.Description?.Trim(),
            Currency = req.Currency.Trim().ToUpperInvariant(),
            IsActive = true,
            CreatedAtUtc = clock.UtcNow
        };
        int idx = 0;
        foreach (var item in req.Items)
        {
            structure.Items.Add(new SalaryStructureItem
            {
                TenantId = tenantId, SalaryStructureId = structure.Id, SalaryComponentId = item.SalaryComponentId,
                Value = decimal.Round(item.Value, 4), FormulaExpression = item.FormulaExpression?.Trim(),
                SortOrder = item.SortOrder > 0 ? item.SortOrder : ++idx
            });
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.SalaryStructures.Add(structure);
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            await tx.RollbackAsync(ct);
            return ServiceOutcome.Fail(409, "DUPLICATE_STRUCTURE", "Duplicate code", "A salary structure with this code already exists.");
        }
        await audit.RecordAsync(tenantId, null, session.UserId, "user", "payroll.structure_created", "salary_structure", structure.Id.ToString("D"), "succeeded", structure.Code, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/payroll/structures/{structure.Id}", structure);
    }

    public async Task<ServiceOutcome> UpdateStructureAsync(Guid id, UpdateSalaryStructureRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollPrepare);
        if (authErr is not null || session is null) { return authErr!; }
        if (req.Items.Select(i => i.SalaryComponentId).Distinct().Count() != req.Items.Count)
        {
            return ServiceOutcome.Fail(400, "DUPLICATE_STRUCTURE_COMPONENT", "Duplicate component", "A salary structure cannot repeat the same component.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var structure = await db.SalaryStructures.Include(s => s.Items).FirstOrDefaultAsync(s => s.Id == id, ct);
        if (structure is null) { return ServiceOutcome.Fail(404, "STRUCTURE_NOT_FOUND", "Not found", "Salary structure not found."); }

        structure.Name = req.Name.Trim();
        structure.Description = req.Description?.Trim();
        structure.Currency = req.Currency.Trim().ToUpperInvariant();
        structure.IsActive = req.IsActive;
        structure.UpdatedAtUtc = clock.UtcNow;

        db.SalaryStructureItems.RemoveRange(structure.Items);
        int idx = 0;
        foreach (var item in req.Items)
        {
            db.SalaryStructureItems.Add(new SalaryStructureItem
            {
                TenantId = tenantId, SalaryStructureId = structure.Id, SalaryComponentId = item.SalaryComponentId,
                Value = decimal.Round(item.Value, 4), FormulaExpression = item.FormulaExpression?.Trim(),
                SortOrder = item.SortOrder > 0 ? item.SortOrder : ++idx
            });
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "payroll.structure_updated", "salary_structure", id.ToString("D"), "succeeded", structure.Code, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(structure);
    }

    // ─── EMPLOYEE SALARY ASSIGNMENTS ────────────────────────────────────────

    public async Task<ServiceOutcome> ListEmployeeAssignmentsAsync(Guid employeeId, CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollPrepare);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.EmployeeSalaryAssignments.AsNoTracking()
            .Where(a => a.EmployeeId == employeeId)
            .OrderByDescending(a => a.EffectiveFrom)
            .ToListAsync(ct));
    }

    public async Task<ServiceOutcome> AssignEmployeeSalaryAsync(Guid employeeId, AssignEmployeeSalaryRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollPrepare);
        if (authErr is not null || session is null) { return authErr!; }
        if (req.GrossMonthlyAmount <= 0m) { return ServiceOutcome.Fail(400, "INVALID_AMOUNT", "Invalid salary", "Gross monthly amount must be positive."); }
        if (req.EffectiveTo.HasValue && req.EffectiveTo.Value < req.EffectiveFrom)
        {
            return ServiceOutcome.Fail(400, "INVALID_DATES", "Invalid effective range", "Effective-to date cannot precede effective-from date.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        var emp = await employeePort.GetEmployeeByIdAsync(tenantId, employeeId, ct);
        if (emp is null) { return ServiceOutcome.Fail(404, "EMPLOYEE_NOT_FOUND", "Not found", "Active employee not found in this tenant."); }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        bool structExists = await db.SalaryStructures.AnyAsync(s => s.Id == req.SalaryStructureId && s.IsActive, ct);
        if (!structExists) { return ServiceOutcome.Fail(404, "STRUCTURE_NOT_FOUND", "Not found", "Active salary structure not found."); }

        bool overlap = await db.EmployeeSalaryAssignments.AsNoTracking().AnyAsync(a =>
            a.EmployeeId == employeeId
            && (a.EffectiveTo == null || a.EffectiveTo >= req.EffectiveFrom)
            && (req.EffectiveTo == null || a.EffectiveFrom <= req.EffectiveTo), ct);
        if (overlap)
        {
            return ServiceOutcome.Fail(409, "OVERLAPPING_SALARY_ASSIGNMENT", "Overlap", "An existing salary assignment overlaps these effective dates.");
        }

        var assignment = new EmployeeSalaryAssignment
        {
            TenantId = tenantId, EmployeeId = employeeId, SalaryStructureId = req.SalaryStructureId,
            GrossMonthlyAmount = decimal.Round(req.GrossMonthlyAmount, 4),
            ComponentOverridesJson = req.ComponentOverridesJson,
            EffectiveFrom = req.EffectiveFrom, EffectiveTo = req.EffectiveTo,
            AssignedByUserId = session.UserId, CreatedAtUtc = clock.UtcNow
        };
        db.EmployeeSalaryAssignments.Add(assignment);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, emp.BranchId, session.UserId, "user", "payroll.salary_assigned", "employee_salary_assignment", assignment.Id.ToString("D"), "succeeded", emp.EmployeeCode, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/payroll/employees/{employeeId}/assignments", assignment);
    }

    // ─── STATUTORY RULES (CONFIGURABLE, ZERO HARDCODED PERMANENT RATES) ────

    public async Task<ServiceOutcome> ListStatutoryRulesAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollPrepare);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.StatutoryRuleConfigs.AsNoTracking().OrderBy(r => r.Code).ThenByDescending(r => r.EffectiveFrom).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateStatutoryRuleAsync(CreateStatutoryRuleRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollPrepare);
        if (authErr is not null || session is null) { return authErr!; }
        if (req.RatePercent < 0m || req.RatePercent > 100m)
        {
            return ServiceOutcome.Fail(400, "INVALID_RATE", "Invalid rate", "Rate percentage must be between 0 and 100.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        var rule = new StatutoryRuleConfig
        {
            TenantId = tenantId, Code = req.Code.Trim().ToUpperInvariant(), Name = req.Name.Trim(),
            Jurisdiction = req.Jurisdiction.Trim().ToUpperInvariant(), ContributionSide = req.ContributionSide.Trim(),
            RatePercent = decimal.Round(req.RatePercent, 4), WageCeiling = req.WageCeiling,
            ThresholdAmount = req.ThresholdAmount, MaxContribution = req.MaxContribution,
            EffectiveFrom = req.EffectiveFrom, EffectiveTo = req.EffectiveTo, IsActive = true, CreatedAtUtc = clock.UtcNow
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.StatutoryRuleConfigs.Add(rule);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "payroll.statutory_rule_created", "statutory_rule", rule.Id.ToString("D"), "succeeded", rule.Code, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Created("/api/v1/payroll/statutory-rules", rule);
    }
}
