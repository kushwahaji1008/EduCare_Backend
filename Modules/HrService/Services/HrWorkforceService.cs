using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Ports;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Hr.Contracts;
using EduCare.Modules.Hr.Domain;
using EduCare.Modules.Hr.Models;
using EduCare.Modules.Hr.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Hr.Services;

public sealed class HrWorkforceService(
    IAuthorizationPolicyContext authz,
    HrDbContext db,
    IAuditEventRecorder audit,
    IClock clock,
    HrCacheHelper cache,
    ITeacherAllocationPort teacherAllocPort)
{
    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckAuthenticated(IAuthorizationPolicyContext ctx)
    {
        var session = ctx.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA required", "Enroll MFA before accessing HR.")); }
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

    // ─── SHIFTS & ASSIGNMENTS ───────────────────────────────────────────────

    public async Task<ServiceOutcome> ListShiftsAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.HrRead);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.EmployeeShifts.AsNoTracking().OrderBy(s => s.StartTime).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateShiftAsync(CreateShiftRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrWrite);
        if (authErr is not null || session is null) { return authErr!; }
        var validation = new CreateShiftValidator().Validate(req);
        if (!validation.IsValid)
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Invalid shift", string.Join(" ", validation.Errors.Select(e => e.ErrorMessage)));
        }

        var shift = new EmployeeShift
        {
            TenantId = session.ActiveTenantId!.Value,
            BranchId = req.BranchId,
            Name = req.Name.Trim(),
            StartTime = req.StartTime,
            EndTime = req.EndTime,
            GraceMinutes = req.GraceMinutes,
            IsOvernight = HrDomainRules.IsOvernightShift(req.StartTime, req.EndTime),
            IsActive = true,
            CreatedAtUtc = clock.UtcNow
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.EmployeeShifts.Add(shift);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/hr/shifts", shift);
    }

    public async Task<ServiceOutcome> UpdateShiftAsync(Guid shiftId, UpdateShiftRequest req, CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.HrWrite);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var shift = await db.EmployeeShifts.FirstOrDefaultAsync(s => s.Id == shiftId, ct);
        if (shift is null) { return ServiceOutcome.Fail(404, "SHIFT_NOT_FOUND", "Not found", "Shift not found."); }
        shift.Name = req.Name.Trim();
        shift.StartTime = req.StartTime;
        shift.EndTime = req.EndTime;
        shift.GraceMinutes = Math.Clamp(req.GraceMinutes, 0, 180);
        shift.BranchId = req.BranchId;
        shift.IsActive = req.IsActive;
        shift.IsOvernight = HrDomainRules.IsOvernightShift(req.StartTime, req.EndTime);
        shift.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(shift);
    }

    public async Task<ServiceOutcome> ListEmployeeShiftsAsync(Guid employeeId, CancellationToken ct)
    {
        var (session, authErr) = CheckAuthenticated(authz);
        if (authErr is not null || session is null) { return authErr!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!authz.HasPermission(PermissionCodes.HrRead))
        {
            bool isSelf = await db.Employees.AsNoTracking().AnyAsync(e => e.Id == employeeId && e.LinkedUserId == session.UserId, ct);
            if (!isSelf) { return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Not authorized to view this employee's shifts."); }
        }
        var assignments = await (
            from a in db.EmployeeShiftAssignments.AsNoTracking()
            join s in db.EmployeeShifts.AsNoTracking() on a.ShiftId equals s.Id
            where a.EmployeeId == employeeId
            orderby a.EffectiveFrom descending
            select new { a.Id, a.ShiftId, shiftName = s.Name, s.StartTime, s.EndTime, s.GraceMinutes, s.IsOvernight, a.EffectiveFrom, a.EffectiveTo }
        ).ToListAsync(ct);
        return ServiceOutcome.Ok(assignments);
    }

    public async Task<ServiceOutcome> AssignShiftAsync(Guid employeeId, AssignShiftRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrWrite);
        if (authErr is not null || session is null) { return authErr!; }
        if (req.EffectiveTo.HasValue && req.EffectiveTo.Value < req.EffectiveFrom)
        {
            return ServiceOutcome.Fail(400, "INVALID_DATES", "Invalid dates", "Effective-to date cannot precede effective-from date.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var assignment = new EmployeeShiftAssignment
        {
            TenantId = tenantId, EmployeeId = employeeId, ShiftId = req.ShiftId,
            EffectiveFrom = req.EffectiveFrom, EffectiveTo = req.EffectiveTo,
            AssignedByUserId = session.UserId, CreatedAtUtc = clock.UtcNow
        };
        db.EmployeeShiftAssignments.Add(assignment);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/hr/employees/{employeeId}/shifts", assignment);
    }

    public async Task<ServiceOutcome> BulkAssignShiftAsync(BulkAssignShiftRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrWrite);
        if (authErr is not null || session is null) { return authErr!; }
        if (req.EmployeeIds.Count == 0) { return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Empty list", "Provide at least one employee ID."); }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        foreach (var empId in req.EmployeeIds.Distinct())
        {
            db.EmployeeShiftAssignments.Add(new EmployeeShiftAssignment
            {
                TenantId = tenantId, EmployeeId = empId, ShiftId = req.ShiftId,
                EffectiveFrom = req.EffectiveFrom, EffectiveTo = req.EffectiveTo,
                AssignedByUserId = session.UserId, CreatedAtUtc = now
            });
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(new { assigned = req.EmployeeIds.Distinct().Count(), shiftId = req.ShiftId });
    }

    // ─── LEAVE TYPES & BALANCES ─────────────────────────────────────────────

    public async Task<ServiceOutcome> ListLeaveTypesAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckAuthenticated(authz);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.LeaveTypes.AsNoTracking().OrderBy(l => l.Name).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateLeaveTypeAsync(CreateLeaveTypeRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrWrite);
        if (authErr is not null || session is null) { return authErr!; }
        var lt = new LeaveType
        {
            TenantId = session.ActiveTenantId!.Value,
            Code = req.Code.Trim().ToUpperInvariant(),
            Name = req.Name.Trim(),
            Description = req.Description?.Trim(),
            AnnualQuotaDays = req.AnnualQuotaDays,
            CarryForwardLimitDays = req.CarryForwardLimitDays,
            IsPaid = req.IsPaid,
            IsActive = true,
            CreatedAtUtc = clock.UtcNow
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.LeaveTypes.Add(lt);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/hr/leave-types", lt);
    }

    public async Task<ServiceOutcome> SeedDefaultLeaveTypesAsync(CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrWrite);
        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var existing = await db.LeaveTypes.AsNoTracking().Select(l => l.Code).ToListAsync(ct);
        int created = 0;
        foreach (var spec in HrDomainRules.DefaultLeaveTypes)
        {
            if (existing.Contains(spec.Code, StringComparer.OrdinalIgnoreCase)) { continue; }
            db.LeaveTypes.Add(new LeaveType
            {
                TenantId = tenantId, Code = spec.Code, Name = spec.Name, Description = spec.Description,
                AnnualQuotaDays = spec.AnnualQuotaDays, CarryForwardLimitDays = spec.CarryForwardLimitDays,
                IsPaid = spec.IsPaid, IsActive = true, CreatedAtUtc = now
            });
            created++;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(new { created });
    }

    public async Task<ServiceOutcome> ListLeaveBalancesAsync(Guid? employeeId, int? year, CancellationToken ct)
    {
        var (session, authErr) = CheckAuthenticated(authz);
        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        int effectiveYear = year ?? clock.UtcNow.Year;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        Guid? targetEmployeeId = employeeId;
        if (!authz.HasPermission(PermissionCodes.HrRead))
        {
            var ownEmp = await db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.LinkedUserId == session.UserId, ct);
            if (ownEmp is null) { return ServiceOutcome.Ok(Array.Empty<object>()); }
            if (targetEmployeeId.HasValue && targetEmployeeId.Value != ownEmp.Id)
            {
                return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "You may only view your own leave balances.");
            }
            targetEmployeeId = ownEmp.Id;
        }

        if (targetEmployeeId.HasValue)
        {
            var cached = await cache.TryGetAsync<JsonElement?>(HrDomainRules.BuildLeaveBalanceCacheKey(tenantId, targetEmployeeId.Value, effectiveYear), ct);
            if (cached.HasValue && cached.Value.ValueKind == JsonValueKind.Array)
            {
                return ServiceOutcome.Ok(cached.Value);
            }
        }

        var q = from b in db.LeaveBalances.AsNoTracking()
                join lt in db.LeaveTypes.AsNoTracking() on b.LeaveTypeId equals lt.Id
                where b.Year == effectiveYear
                select new { b, lt };
        if (targetEmployeeId.HasValue) { q = q.Where(x => x.b.EmployeeId == targetEmployeeId.Value); }

        var rows = (await q.ToListAsync(ct)).Select(x => new
        {
            x.b.Id, x.b.EmployeeId, x.b.LeaveTypeId, leaveTypeCode = x.lt.Code, leaveTypeName = x.lt.Name, x.lt.IsPaid,
            x.b.Year, x.b.AllocatedDays, x.b.CarryForwardDays, x.b.UsedDays, x.b.PendingDays,
            remainingDays = HrDomainRules.ComputeAvailableLeaveBalance(x.b.AllocatedDays, x.b.CarryForwardDays, x.b.UsedDays, x.b.PendingDays)
        }).ToList();

        if (targetEmployeeId.HasValue)
        {
            await cache.TrySetAsync(HrDomainRules.BuildLeaveBalanceCacheKey(tenantId, targetEmployeeId.Value, effectiveYear), JsonSerializer.SerializeToElement(rows), HrCacheHelper.LeaveBalanceTtl, ct);
        }
        return ServiceOutcome.Ok(rows);
    }

    public async Task<ServiceOutcome> AllocateLeaveBalancesAsync(AllocateLeaveBalancesRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrWrite);
        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var types = await db.LeaveTypes.AsNoTracking().Where(t => t.IsActive).ToListAsync(ct);
        var empQuery = db.Employees.AsNoTracking().Where(e => e.Status != EmployeeStatus.Separated);
        if (req.EmployeeId.HasValue) { empQuery = empQuery.Where(e => e.Id == req.EmployeeId.Value); }
        var empIds = await empQuery.Select(e => e.Id).ToListAsync(ct);

        int created = 0;
        DateTimeOffset now = clock.UtcNow;
        foreach (var eid in empIds)
        {
            foreach (var lt in types)
            {
                bool exists = await db.LeaveBalances.AnyAsync(b => b.EmployeeId == eid && b.LeaveTypeId == lt.Id && b.Year == req.Year, ct);
                if (exists) { continue; }
                db.LeaveBalances.Add(new LeaveBalance
                {
                    TenantId = tenantId, EmployeeId = eid, LeaveTypeId = lt.Id, Year = req.Year,
                    AllocatedDays = lt.AnnualQuotaDays, UpdatedAtUtc = now
                });
                created++;
            }
            await cache.InvalidateLeaveBalanceAsync(tenantId, eid, req.Year, ct);
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(new { year = req.Year, employees = empIds.Count, created });
    }

    // ─── LEAVE REQUESTS, APPROVALS & OUTBOX ─────────────────────────────────

    public async Task<ServiceOutcome> ListLeavesAsync(LeaveStatus? status, Guid? employeeId, CancellationToken ct)
    {
        var (session, authErr) = CheckAuthenticated(authz);
        if (authErr is not null || session is null) { return authErr!; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var query = db.EmployeeLeaves.AsNoTracking()
            .Include(l => l.Employee!).ThenInclude(e => e.Department)
            .Include(l => l.Employee!).ThenInclude(e => e.Designation)
            .Include(l => l.LeaveType)
            .AsQueryable();

        if (!authz.HasPermission(PermissionCodes.HrRead) && !authz.HasPermission(PermissionCodes.HrLeaveApprove))
        {
            var ownEmp = await db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.LinkedUserId == session.UserId, ct);
            if (ownEmp is null) { return ServiceOutcome.Ok(Array.Empty<object>()); }
            query = query.Where(l => l.EmployeeId == ownEmp.Id);
        }
        else if (employeeId.HasValue)
        {
            query = query.Where(l => l.EmployeeId == employeeId.Value);
        }

        if (status.HasValue) { query = query.Where(l => l.Status == status.Value); }
        var raw = await query.OrderByDescending(l => l.RequestedAtUtc).Take(100).ToListAsync(ct);

        var items = new List<object>();
        foreach (var l in raw)
        {
            bool hasTimetableImpact = false;
            if (l.Employee?.IsTeacher == true && l.Status == LeaveStatus.Pending)
            {
                var allocs = await teacherAllocPort.GetAllocatedTeachersAsync(l.TenantId, null, null, null, ct);
                hasTimetableImpact = allocs.Any(a => a.TeacherEmployeeId == l.EmployeeId);
            }
            items.Add(new
            {
                l.Id, l.EmployeeId,
                employeeCode = l.Employee?.EmployeeCode ?? string.Empty,
                employeeName = l.Employee?.FullName ?? string.Empty,
                department = l.Employee?.Department?.Name,
                designation = l.Employee?.Designation?.Name,
                isTeacher = l.Employee?.IsTeacher ?? false,
                hasTimetableImpact,
                l.LeaveTypeId,
                leaveType = l.LeaveType?.Name ?? string.Empty,
                leaveTypeCode = l.LeaveType?.Code ?? string.Empty,
                l.StartDate, l.EndDate, l.TotalDays, l.IsHalfDay, l.HalfDaySession,
                l.Reason, l.SupportingDocumentKey, status = l.Status.ToString(),
                l.ApproverRemarks, l.RequestedAtUtc, l.DecidedAtUtc
            });
        }
        return ServiceOutcome.Ok(items);
    }

    public async Task<ServiceOutcome> ApplyLeaveAsync(ApplyLeaveRequest req, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }

        var (ok, days, errCode, errMsg) = HrDomainRules.ValidateLeaveApplication(req.StartDate, req.EndDate, req.IsHalfDay, req.TotalDays);
        if (!ok) { return ServiceOutcome.Fail(400, errCode ?? "INVALID_LEAVE_DATES", "Invalid leave dates", errMsg ?? "Check leave dates."); }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        Guid effectiveEmployeeId;
        if (authz.HasPermission(PermissionCodes.HrWrite))
        {
            effectiveEmployeeId = req.EmployeeId;
        }
        else
        {
            var ownEmp = await db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.LinkedUserId == session.UserId, ct);
            if (ownEmp is null) { return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Only a linked employee or HR manager may submit leave applications."); }
            if (req.EmployeeId != Guid.Empty && req.EmployeeId != ownEmp.Id)
            {
                return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "You cannot apply leave on behalf of another employee.");
            }
            effectiveEmployeeId = ownEmp.Id;
        }

        bool overlaps = await db.EmployeeLeaves.AsNoTracking().AnyAsync(l =>
            l.EmployeeId == effectiveEmployeeId
            && (l.Status == LeaveStatus.Pending || l.Status == LeaveStatus.Approved)
            && l.StartDate <= req.EndDate && req.StartDate <= l.EndDate, ct);
        if (overlaps)
        {
            return ServiceOutcome.Fail(409, "OVERLAPPING_LEAVE_REQUEST", "Date conflict", "Another pending or approved leave request overlaps these dates.");
        }

        var lt = await db.LeaveTypes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == req.LeaveTypeId, ct);
        if (lt is null) { return ServiceOutcome.Fail(404, "LEAVE_TYPE_NOT_FOUND", "Not found", "Leave type not found."); }

        var balance = await db.LeaveBalances.FirstOrDefaultAsync(b =>
            b.EmployeeId == effectiveEmployeeId && b.LeaveTypeId == req.LeaveTypeId && b.Year == req.StartDate.Year, ct);
        if (lt.IsPaid && balance is not null)
        {
            decimal available = HrDomainRules.ComputeAvailableLeaveBalance(balance.AllocatedDays, balance.CarryForwardDays, balance.UsedDays, balance.PendingDays);
            if (days > available)
            {
                return ServiceOutcome.Fail(409, "INSUFFICIENT_LEAVE_BALANCE", "Insufficient balance", $"Available balance is {available} day(s); requested {days} day(s).");
            }
            balance.PendingDays += days;
            balance.UpdatedAtUtc = clock.UtcNow;
        }

        var leave = new EmployeeLeave
        {
            TenantId = tenantId,
            EmployeeId = effectiveEmployeeId,
            LeaveTypeId = req.LeaveTypeId,
            StartDate = req.StartDate,
            EndDate = req.EndDate,
            TotalDays = days,
            IsHalfDay = req.IsHalfDay,
            HalfDaySession = req.IsHalfDay ? req.HalfDaySession?.Trim() : null,
            Reason = req.Reason.Trim(),
            SupportingDocumentKey = req.SupportingDocumentKey?.Trim(),
            Status = LeaveStatus.Pending,
            RequestedAtUtc = clock.UtcNow
        };
        db.EmployeeLeaves.Add(leave);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await cache.InvalidateLeaveBalanceAsync(tenantId, effectiveEmployeeId, req.StartDate.Year, ct);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "hr.leave_applied", "employee_leave",
            leave.Id.ToString("D"), "succeeded", $"{lt.Code} {days}d", correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Created("/api/v1/hr/leaves/requests", leave);
    }

    public async Task<ServiceOutcome> DecideLeaveAsync(Guid leaveId, DecideLeaveRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrLeaveApprove);
        if (authErr is not null || session is null) { return authErr!; }
        if (req.Status is not (LeaveStatus.Approved or LeaveStatus.Rejected))
        {
            return ServiceOutcome.Fail(400, "INVALID_DECISION", "Invalid decision", "Decision must be Approved or Rejected.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var leave = await db.EmployeeLeaves.Include(l => l.Employee).Include(l => l.LeaveType).FirstOrDefaultAsync(l => l.Id == leaveId, ct);
        if (leave is null) { return ServiceOutcome.Fail(404, "LEAVE_NOT_FOUND", "Not found", "Leave application not found."); }
        if (!HrDomainRules.CanDecideLeave(leave.Status))
        {
            return ServiceOutcome.Fail(409, "LEAVE_ALREADY_DECIDED", "Already decided", "This leave request has already been decided or cancelled.");
        }
        if (HrDomainRules.IsSelfApproval(leave.Employee?.LinkedUserId, session.UserId))
        {
            return ServiceOutcome.Fail(403, "SELF_APPROVAL_DENIED", "Denied", "Employees cannot approve or reject their own leave request.");
        }

        var balance = await db.LeaveBalances.FirstOrDefaultAsync(b =>
            b.EmployeeId == leave.EmployeeId && b.LeaveTypeId == leave.LeaveTypeId && b.Year == leave.StartDate.Year, ct);

        leave.Status = req.Status;
        leave.ApproverUserId = session.UserId;
        leave.ApproverRemarks = req.Remarks?.Trim();
        leave.DecidedAtUtc = clock.UtcNow;
        leave.UpdatedAtUtc = leave.DecidedAtUtc;

        if (balance is not null)
        {
            balance.PendingDays = Math.Max(0m, balance.PendingDays - leave.TotalDays);
            if (req.Status == LeaveStatus.Approved) { balance.UsedDays += leave.TotalDays; }
            balance.UpdatedAtUtc = leave.DecidedAtUtc;
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await cache.InvalidateLeaveBalanceAsync(tenantId, leave.EmployeeId, leave.StartDate.Year, ct);

        await audit.RecordAsync(tenantId, leave.Employee?.BranchId, session.UserId, "user", "hr.leave_decided", "employee_leave",
            leaveId.ToString("D"), "succeeded", req.Status.ToString(), correlationId, null,
            outboxEventType: req.Status == LeaveStatus.Approved ? "EmployeeLeaveApproved" : null,
            outboxPayloadJson: req.Status == LeaveStatus.Approved
                ? JsonSerializer.Serialize(new
                {
                    eventId = Guid.CreateVersion7(),
                    tenantId,
                    employeeId = leave.EmployeeId,
                    leaveRequestId = leave.Id,
                    leaveTypeId = leave.LeaveTypeId,
                    startDate = leave.StartDate,
                    endDate = leave.EndDate,
                    totalDays = leave.TotalDays,
                    approvedAtUtc = leave.DecidedAtUtc
                })
                : null,
            cancellationToken: ct);
        return ServiceOutcome.Ok(new { leave.Id, status = leave.Status.ToString() });
    }

    public async Task<ServiceOutcome> CancelLeaveAsync(Guid leaveId, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckAuthenticated(authz);
        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var leave = await db.EmployeeLeaves.Include(l => l.Employee).FirstOrDefaultAsync(l => l.Id == leaveId, ct);
        if (leave is null) { return ServiceOutcome.Fail(404, "LEAVE_NOT_FOUND", "Not found", "Leave request not found."); }
        bool isOwner = leave.Employee?.LinkedUserId == session.UserId;
        if (!isOwner && !authz.HasPermission(PermissionCodes.HrWrite))
        {
            return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "You can only cancel your own pending leave request.");
        }
        if (leave.Status != LeaveStatus.Pending)
        {
            return ServiceOutcome.Fail(409, "LEAVE_ALREADY_DECIDED", "Cannot cancel", "Only pending leave requests can be cancelled.");
        }

        leave.Status = LeaveStatus.Cancelled;
        leave.CancelledAtUtc = clock.UtcNow;
        leave.UpdatedAtUtc = leave.CancelledAtUtc;

        var balance = await db.LeaveBalances.FirstOrDefaultAsync(b =>
            b.EmployeeId == leave.EmployeeId && b.LeaveTypeId == leave.LeaveTypeId && b.Year == leave.StartDate.Year, ct);
        if (balance is not null)
        {
            balance.PendingDays = Math.Max(0m, balance.PendingDays - leave.TotalDays);
            balance.UpdatedAtUtc = leave.CancelledAtUtc;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await cache.InvalidateLeaveBalanceAsync(tenantId, leave.EmployeeId, leave.StartDate.Year, ct);

        await audit.RecordAsync(tenantId, leave.Employee?.BranchId, session.UserId, "user", "hr.leave_cancelled", "employee_leave",
            leaveId.ToString("D"), "succeeded", "Cancelled", correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(new { leave.Id, status = leave.Status.ToString() });
    }
}
