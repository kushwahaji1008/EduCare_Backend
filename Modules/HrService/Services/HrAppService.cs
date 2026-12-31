using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Pagination;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Application.Security;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Hr.Contracts;
using EduCare.Modules.Hr.Domain;
using EduCare.Modules.Hr.Models;
using EduCare.Modules.Hr.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EduCare.Modules.Hr.Services;

public sealed class HrAppService(
    IAuthorizationPolicyContext authz,
    HrDbContext db,
    IAuditEventRecorder audit,
    IClock clock,
    ISecretProtector protector,
    HrCacheHelper cache)
{
    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckAuthenticated(IAuthorizationPolicyContext ctx)
    {
        var session = ctx.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA enrollment required", "Your role requires MFA enrollment before accessing this resource.")); }
        return (session, null);
    }

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckPermission(IAuthorizationPolicyContext ctx, string permissionCode)
    {
        var (session, err) = CheckAuthenticated(ctx);
        if (err is not null || session is null) { return (null, err); }
        if (!session.ActiveTenantId.HasValue) { return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant scope required", "Select an active institution tenant.")); }
        if (!ctx.HasPermission(permissionCode)) { return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'.")); }
        return (session, null);
    }

    private static bool CanAccessBranch(AuthenticatedSessionSnapshot session, Guid branchId) =>
        session.AllBranchesAllowed || session.AllowedBranchIds.Contains(branchId);

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    // ─── DASHBOARD ──────────────────────────────────────────────────────────

    public async Task<ServiceOutcome> GetDashboardAsync(CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrRead);
        if (authErr is not null || session is null) { return authErr!; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var empQuery = db.Employees.AsNoTracking().Include(e => e.Department).AsQueryable();
        if (!session.AllBranchesAllowed) { empQuery = empQuery.Where(e => session.AllowedBranchIds.Contains(e.BranchId)); }

        var employees = await empQuery.ToListAsync(ct);
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var empIds = employees.Select(e => e.Id).ToList();

        int onLeaveToday = await db.EmployeeLeaves.AsNoTracking()
            .Where(l => empIds.Contains(l.EmployeeId) && l.Status == LeaveStatus.Approved && l.StartDate <= today && l.EndDate >= today)
            .Select(l => l.EmployeeId).Distinct().CountAsync(ct);

        int pendingLeaves = await db.EmployeeLeaves.AsNoTracking()
            .Where(l => empIds.Contains(l.EmployeeId) && l.Status == LeaveStatus.Pending)
            .CountAsync(ct);

        var departments = employees
            .GroupBy(e => e.Department?.Name ?? "Unassigned")
            .OrderByDescending(g => g.Count())
            .Select(g => new { department = g.Key, count = g.Count() })
            .ToList();

        var recentActivity = employees
            .OrderByDescending(e => e.UpdatedAtUtc)
            .Take(8)
            .Select(e => new { e.Id, e.EmployeeCode, e.FullName, status = e.Status.ToString(), updatedAtUtc = e.UpdatedAtUtc })
            .ToList();

        return ServiceOutcome.Ok(new
        {
            totalEmployees = employees.Count,
            activeEmployees = employees.Count(e => e.Status == EmployeeStatus.Active),
            teachingStaff = employees.Count(e => e.IsTeacher && e.Status != EmployeeStatus.Separated),
            nonTeachingStaff = employees.Count(e => !e.IsTeacher && e.Status != EmployeeStatus.Separated),
            onLeaveToday,
            onProbation = employees.Count(e => e.Status == EmployeeStatus.OnProbation),
            onNotice = employees.Count(e => e.Status == EmployeeStatus.OnNotice),
            pendingLeaveApprovals = pendingLeaves,
            departmentDistribution = departments,
            recentActivity
        });
    }

    // ─── DEPARTMENTS & DESIGNATIONS ─────────────────────────────────────────

    public async Task<ServiceOutcome> ListDepartmentsAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.HrRead);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.Departments.AsNoTracking().OrderBy(d => d.Name).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateDepartmentAsync(CreateDepartmentRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrWrite);
        if (authErr is not null || session is null) { return authErr!; }
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name))
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Invalid department", "Code and name are required.");
        }

        var dept = new Department
        {
            TenantId = session.ActiveTenantId!.Value,
            BranchId = req.BranchId,
            HeadEmployeeId = req.HeadEmployeeId,
            Code = req.Code.Trim().ToUpperInvariant(),
            Name = req.Name.Trim(),
            Description = req.Description?.Trim(),
            CreatedAtUtc = clock.UtcNow,
            CreatedBy = session.UserId.ToString("D")
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Departments.Add(dept);
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            await tx.RollbackAsync(ct);
            return ServiceOutcome.Fail(409, "DUPLICATE_DEPARTMENT", "Duplicate code", "A department with this code already exists.");
        }
        return ServiceOutcome.Created("/api/v1/hr/departments", dept);
    }

    public async Task<ServiceOutcome> UpdateDepartmentAsync(Guid id, UpdateDepartmentRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrWrite);
        if (authErr is not null || session is null) { return authErr!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var dept = await db.Departments.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (dept is null) { return ServiceOutcome.Fail(404, "DEPARTMENT_NOT_FOUND", "Not found", "Department not found."); }
        dept.Name = req.Name.Trim();
        dept.BranchId = req.BranchId;
        dept.HeadEmployeeId = req.HeadEmployeeId;
        dept.Description = req.Description?.Trim();
        dept.IsActive = req.IsActive;
        dept.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(dept);
    }

    public async Task<ServiceOutcome> ListDesignationsAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.HrRead);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.Designations.AsNoTracking().OrderBy(d => d.Name).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateDesignationAsync(CreateDesignationRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrWrite);
        if (authErr is not null || session is null) { return authErr!; }
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name))
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Invalid designation", "Code and name are required.");
        }

        var desig = new Designation
        {
            TenantId = session.ActiveTenantId!.Value,
            Code = req.Code.Trim().ToUpperInvariant(),
            Name = req.Name.Trim(),
            IsTeaching = req.IsTeaching,
            Description = req.Description?.Trim(),
            CreatedAtUtc = clock.UtcNow,
            CreatedBy = session.UserId.ToString("D")
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Designations.Add(desig);
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            await tx.RollbackAsync(ct);
            return ServiceOutcome.Fail(409, "DUPLICATE_DESIGNATION", "Duplicate code", "A designation with this code already exists.");
        }
        return ServiceOutcome.Created("/api/v1/hr/designations", desig);
    }

    public async Task<ServiceOutcome> UpdateDesignationAsync(Guid id, UpdateDesignationRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrWrite);
        if (authErr is not null || session is null) { return authErr!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var desig = await db.Designations.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (desig is null) { return ServiceOutcome.Fail(404, "DESIGNATION_NOT_FOUND", "Not found", "Designation not found."); }
        desig.Name = req.Name.Trim();
        desig.IsTeaching = req.IsTeaching;
        desig.Description = req.Description?.Trim();
        desig.IsActive = req.IsActive;
        desig.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(desig);
    }

    // ─── EMPLOYEES (CRUD, SEARCH, FILTER, SORT, PAGINATION) ─────────────────

    public async Task<ServiceOutcome> ListEmployeesAsync(
        int? page, int? pageSize, bool? teachersOnly, string? search,
        Guid? departmentId, Guid? designationId, Guid? branchId,
        EmploymentType? employmentType, EmployeeStatus? status, string? sortBy, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrRead);
        if (authErr is not null || session is null) { return authErr!; }

        var paging = PageRequest.CreateClamped(page, pageSize);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var query = db.Employees.AsNoTracking()
            .Include(e => e.Department)
            .Include(e => e.Designation)
            .Include(e => e.TeacherProfile)
            .AsQueryable();

        if (!session.AllBranchesAllowed) { query = query.Where(e => session.AllowedBranchIds.Contains(e.BranchId)); }
        if (branchId.HasValue)
        {
            if (!CanAccessBranch(session, branchId.Value))
            {
                return ServiceOutcome.Fail(403, "BRANCH_FORBIDDEN", "Denied", "No access to this branch.");
            }
            query = query.Where(e => e.BranchId == branchId.Value);
        }
        if (teachersOnly == true) { query = query.Where(e => e.IsTeacher); }
        if (departmentId.HasValue) { query = query.Where(e => e.DepartmentId == departmentId.Value); }
        if (designationId.HasValue) { query = query.Where(e => e.DesignationId == designationId.Value); }
        if (employmentType.HasValue) { query = query.Where(e => e.EmploymentType == employmentType.Value); }
        if (status.HasValue) { query = query.Where(e => e.Status == status.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            string pattern = $"%{search.Trim()}%";
            query = query.Where(e => EF.Functions.ILike(e.FullName, pattern)
                || EF.Functions.ILike(e.EmployeeCode, pattern)
                || EF.Functions.ILike(e.Email, pattern));
        }

        query = (sortBy ?? "name").ToLowerInvariant() switch
        {
            "code" => query.OrderBy(e => e.EmployeeCode),
            "joining" => query.OrderByDescending(e => e.JoiningDate),
            "status" => query.OrderBy(e => e.Status).ThenBy(e => e.FullName),
            _ => query.OrderBy(e => e.FullName)
        };

        long total = await query.LongCountAsync(ct);
        var items = await query.Skip(paging.Skip).Take(paging.PageSize)
            .Select(e => new
            {
                e.Id, e.BranchId, e.EmployeeCode, e.FullName, e.Email, e.Phone, e.IsTeacher,
                employmentType = e.EmploymentType.ToString(),
                status = e.Status.ToString(),
                e.JoiningDate, e.LastWorkingDate, e.PhotoObjectKey,
                e.DepartmentId, e.DesignationId, e.ReportingManagerId,
                department = e.Department != null ? e.Department.Name : null,
                designation = e.Designation != null ? e.Designation.Name : null,
                specializations = e.TeacherProfile != null ? e.TeacherProfile.SubjectSpecializations : null
            }).ToListAsync(ct);

        return ServiceOutcome.Ok(new PagedResponse<object>(items, paging.Page, paging.PageSize, total));
    }

    public async Task<ServiceOutcome> CreateEmployeeAsync(CreateEmployeeRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrWrite);
        if (authErr is not null || session is null) { return authErr!; }
        if (!CanAccessBranch(session, req.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_FORBIDDEN", "Denied", "No access to this branch.");
        }

        var validation = new CreateEmployeeValidator().Validate(req);
        if (!validation.IsValid)
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Invalid employee", string.Join(" ", validation.Errors.Select(e => e.ErrorMessage)));
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        string normalizedCode = req.EmployeeCode.Trim().ToUpperInvariant();
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        bool dup = await db.Employees.AnyAsync(e => e.TenantId == tenantId && e.EmployeeCode == normalizedCode, ct);
        if (dup)
        {
            return ServiceOutcome.Fail(409, "EMPLOYEE_CODE_EXISTS", "Duplicate employee code", $"Employee code '{normalizedCode}' already exists in this institution.");
        }

        var employee = new Employee
        {
            TenantId = tenantId,
            BranchId = req.BranchId,
            LinkedUserId = req.LinkedUserId,
            DepartmentId = req.DepartmentId,
            DesignationId = req.DesignationId,
            ReportingManagerId = req.ReportingManagerId,
            EmployeeCode = normalizedCode,
            FullName = req.FullName.Trim(),
            Email = req.Email.Trim().ToLowerInvariant(),
            Phone = req.Phone.Trim(),
            Gender = req.Gender?.Trim(),
            DateOfBirth = req.DateOfBirth,
            Address = req.Address?.Trim(),
            EmergencyContactName = req.EmergencyContactName?.Trim(),
            EmergencyContactPhone = req.EmergencyContactPhone?.Trim(),
            PhotoObjectKey = req.PhotoObjectKey?.Trim(),
            QualificationsJson = req.QualificationsJson,
            EmploymentType = req.EmploymentType,
            IsTeacher = req.IsTeacher,
            JoiningDate = req.JoiningDate,
            Status = req.Status,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            CreatedBy = session.UserId.ToString("D")
        };

        db.Employees.Add(employee);
        if (req.IsTeacher)
        {
            db.TeacherProfiles.Add(new TeacherProfile
            {
                TenantId = tenantId,
                EmployeeId = employee.Id,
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

    public async Task<ServiceOutcome> UpdateEmployeeAsync(Guid employeeId, UpdateEmployeeRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrWrite);
        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var emp = await db.Employees.Include(e => e.TeacherProfile).FirstOrDefaultAsync(e => e.Id == employeeId, ct);
        if (emp is null) { return ServiceOutcome.Fail(404, "EMPLOYEE_NOT_FOUND", "Not found", "Employee not found."); }
        if (!CanAccessBranch(session, emp.BranchId)) { return ServiceOutcome.Fail(403, "BRANCH_FORBIDDEN", "Denied", "No access to this branch."); }
        if (req.ReportingManagerId == employeeId)
        {
            return ServiceOutcome.Fail(400, "INVALID_MANAGER", "Invalid reporting manager", "An employee cannot be their own reporting manager.");
        }

        emp.FullName = req.FullName.Trim();
        emp.Email = req.Email.Trim().ToLowerInvariant();
        emp.Phone = req.Phone.Trim();
        emp.BranchId = req.BranchId;
        emp.DepartmentId = req.DepartmentId;
        emp.DesignationId = req.DesignationId;
        emp.ReportingManagerId = req.ReportingManagerId;
        emp.IsTeacher = req.IsTeacher;
        emp.EmploymentType = req.EmploymentType;
        emp.Status = req.Status;
        emp.Gender = req.Gender?.Trim();
        emp.DateOfBirth = req.DateOfBirth;
        emp.Address = req.Address?.Trim();
        emp.EmergencyContactName = req.EmergencyContactName?.Trim();
        emp.EmergencyContactPhone = req.EmergencyContactPhone?.Trim();
        emp.PhotoObjectKey = req.PhotoObjectKey?.Trim();
        emp.QualificationsJson = req.QualificationsJson;
        emp.UpdatedAtUtc = clock.UtcNow;

        if (req.IsTeacher)
        {
            if (emp.TeacherProfile is null)
            {
                db.TeacherProfiles.Add(new TeacherProfile
                {
                    TenantId = tenantId, EmployeeId = emp.Id,
                    Qualifications = req.Qualifications?.Trim(),
                    SubjectSpecializations = req.SubjectSpecializations?.Trim()
                });
            }
            else
            {
                emp.TeacherProfile.Qualifications = req.Qualifications?.Trim();
                emp.TeacherProfile.SubjectSpecializations = req.SubjectSpecializations?.Trim();
            }
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await cache.InvalidateEmployeeAsync(tenantId, employeeId, ct);

        await audit.RecordAsync(tenantId, emp.BranchId, session.UserId, "user", "hr.employee_updated", "employee",
            employeeId.ToString("D"), "succeeded", emp.EmployeeCode, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(new { emp.Id, emp.EmployeeCode, emp.FullName, status = emp.Status.ToString() });
    }

    public async Task<ServiceOutcome> GetEmployeeAsync(Guid employeeId, CancellationToken ct)
    {
        var (session, authErr) = CheckAuthenticated(authz);
        if (authErr is not null || session is null || !session.ActiveTenantId.HasValue)
        {
            return authErr ?? ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active tenant.");
        }
        Guid tenantId = session.ActiveTenantId.Value;

        bool canReadHr = authz.HasPermission(PermissionCodes.HrRead);
        if (canReadHr)
        {
            var cached = await cache.TryGetAsync<JsonElement?>(HrDomainRules.BuildEmployeeCacheKey(tenantId, employeeId), ct);
            if (cached.HasValue && cached.Value.ValueKind == JsonValueKind.Object)
            {
                return ServiceOutcome.Ok(cached.Value);
            }
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var e = await db.Employees.AsNoTracking()
            .Include(x => x.Department).Include(x => x.Designation)
            .Include(x => x.TeacherProfile).Include(x => x.Compensation)
            .FirstOrDefaultAsync(x => x.Id == employeeId, ct);
        if (e is null) { return ServiceOutcome.Fail(404, "EMPLOYEE_NOT_FOUND", "Not found", "Employee not found."); }

        if (!canReadHr && e.LinkedUserId != session.UserId)
        {
            return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "You may only view your own employee profile.");
        }
        if (canReadHr && !CanAccessBranch(session, e.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_FORBIDDEN", "Denied", "No access to this branch.");
        }

        // Strict masking: never store/cache/return raw bank account, IFSC, or PAN in ordinary profile responses.
        var payload = new
        {
            e.Id, e.BranchId, e.LinkedUserId, e.DepartmentId, e.DesignationId, e.ReportingManagerId,
            e.EmployeeCode, e.FullName, e.Email, e.Phone, e.Gender, e.DateOfBirth, e.Address,
            e.EmergencyContactName, e.EmergencyContactPhone, e.PhotoObjectKey, e.QualificationsJson,
            employmentType = e.EmploymentType.ToString(),
            e.IsTeacher,
            status = e.Status.ToString(),
            e.JoiningDate, e.LastWorkingDate,
            department = e.Department?.Name,
            designation = e.Designation?.Name,
            teacherProfile = e.TeacherProfile,
            compensationMasked = e.Compensation is null ? null : new
            {
                e.Compensation.Currency,
                e.Compensation.BankName,
                e.Compensation.AccountHolderName,
                maskedAccount = HrDomainRules.MaskBankAccount(e.Compensation.BankAccountLast4),
                maskedIfsc = HrDomainRules.MaskIfsc(e.Compensation.IfscLast4),
                maskedPan = HrDomainRules.MaskPan(e.Compensation.PanLast4)
            }
        };

        await cache.TrySetAsync(HrDomainRules.BuildEmployeeCacheKey(tenantId, employeeId), JsonSerializer.SerializeToElement(payload), HrCacheHelper.EmployeeTtl, ct);
        return ServiceOutcome.Ok(payload);
    }

    // ─── DOCUMENTS ──────────────────────────────────────────────────────────

    public async Task<ServiceOutcome> ListEmployeeDocumentsAsync(Guid employeeId, CancellationToken ct)
    {
        var (session, authErr) = CheckAuthenticated(authz);
        if (authErr is not null || session is null || !session.ActiveTenantId.HasValue)
        {
            return authErr ?? ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active tenant.");
        }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!authz.HasPermission(PermissionCodes.HrRead))
        {
            bool isSelf = await db.Employees.AsNoTracking().AnyAsync(e => e.Id == employeeId && e.LinkedUserId == session.UserId, ct);
            if (!isSelf) { return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Not authorized to view documents for this employee."); }
        }
        return ServiceOutcome.Ok(await db.EmployeeDocuments.AsNoTracking().Where(d => d.EmployeeId == employeeId).OrderByDescending(d => d.UploadedAtUtc).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> AddEmployeeDocumentAsync(Guid employeeId, AddEmployeeDocumentRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrWrite);
        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        bool exists = await db.Employees.AnyAsync(e => e.Id == employeeId, ct);
        if (!exists) { return ServiceOutcome.Fail(404, "EMPLOYEE_NOT_FOUND", "Not found", "Employee not found."); }

        var doc = new EmployeeDocument
        {
            TenantId = tenantId,
            EmployeeId = employeeId,
            StorageFileId = req.StorageFileId,
            DocumentType = req.DocumentType.Trim(),
            OriginalFileName = req.OriginalFileName.Trim(),
            StorageObjectKey = req.StorageObjectKey.Trim(),
            Notes = req.Notes?.Trim(),
            ExpiresOn = req.ExpiresOn,
            UploadedByUserId = session.UserId,
            UploadedAtUtc = clock.UtcNow
        };
        db.EmployeeDocuments.Add(doc);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "hr.document_attached", "employee_document",
            doc.Id.ToString("D"), "succeeded", doc.DocumentType, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/hr/employees/{employeeId}/documents", doc);
    }

    public async Task<ServiceOutcome> ListExpiringDocumentsAsync(int? days, CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.HrRead);
        if (authErr is not null) { return authErr; }
        DateOnly cutoff = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime.AddDays(Math.Clamp(days ?? 30, 1, 365)));
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.EmployeeDocuments.AsNoTracking()
            .Where(d => d.ExpiresOn != null && d.ExpiresOn <= cutoff)
            .OrderBy(d => d.ExpiresOn).Take(100).ToListAsync(ct));
    }

    // ─── BANK, TAX & COMPENSATION SECURITY (ENCRYPTED + STEP-UP REVEAL) ─────

    public async Task<ServiceOutcome> GetMaskedBankDetailsAsync(Guid employeeId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrRead);
        if (authErr is not null || session is null) { return authErr!; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var comp = await db.EmployeeCompensationRecords.AsNoTracking()
            .FirstOrDefaultAsync(c => c.EmployeeId == employeeId, ct);
        if (comp is null) { return ServiceOutcome.Ok(new { exists = false }); }

        return ServiceOutcome.Ok(new
        {
            exists = true,
            comp.Currency,
            comp.BankName,
            comp.AccountHolderName,
            maskedAccount = HrDomainRules.MaskBankAccount(comp.BankAccountLast4),
            maskedIfsc = HrDomainRules.MaskIfsc(comp.IfscLast4),
            maskedPan = HrDomainRules.MaskPan(comp.PanLast4),
            comp.UpdatedAtUtc
        });
    }

    public async Task<ServiceOutcome> UpsertCompensationAsync(Guid employeeId, UpsertCompensationRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollPrepare);
        if (authErr is not null || session is null) { return authErr!; }
        if (!authz.HasRecentStepUp(TimeSpan.FromMinutes(10)))
        {
            return ServiceOutcome.Fail(403, "STEP_UP_REQUIRED", "Step-up required", "Confirm your identity via /api/v1/auth/step-up before modifying bank or tax details.");
        }
        if (req.BaseMonthlySalary < 0)
        {
            return ServiceOutcome.Fail(400, "INVALID_SALARY", "Invalid salary", "Base monthly salary cannot be negative.");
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
        comp.AccountHolderName = req.AccountHolderName?.Trim();
        if (!string.IsNullOrWhiteSpace(req.BankAccountNumber))
        {
            string acct = req.BankAccountNumber.Trim();
            comp.EncryptedBankAccountNumber = protector.Protect(acct);
            comp.BankAccountLast4 = HrDomainRules.ExtractLast4(acct);
        }
        if (!string.IsNullOrWhiteSpace(req.IfscCode))
        {
            string ifsc = req.IfscCode.Trim().ToUpperInvariant();
            comp.EncryptedIfscCode = protector.Protect(ifsc);
            comp.IfscLast4 = HrDomainRules.ExtractLast4(ifsc);
        }
        if (!string.IsNullOrWhiteSpace(req.Pan))
        {
            string pan = req.Pan.Trim().ToUpperInvariant();
            comp.EncryptedPan = protector.Protect(pan);
            comp.PanLast4 = HrDomainRules.ExtractLast4(pan);
        }
        comp.UpdatedAtUtc = clock.UtcNow;
        comp.UpdatedByUserId = session.UserId;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await cache.InvalidateEmployeeAsync(tenantId, employeeId, ct);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "hr.compensation_updated", "employee_compensation",
            employeeId.ToString("D"), "succeeded", "step_up_verified", correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(new
        {
            updated = true,
            maskedAccount = HrDomainRules.MaskBankAccount(comp.BankAccountLast4),
            maskedIfsc = HrDomainRules.MaskIfsc(comp.IfscLast4),
            maskedPan = HrDomainRules.MaskPan(comp.PanLast4)
        });
    }

    public async Task<ServiceOutcome> RevealCompensationAsync(Guid employeeId, string? ipAddress, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrPayrollApprove);
        if (authErr is not null || session is null) { return authErr!; }
        if (!authz.HasRecentStepUp(TimeSpan.FromMinutes(10)))
        {
            return ServiceOutcome.Fail(403, "STEP_UP_REQUIRED", "Step-up required", "Step-up authentication is required to reveal unmasked bank, tax, and salary details.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var comp = await db.EmployeeCompensationRecords.AsNoTracking()
            .FirstOrDefaultAsync(c => c.TenantId == tenantId && c.EmployeeId == employeeId, ct);
        if (comp is null) { return ServiceOutcome.Fail(404, "COMPENSATION_NOT_FOUND", "Not found", "No bank/compensation record exists."); }

        db.DataAccessLogs.Add(new HrDataAccessLog
        {
            TenantId = tenantId,
            ActorUserId = session.UserId,
            EmployeeId = employeeId,
            Action = "hr.bank_details.reveal",
            IpAddress = ipAddress,
            CorrelationId = correlationId,
            OccurredAtUtc = clock.UtcNow
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "hr.compensation_revealed", "employee_compensation",
            employeeId.ToString("D"), "succeeded", "step_up_verified", correlationId, null, cancellationToken: ct);

        return ServiceOutcome.Ok(new
        {
            comp.Currency,
            comp.BaseMonthlySalary,
            comp.BankName,
            comp.AccountHolderName,
            bankAccountNumber = comp.EncryptedBankAccountNumber is null ? null : protector.Unprotect(comp.EncryptedBankAccountNumber),
            ifscCode = comp.EncryptedIfscCode is null ? null : protector.Unprotect(comp.EncryptedIfscCode),
            pan = comp.EncryptedPan is null ? null : protector.Unprotect(comp.EncryptedPan)
        });
    }

    // ─── SEPARATION ─────────────────────────────────────────────────────────

    public async Task<ServiceOutcome> InitiateSeparationAsync(Guid employeeId, InitiateSeparationRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrWrite);
        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var emp = await db.Employees.FirstOrDefaultAsync(e => e.Id == employeeId, ct);
        if (emp is null) { return ServiceOutcome.Fail(404, "EMPLOYEE_NOT_FOUND", "Not found", "Employee not found."); }
        if (!CanAccessBranch(session, emp.BranchId)) { return ServiceOutcome.Fail(403, "BRANCH_FORBIDDEN", "Denied", "No access to this branch."); }

        emp.Status = req.MarkSeparatedImmediately ? EmployeeStatus.Separated : EmployeeStatus.OnNotice;
        emp.LastWorkingDate = req.LastWorkingDate;
        emp.UpdatedAtUtc = clock.UtcNow;

        var sep = new EmployeeSeparation
        {
            TenantId = tenantId,
            EmployeeId = employeeId,
            SeparationType = req.SeparationType.Trim(),
            LastWorkingDate = req.LastWorkingDate,
            Reason = req.Reason.Trim(),
            Notes = req.Notes?.Trim(),
            Status = req.MarkSeparatedImmediately ? "Separated" : "Initiated",
            InitiatedByUserId = session.UserId,
            InitiatedAtUtc = clock.UtcNow
        };
        db.EmployeeSeparations.Add(sep);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await cache.InvalidateEmployeeAsync(tenantId, employeeId, ct);

        await audit.RecordAsync(tenantId, emp.BranchId, session.UserId, "user", "hr.separation_initiated", "employee",
            employeeId.ToString("D"), "succeeded", req.SeparationType, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/hr/employees/{employeeId}", sep);
    }
}
