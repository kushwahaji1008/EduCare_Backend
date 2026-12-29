using Microsoft.AspNetCore.Http;

using EduCore.BuildingBlocks.Abstractions.Ports;

using EduCore.BuildingBlocks.Security;

using EduCore.BuildingBlocks.Application.Pagination;

using EduCore.BuildingBlocks.Application.Security;

using EduCore.BuildingBlocks.Domain.Abstractions;

using EduCore.Modules.Hr.Contracts;

using EduCore.Modules.Hr.Domain;

using EduCore.Modules.Hr.Persistence;

using EduCore.BuildingBlocks.Abstractions.Security;

using Microsoft.EntityFrameworkCore;

using EduCore.BuildingBlocks.Application.Results;

using EduCore.Modules.Hr.Models;



namespace EduCore.Modules.Hr.Services;



public sealed class HrAppService(IAuthorizationPolicyContext authz, HrDbContext db, IAuditEventRecorder audit, IClock clock, ISecretProtector protector)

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


    public async Task<ServiceOutcome> ListDepartmentsAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.HrRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.Departments.AsNoTracking().OrderBy(d => d.Name).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateDepartmentAsync(CreateDepartmentRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        var dept = new Department { TenantId = session.ActiveTenantId!.Value, Code = req.Code.Trim().ToUpperInvariant(), Name = req.Name.Trim() };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Departments.Add(dept);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/hr/departments", dept);
    }



    public async Task<ServiceOutcome> ListDesignationsAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.HrRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.Designations.AsNoTracking().OrderBy(d => d.Name).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateDesignationAsync(CreateDesignationRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        var desig = new Designation { TenantId = session.ActiveTenantId!.Value, Code = req.Code.Trim().ToUpperInvariant(), Name = req.Name.Trim() };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Designations.Add(desig);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/hr/designations", desig);
    }



    public async Task<ServiceOutcome> ListEmployeesAsync(int? page, int? pageSize, bool? teachersOnly, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        var paging = PageRequest.CreateClamped(page, pageSize);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var query = db.Employees.AsNoTracking().Include(e => e.Department).Include(e => e.Designation).Include(e => e.TeacherProfile).AsQueryable();
        if (!session.AllBranchesAllowed) { query = query.Where(e => session.AllowedBranchIds.Contains(e.BranchId)); }
        if (teachersOnly == true) { query = query.Where(e => e.IsTeacher); }

        long total = await query.LongCountAsync(ct);
        var items = await query.OrderBy(e => e.FullName).Skip(paging.Skip).Take(paging.PageSize)
            .Select(e => new
            {
                e.Id, e.BranchId, e.EmployeeCode, e.FullName, e.Email, e.Phone, e.IsTeacher,
                status = e.Status.ToString(), e.JoiningDate,
                department = e.Department != null ? e.Department.Name : null,
                designation = e.Designation != null ? e.Designation.Name : null,
                specializations = e.TeacherProfile != null ? e.TeacherProfile.SubjectSpecializations : null
            }).ToListAsync(ct);
        return ServiceOutcome.Ok(new PagedResponse<object>(items, paging.Page, paging.PageSize, total));
    }



    public async Task<ServiceOutcome> CreateEmployeeAsync(CreateEmployeeRequest req, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        var employee = new Employee
        {
            TenantId = tenantId, BranchId = req.BranchId, LinkedUserId = req.LinkedUserId,
            DepartmentId = req.DepartmentId, DesignationId = req.DesignationId,
            EmployeeCode = req.EmployeeCode.Trim().ToUpperInvariant(), FullName = req.FullName.Trim(),
            Email = req.Email.Trim().ToLowerInvariant(), Phone = req.Phone.Trim(),
            IsTeacher = req.IsTeacher, JoiningDate = req.JoiningDate,
            Status = EmployeeStatus.Active, CreatedAtUtc = now, UpdatedAtUtc = now
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Employees.Add(employee);
        if (req.IsTeacher)
        {
            db.TeacherProfiles.Add(new TeacherProfile
            {
                TenantId = tenantId, EmployeeId = employee.Id,
                Qualifications = req.Qualifications?.Trim(),
                SubjectSpecializations = req.SubjectSpecializations?.Trim()
            });
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, req.BranchId, session.UserId, "user", "hr.employee_created", "employee",
            employee.Id.ToString("D"), "succeeded", employee.EmployeeCode, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/hr/employees/{employee.Id}", employee);
    }



    public async Task<ServiceOutcome> GetEmployeeAsync(Guid employeeId, CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.HrRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var e = await db.Employees.AsNoTracking().Include(x => x.Department).Include(x => x.Designation)
            .Include(x => x.TeacherProfile).Include(x => x.Compensation)
            .FirstOrDefaultAsync(x => x.Id == employeeId, ct);
        if (e is null) { return ServiceOutcome.Fail( 404, "EMPLOYEE_NOT_FOUND", "Not found", "Employee not found."); }

        // FR-HR-003 / SEC-DATA-004: Bank details & salary are strictly masked in ordinary responses!
        return ServiceOutcome.Ok(new
        {
            e.Id, e.BranchId, e.EmployeeCode, e.FullName, e.Email, e.Phone, e.IsTeacher,
            status = e.Status.ToString(), e.JoiningDate,
            department = e.Department?.Name, designation = e.Designation?.Name,
            teacherProfile = e.TeacherProfile,
            compensationMasked = e.Compensation is null ? null : new
            {
                e.Compensation.Currency,
                e.Compensation.BankName,
                maskedAccount = e.Compensation.BankAccountLast4 is null ? null : $"XXXXXXXX{e.Compensation.BankAccountLast4}"
            }
        });
    }



    public async Task<ServiceOutcome> UpsertCompensationAsync(Guid employeeId, UpsertCompensationRequest req, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollPrepare, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        if (!authz.HasRecentStepUp(TimeSpan.FromMinutes(10)))
        {
            return ServiceOutcome.Fail( 403, "STEP_UP_REQUIRED", "Step-up required",
                "Confirm your identity via /api/v1/auth/step-up before modifying salary or bank details (FR-HR-003 / SEC-FIN-002).");
        }
        if (req.BaseMonthlySalary < 0)
        {
            return ServiceOutcome.Fail( 400, "INVALID_SALARY", "Invalid salary", "Base monthly salary cannot be negative.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var comp = await db.EmployeeCompensationRecords.FirstOrDefaultAsync(c => c.TenantId == tenantId && c.EmployeeId == employeeId, ct);
        if (comp is null)
        {
            comp = new EmployeeCompensationRecord { TenantId = tenantId, EmployeeId = employeeId };
            db.EmployeeCompensationRecords.Add(comp);
        }
        comp.Currency = req.Currency.Trim().ToUpperInvariant();
        comp.BaseMonthlySalary = decimal.Round(req.BaseMonthlySalary, 4);
        comp.BankName = req.BankName?.Trim();
        if (!string.IsNullOrWhiteSpace(req.BankAccountNumber))
        {
            string acct = req.BankAccountNumber.Trim();
            comp.EncryptedBankAccountNumber = protector.Protect(acct);
            comp.BankAccountLast4 = acct.Length >= 4 ? acct[^4..] : acct;
        }
        if (!string.IsNullOrWhiteSpace(req.IfscCode))
        {
            comp.EncryptedIfscCode = protector.Protect(req.IfscCode.Trim().ToUpperInvariant());
        }
        comp.UpdatedAtUtc = clock.UtcNow;
        comp.UpdatedByUserId = session.UserId;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "hr.compensation_updated", "employee_compensation",
            employeeId.ToString("D"), "succeeded", "step_up_verified", correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(new { updated = true, maskedAccount = comp.BankAccountLast4 is null ? null : $"XXXXXXXX{comp.BankAccountLast4}" });
    }



    public async Task<ServiceOutcome> RevealCompensationAsync(Guid employeeId, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollApprove, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        if (!authz.HasRecentStepUp(TimeSpan.FromMinutes(10)))
        {
            return ServiceOutcome.Fail( 403, "STEP_UP_REQUIRED", "Step-up required",
                "Step-up authentication is required to reveal unmasked salary and bank details.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var comp = await db.EmployeeCompensationRecords.AsNoTracking()
            .FirstOrDefaultAsync(c => c.TenantId == tenantId && c.EmployeeId == employeeId, ct);
        if (comp is null) { return ServiceOutcome.Fail( 404, "COMPENSATION_NOT_FOUND", "Not found", "No compensation record exists."); }

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "hr.compensation_revealed", "employee_compensation",
            employeeId.ToString("D"), "succeeded", "step_up_verified", correlationId, null, cancellationToken: ct);

        return ServiceOutcome.Ok(new
        {
            comp.Currency,
            comp.BaseMonthlySalary,
            comp.BankName,
            bankAccountNumber = comp.EncryptedBankAccountNumber is null ? null : protector.Unprotect(comp.EncryptedBankAccountNumber),
            ifscCode = comp.EncryptedIfscCode is null ? null : protector.Unprotect(comp.EncryptedIfscCode)
        });
    }



    public async Task<ServiceOutcome> InitiateSeparationAsync(Guid employeeId, InitiateSeparationRequest req, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var emp = await db.Employees.FirstOrDefaultAsync(e => e.Id == employeeId, ct);
        if (emp is null) { return ServiceOutcome.Fail( 404, "EMPLOYEE_NOT_FOUND", "Not found", "Employee not found."); }
        emp.Status = EmployeeStatus.OnNotice;
        var sep = new EmployeeSeparation
        {
            TenantId = tenantId, EmployeeId = employeeId, SeparationType = req.SeparationType.Trim(),
            LastWorkingDate = req.LastWorkingDate, Reason = req.Reason.Trim(), Status = "Initiated",
            InitiatedByUserId = session.UserId, InitiatedAtUtc = clock.UtcNow
        };
        db.EmployeeSeparations.Add(sep);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await audit.RecordAsync(tenantId, emp.BranchId, session.UserId, "user", "hr.separation_initiated", "employee",
            employeeId.ToString("D"), "succeeded", req.SeparationType, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/hr/employees/{employeeId}", sep);
    }



    public async Task<ServiceOutcome> ListExpiringDocumentsAsync(int? days, CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.HrRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        DateOnly cutoff = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime.AddDays(Math.Clamp(days ?? 30, 1, 365)));
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var docs = await db.EmployeeDocuments.AsNoTracking()
            .Where(d => d.ExpiresOn != null && d.ExpiresOn <= cutoff)
            .OrderBy(d => d.ExpiresOn)
            .Take(100)
            .ToListAsync(ct);
        return ServiceOutcome.Ok(docs);
    }



    public async Task<ServiceOutcome> ListLeaveTypesAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.HrRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.LeaveTypes.AsNoTracking().OrderBy(l => l.Name).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateLeaveTypeAsync(CreateLeaveTypeRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        var lt = new LeaveType { TenantId = session.ActiveTenantId!.Value, Code = req.Code.Trim().ToUpperInvariant(), Name = req.Name.Trim(), AnnualQuotaDays = req.AnnualQuotaDays, IsPaid = req.IsPaid };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.LeaveTypes.Add(lt);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/hr/leave-types", lt);
    }



    public async Task<ServiceOutcome> ListLeavesAsync(LeaveStatus? status, CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.HrRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var query = db.EmployeeLeaves.AsNoTracking().Include(l => l.Employee).Include(l => l.LeaveType).AsQueryable();
        if (status.HasValue) { query = query.Where(l => l.Status == status.Value); }
        var items = await query.OrderByDescending(l => l.RequestedAtUtc).Take(100)
            .Select(l => new
            {
                l.Id, l.EmployeeId, employeeName = l.Employee!.FullName,
                leaveType = l.LeaveType!.Name, l.StartDate, l.EndDate, l.TotalDays,
                l.Reason, status = l.Status.ToString(), l.RequestedAtUtc
            }).ToListAsync(ct);
        return ServiceOutcome.Ok(items);
    }



    public async Task<ServiceOutcome> ApplyLeaveAsync(ApplyLeaveRequest req, CancellationToken ct)

    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null || !session.ActiveTenantId.HasValue) { return err ?? ServiceOutcome.Fail( 403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active tenant."); }
        if (req.EndDate < req.StartDate || req.TotalDays <= 0) { return ServiceOutcome.Fail( 400, "INVALID_LEAVE_DATES", "Invalid dates", "End date must be on or after start date."); }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        Guid effectiveEmployeeId;
        if (authz.HasPermission(PermissionCodes.HrWrite))
        {
            effectiveEmployeeId = req.EmployeeId;
        }
        else
        {
            var ownEmp = await db.Employees.AsNoTracking()
                .FirstOrDefaultAsync(e => e.LinkedUserId == session.UserId, ct);
            if (ownEmp is null)
            {
                return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Only a linked employee or HR manager may submit leave applications.");
            }
            if (req.EmployeeId != Guid.Empty && req.EmployeeId != ownEmp.Id)
            {
                return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "You cannot apply leave on behalf of another employee.");
            }
            effectiveEmployeeId = ownEmp.Id;
        }

        var leave = new EmployeeLeave
        {
            TenantId = session.ActiveTenantId.Value, EmployeeId = effectiveEmployeeId, LeaveTypeId = req.LeaveTypeId,
            StartDate = req.StartDate, EndDate = req.EndDate, TotalDays = req.TotalDays,
            Reason = req.Reason.Trim(), Status = LeaveStatus.Pending, RequestedAtUtc = clock.UtcNow
        };
        db.EmployeeLeaves.Add(leave);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/hr/leaves", leave);
    }



    public async Task<ServiceOutcome> DecideLeaveAsync(Guid leaveId, DecideLeaveRequest req, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrLeaveApprove, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var leave = await db.EmployeeLeaves.Include(l => l.Employee).FirstOrDefaultAsync(l => l.Id == leaveId, ct);
        if (leave is null) { return ServiceOutcome.Fail( 404, "LEAVE_NOT_FOUND", "Not found", "Leave application not found."); }
        if (leave.Employee?.LinkedUserId == session.UserId)
        {
            return ServiceOutcome.Fail( 403, "SELF_APPROVAL_DENIED", "Denied", "Employees cannot approve their own leave request.");
        }

        leave.Status = req.Status;
        leave.ApproverUserId = session.UserId;
        leave.ApproverRemarks = req.Remarks?.Trim();
        leave.DecidedAtUtc = clock.UtcNow;

        if (req.Status == LeaveStatus.Approved)
        {
            var bal = await db.LeaveBalances.FirstOrDefaultAsync(b => b.TenantId == tenantId && b.EmployeeId == leave.EmployeeId && b.LeaveTypeId == leave.LeaveTypeId && b.Year == leave.StartDate.Year, ct);
            if (bal is not null) { bal.UsedDays += leave.TotalDays; }
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await audit.RecordAsync(tenantId, null, session.UserId, "user", "hr.leave_decided", "employee_leave",
            leaveId.ToString("D"), "succeeded", req.Status.ToString(), correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(new { leave.Id, status = leave.Status.ToString() });
    }



    public async Task<ServiceOutcome> ListShiftsAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.HrRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.EmployeeShifts.AsNoTracking().OrderBy(s => s.StartTime).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateShiftAsync(CreateShiftRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        var shift = new EmployeeShift { TenantId = session.ActiveTenantId!.Value, Name = req.Name.Trim(), StartTime = req.StartTime, EndTime = req.EndTime, GraceMinutes = req.GraceMinutes };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.EmployeeShifts.Add(shift);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/hr/shifts", shift);
    }



}

