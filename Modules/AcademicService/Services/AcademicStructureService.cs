using EduCare.BuildingBlocks.Abstractions.Ports;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.Modules.Academics.Contracts;
using EduCare.Modules.Academics.Domain;
using EduCare.Modules.Academics.Models;
using EduCare.Modules.Academics.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Academics.Services;

public sealed class AcademicStructureService(
    IAuthorizationPolicyContext authz,
    AcademicsDbContext db,
    IEmployeeAvailabilityPort hrService,
    IPlatformTenantPort platformPort,
    AcademicCacheHelper cache,
    IAuditEventRecorder audit,
    IClock clock)
{
    private static readonly CreateSessionValidator SessionValidator = new();
    private static readonly CreateClassValidator ClassValidator = new();
    private static readonly CreateSectionValidator SectionValidator = new();
    private static readonly CreateCourseValidator CourseValidator = new();
    private static readonly CreateBatchValidator BatchValidator = new();
    private static readonly CreateSubjectValidator SubjectValidator = new();

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException?.GetType().GetProperty("SqlState")?.GetValue(ex.InnerException) as string == "23505";

    private static string ActorName(AuthenticatedSessionSnapshot s) => s.UserId.ToString("D");

    // ─── Academic Sessions ────────────────────────────────────────────────────

    public async Task<ServiceOutcome> ListSessionsAsync(CancellationToken ct)
    {
        var (_, err) = AcademicAuthHelper.CheckReadAccess(authz);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var items = await db.AcademicSessions.AsNoTracking()
            .OrderByDescending(s => s.IsCurrent)
            .ThenByDescending(s => s.StartDate)
            .ToListAsync(ct);
        return ServiceOutcome.Ok(items);
    }

    public async Task<ServiceOutcome> GetActiveSessionAsync(CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckReadAccess(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        string cacheKey = AcademicDomainRules.BuildActiveSessionCacheKey(tenantId);

        var cached = await cache.TryGetAsync<AcademicSession>(cacheKey, ct);
        if (cached is not null)
        {
            return ServiceOutcome.Ok(cached);
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var active = await db.AcademicSessions.AsNoTracking()
            .FirstOrDefaultAsync(s => s.TenantId == tenantId && s.IsCurrent && s.IsActive, ct);

        if (active is null)
        {
            return ServiceOutcome.Fail(404, "ACTIVE_SESSION_NOT_FOUND", "No active academic session", "Activate an academic session to continue.");
        }

        await cache.TrySetAsync(cacheKey, active, AcademicCacheHelper.ActiveSessionTtl, ct);
        return ServiceOutcome.Ok(active);
    }

    public async Task<ServiceOutcome> GetSessionByIdAsync(Guid sessionId, CancellationToken ct)
    {
        var (_, err) = AcademicAuthHelper.CheckReadAccess(authz);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var item = await db.AcademicSessions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == sessionId, ct);
        return item is null
            ? ServiceOutcome.Fail(404, "SESSION_NOT_FOUND", "Not found", "Academic session not found.")
            : ServiceOutcome.Ok(item);
    }

    public async Task<ServiceOutcome> CreateSessionAsync(CreateSessionRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }

        var validation = await SessionValidator.ValidateAsync(req, ct);
        if (!validation.IsValid) { return AcademicAuthHelper.ValidationFailed(validation); }
        if (!AcademicDomainRules.IsValidDateRange(req.StartDate, req.EndDate))
        {
            return ServiceOutcome.Fail(400, "INVALID_ACADEMIC_SESSION", "Invalid dates", "End date must be after start date within supported years.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        var item = new AcademicSession
        {
            TenantId = tenantId,
            Name = req.Name.Trim(),
            StructureType = req.StructureType,
            StartDate = req.StartDate,
            EndDate = req.EndDate,
            IsCurrent = req.IsCurrent,
            IsActive = true,
            Status = req.IsCurrent ? AcademicSessionStatus.Active : AcademicSessionStatus.Planned,
            CreatedAtUtc = clock.UtcNow,
            CreatedBy = ActorName(session)
        };

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            if (req.IsCurrent)
            {
                await db.AcademicSessions
                    .Where(s => s.TenantId == tenantId && s.IsCurrent)
                    .ExecuteUpdateAsync(u => u
                        .SetProperty(s => s.IsCurrent, false)
                        .SetProperty(s => s.Status, s => s.Status == AcademicSessionStatus.Active ? AcademicSessionStatus.Planned : s.Status)
                        .SetProperty(s => s.UpdatedAtUtc, clock.UtcNow), ct);
            }

            db.AcademicSessions.Add(item);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_SESSION", "Duplicate session", $"An academic session named '{req.Name.Trim()}' already exists for {req.StructureType}.");
        }

        if (req.IsCurrent)
        {
            await cache.InvalidateActiveSessionAsync(tenantId, ct);
        }

        await audit.RecordAsync(tenantId, session.ActiveBranchId, session.UserId, "user", "academics.session.created",
            "academic_session", item.Id.ToString("D"), "success", null, string.Empty, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/sessions/{item.Id}", item);
    }

    public async Task<ServiceOutcome> UpdateSessionAsync(Guid sessionId, UpdateSessionRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }
        if (string.IsNullOrWhiteSpace(req.Name) || req.Name.Trim().Length > 64)
        {
            return ServiceOutcome.Fail(400, "INVALID_ACADEMIC_SESSION", "Invalid name", "Session name is required (max 64 chars).");
        }
        if (!AcademicDomainRules.IsValidDateRange(req.StartDate, req.EndDate))
        {
            return ServiceOutcome.Fail(400, "INVALID_ACADEMIC_SESSION", "Invalid dates", "End date must be after start date.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        AcademicSession? item;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            item = await db.AcademicSessions.FirstOrDefaultAsync(s => s.Id == sessionId, ct);
            if (item is null) { return ServiceOutcome.Fail(404, "SESSION_NOT_FOUND", "Not found", "Academic session not found."); }
            if (item.Status == AcademicSessionStatus.Closed)
            {
                return ServiceOutcome.Fail(409, "INVALID_ACADEMIC_SESSION", "Session closed", "Closed academic sessions cannot be modified.");
            }

            item.Name = req.Name.Trim();
            item.StartDate = req.StartDate;
            item.EndDate = req.EndDate;
            item.UpdatedAtUtc = clock.UtcNow;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_SESSION", "Duplicate session", "Another session with this name already exists.");
        }

        if (item.IsCurrent)
        {
            await cache.InvalidateActiveSessionAsync(tenantId, ct);
        }

        return ServiceOutcome.Ok(item);
    }

    public async Task<ServiceOutcome> ActivateSessionAsync(Guid sessionId, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var target = await db.AcademicSessions.FirstOrDefaultAsync(s => s.Id == sessionId, ct);
        if (target is null) { return ServiceOutcome.Fail(404, "SESSION_NOT_FOUND", "Not found", "Academic session not found."); }
        if (!AcademicDomainRules.CanActivateSession(target.Status))
        {
            return ServiceOutcome.Fail(409, "INVALID_ACADEMIC_SESSION", "Cannot activate closed session", "A closed academic session cannot be reactivated.");
        }

        // Deactivate current active session FIRST so the partial unique index never conflicts mid-transaction.
        await db.AcademicSessions
            .Where(s => s.TenantId == tenantId && s.IsCurrent && s.Id != sessionId)
            .ExecuteUpdateAsync(u => u
                .SetProperty(s => s.IsCurrent, false)
                .SetProperty(s => s.Status, s => s.Status == AcademicSessionStatus.Active ? AcademicSessionStatus.Planned : s.Status)
                .SetProperty(s => s.UpdatedAtUtc, clock.UtcNow), ct);

        target.IsCurrent = true;
        target.IsActive = true;
        target.Status = AcademicSessionStatus.Active;
        target.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await cache.InvalidateActiveSessionAsync(tenantId, ct);
        await audit.RecordAsync(tenantId, session.ActiveBranchId, session.UserId, "user", "academics.session.activated",
            "academic_session", target.Id.ToString("D"), "success", null, string.Empty, null, cancellationToken: ct);
        return ServiceOutcome.Ok(target);
    }

    public async Task<ServiceOutcome> CloseSessionAsync(Guid sessionId, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var target = await db.AcademicSessions.FirstOrDefaultAsync(s => s.Id == sessionId, ct);
        if (target is null) { return ServiceOutcome.Fail(404, "SESSION_NOT_FOUND", "Not found", "Academic session not found."); }
        if (!AcademicDomainRules.CanCloseSession(target.Status))
        {
            return ServiceOutcome.Fail(409, "INVALID_ACADEMIC_SESSION", "Already closed", "This academic session is already closed.");
        }

        bool wasCurrent = target.IsCurrent;
        target.IsCurrent = false;
        target.IsActive = false;
        target.Status = AcademicSessionStatus.Closed;
        target.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        if (wasCurrent)
        {
            await cache.InvalidateActiveSessionAsync(tenantId, ct);
        }

        await audit.RecordAsync(tenantId, session.ActiveBranchId, session.UserId, "user", "academics.session.closed",
            "academic_session", target.Id.ToString("D"), "success", null, string.Empty, null, cancellationToken: ct);
        return ServiceOutcome.Ok(target);
    }

    // ─── School Mode: Classes & Sections ──────────────────────────────────────

    public async Task<ServiceOutcome> ListClassesAsync(Guid? branchId, Guid? sessionId, bool? isActive, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckReadAccess(authz, branchId);
        if (err is not null || session is null) { return err!; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.Classes.AsNoTracking().AsQueryable();
        if (branchId.HasValue) { q = q.Where(c => c.BranchId == branchId.Value); }
        else if (!session.AllBranchesAllowed && AcademicAuthHelper.IsManager(session)) { q = q.Where(c => session.AllowedBranchIds.Contains(c.BranchId)); }
        if (sessionId.HasValue) { q = q.Where(c => c.AcademicSessionId == sessionId.Value); }
        if (isActive.HasValue) { q = q.Where(c => c.IsActive == isActive.Value); }

        var list = await q.OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ToListAsync(ct);
        return ServiceOutcome.Ok(list);
    }

    public async Task<ServiceOutcome> GetClassByIdAsync(Guid classId, CancellationToken ct)
    {
        var (_, err) = AcademicAuthHelper.CheckReadAccess(authz);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var item = await db.Classes.AsNoTracking().FirstOrDefaultAsync(c => c.Id == classId, ct);
        if (item is null) { return ServiceOutcome.Fail(404, "CLASS_NOT_FOUND", "Not found", "Class not found."); }
        if (!authz.HasBranchAccess(item.BranchId) && AcademicAuthHelper.IsManager(authz.CurrentSession!))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot view classes in another branch.");
        }
        return ServiceOutcome.Ok(item);
    }

    public async Task<ServiceOutcome> CreateClassAsync(CreateClassRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage, req.BranchId);
        if (err is not null || session is null) { return err!; }
        var validation = await ClassValidator.ValidateAsync(req, ct);
        if (!validation.IsValid) { return AcademicAuthHelper.ValidationFailed(validation); }

        Guid tenantId = session.ActiveTenantId!.Value;
        if (!await platformPort.BranchBelongsToTenantAsync(tenantId, req.BranchId, ct))
        {
            return ServiceOutcome.Fail(400, "BRANCH_MISMATCH", "Invalid branch", "Branch does not belong to this institution.");
        }

        var item = new SchoolClass
        {
            TenantId = tenantId,
            BranchId = req.BranchId,
            AcademicSessionId = req.AcademicSessionId,
            Code = AcademicDomainRules.NormalizeCode(req.Code),
            Name = req.Name.Trim(),
            SortOrder = req.SortOrder,
            IsActive = true,
            CreatedAtUtc = clock.UtcNow,
            CreatedBy = ActorName(session)
        };

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            bool validSession = await db.AcademicSessions.AsNoTracking().AnyAsync(s => s.Id == req.AcademicSessionId, ct);
            if (!validSession) { return ServiceOutcome.Fail(404, "SESSION_NOT_FOUND", "Not found", "Academic session not found."); }

            db.Classes.Add(item);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_CLASS", "Duplicate class", $"Class code '{item.Code}' already exists in this session.");
        }

        await audit.RecordAsync(tenantId, req.BranchId, session.UserId, "user", "academics.class.created",
            "class", item.Id.ToString("D"), "success", null, string.Empty, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/classes/{item.Id}", item);
    }

    public async Task<ServiceOutcome> UpdateClassAsync(Guid classId, UpdateClassRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name))
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Invalid class", "Code and name are required.");
        }

        SchoolClass? item;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            item = await db.Classes.FirstOrDefaultAsync(c => c.Id == classId, ct);
            if (item is null) { return ServiceOutcome.Fail(404, "CLASS_NOT_FOUND", "Not found", "Class not found."); }
            if (!authz.HasBranchAccess(item.BranchId))
            {
                return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot modify classes in another branch.");
            }

            item.Code = AcademicDomainRules.NormalizeCode(req.Code);
            item.Name = req.Name.Trim();
            item.SortOrder = req.SortOrder;
            item.IsActive = req.IsActive;
            item.UpdatedAtUtc = clock.UtcNow;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_CLASS", "Duplicate class", "Another class already uses that code in this session.");
        }

        await audit.RecordAsync(session.ActiveTenantId!.Value, item.BranchId, session.UserId, "user", "academics.class.updated",
            "class", item.Id.ToString("D"), "success", null, string.Empty, null, cancellationToken: ct);
        return ServiceOutcome.Ok(item);
    }

    public async Task<ServiceOutcome> ListSectionsAsync(Guid? classId, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckReadAccess(authz);
        if (err is not null || session is null) { return err!; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.Sections.AsNoTracking().Include(s => s.Class).AsQueryable();
        if (classId.HasValue) { q = q.Where(s => s.ClassId == classId.Value); }
        else if (!session.AllBranchesAllowed && AcademicAuthHelper.IsManager(session)) { q = q.Where(s => s.Class != null && session.AllowedBranchIds.Contains(s.Class.BranchId)); }

        var list = await q.OrderBy(s => s.Name).ToListAsync(ct);
        return ServiceOutcome.Ok(list);
    }

    public async Task<ServiceOutcome> CreateSectionAsync(CreateSectionRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }
        var validation = await SectionValidator.ValidateAsync(req, ct);
        if (!validation.IsValid) { return AcademicAuthHelper.ValidationFailed(validation); }

        Guid tenantId = session.ActiveTenantId!.Value;
        if (req.ClassTeacherEmployeeId.HasValue && !await hrService.EmployeeBelongsToTenantAsync(tenantId, req.ClassTeacherEmployeeId.Value, ct))
        {
            return ServiceOutcome.Fail(404, "EMPLOYEE_NOT_FOUND", "Teacher not found", "Selected class teacher does not belong to this institution.");
        }

        Section item;
        Guid branchId;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var cls = await db.Classes.AsNoTracking().FirstOrDefaultAsync(c => c.Id == req.ClassId, ct);
            if (cls is null) { return ServiceOutcome.Fail(404, "CLASS_NOT_FOUND", "Not found", "Parent class not found."); }
            if (!authz.HasBranchAccess(cls.BranchId))
            {
                return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot modify sections in another branch.");
            }

            if (req.RoomId.HasValue && !await db.Rooms.AsNoTracking().AnyAsync(r => r.Id == req.RoomId.Value && r.BranchId == cls.BranchId, ct))
            {
                return ServiceOutcome.Fail(400, "BRANCH_MISMATCH", "Invalid room", "Assigned room must belong to the same branch as the class.");
            }

            branchId = cls.BranchId;
            item = new Section
            {
                TenantId = tenantId,
                ClassId = req.ClassId,
                Name = req.Name.Trim().ToUpperInvariant(),
                Capacity = req.Capacity,
                RoomId = req.RoomId,
                ClassTeacherEmployeeId = req.ClassTeacherEmployeeId,
                IsActive = true,
                CreatedAtUtc = clock.UtcNow,
                CreatedBy = ActorName(session)
            };
            db.Sections.Add(item);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_SECTION", "Duplicate section", $"Section '{req.Name.Trim()}' already exists for this class.");
        }

        await audit.RecordAsync(tenantId, branchId, session.UserId, "user", "academics.section.created",
            "section", item.Id.ToString("D"), "success", null, string.Empty, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/classes/{req.ClassId}/sections", item);
    }

    public async Task<ServiceOutcome> UpdateSectionAsync(Guid sectionId, UpdateSectionRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }
        if (string.IsNullOrWhiteSpace(req.Name) || req.Capacity < 1)
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Invalid section", "Name and positive capacity are required.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        if (req.ClassTeacherEmployeeId.HasValue && !await hrService.EmployeeBelongsToTenantAsync(tenantId, req.ClassTeacherEmployeeId.Value, ct))
        {
            return ServiceOutcome.Fail(404, "EMPLOYEE_NOT_FOUND", "Teacher not found", "Selected class teacher does not belong to this institution.");
        }

        Section? item;
        Guid branchId;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            item = await db.Sections.Include(s => s.Class).FirstOrDefaultAsync(s => s.Id == sectionId, ct);
            if (item?.Class is null) { return ServiceOutcome.Fail(404, "SECTION_NOT_FOUND", "Not found", "Section not found."); }
            if (!authz.HasBranchAccess(item.Class.BranchId))
            {
                return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot modify sections in another branch.");
            }
            if (req.RoomId.HasValue && !await db.Rooms.AsNoTracking().AnyAsync(r => r.Id == req.RoomId.Value && r.BranchId == item.Class.BranchId, ct))
            {
                return ServiceOutcome.Fail(400, "BRANCH_MISMATCH", "Invalid room", "Assigned room must belong to the same branch.");
            }

            branchId = item.Class.BranchId;
            item.Name = req.Name.Trim().ToUpperInvariant();
            item.Capacity = req.Capacity;
            item.RoomId = req.RoomId;
            item.ClassTeacherEmployeeId = req.ClassTeacherEmployeeId;
            item.IsActive = req.IsActive;
            item.UpdatedAtUtc = clock.UtcNow;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_SECTION", "Duplicate section", "Another section with that name already exists in this class.");
        }

        await cache.InvalidateTimetableScopeAsync(tenantId, branchId, item.Id, null, ct);
        await audit.RecordAsync(tenantId, branchId, session.UserId, "user", "academics.section.updated",
            "section", item.Id.ToString("D"), "success", null, string.Empty, null, cancellationToken: ct);
        return ServiceOutcome.Ok(item);
    }

    // ─── Coaching Mode: Courses & Batches ─────────────────────────────────────

    public async Task<ServiceOutcome> ListCoursesAsync(Guid? branchId, Guid? sessionId, bool? isActive, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckReadAccess(authz, branchId);
        if (err is not null || session is null) { return err!; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.Courses.AsNoTracking().AsQueryable();
        if (branchId.HasValue) { q = q.Where(c => c.BranchId == branchId.Value); }
        else if (!session.AllBranchesAllowed && AcademicAuthHelper.IsManager(session)) { q = q.Where(c => session.AllowedBranchIds.Contains(c.BranchId)); }
        if (sessionId.HasValue) { q = q.Where(c => c.AcademicSessionId == sessionId.Value); }
        if (isActive.HasValue) { q = q.Where(c => c.IsActive == isActive.Value); }

        return ServiceOutcome.Ok(await q.OrderBy(c => c.Name).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> GetCourseByIdAsync(Guid courseId, CancellationToken ct)
    {
        var (_, err) = AcademicAuthHelper.CheckReadAccess(authz);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var item = await db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.Id == courseId, ct);
        return item is null
            ? ServiceOutcome.Fail(404, "COURSE_NOT_FOUND", "Not found", "Course not found.")
            : ServiceOutcome.Ok(item);
    }

    public async Task<ServiceOutcome> CreateCourseAsync(CreateCourseRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage, req.BranchId);
        if (err is not null || session is null) { return err!; }
        var validation = await CourseValidator.ValidateAsync(req, ct);
        if (!validation.IsValid) { return AcademicAuthHelper.ValidationFailed(validation); }

        Guid tenantId = session.ActiveTenantId!.Value;
        if (!await platformPort.BranchBelongsToTenantAsync(tenantId, req.BranchId, ct))
        {
            return ServiceOutcome.Fail(400, "BRANCH_MISMATCH", "Invalid branch", "Branch does not belong to this institution.");
        }

        var item = new Course
        {
            TenantId = tenantId,
            BranchId = req.BranchId,
            AcademicSessionId = req.AcademicSessionId,
            Code = AcademicDomainRules.NormalizeCode(req.Code),
            Name = req.Name.Trim(),
            Description = req.Description?.Trim(),
            DurationWeeks = req.DurationWeeks,
            IsActive = true,
            CreatedAtUtc = clock.UtcNow,
            CreatedBy = ActorName(session)
        };

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            bool validSession = await db.AcademicSessions.AsNoTracking().AnyAsync(s => s.Id == req.AcademicSessionId, ct);
            if (!validSession) { return ServiceOutcome.Fail(404, "SESSION_NOT_FOUND", "Not found", "Academic session not found."); }

            db.Courses.Add(item);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_COURSE", "Duplicate course", $"Course code '{item.Code}' already exists in this session.");
        }

        await audit.RecordAsync(tenantId, req.BranchId, session.UserId, "user", "academics.course.created",
            "course", item.Id.ToString("D"), "success", null, string.Empty, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/courses/{item.Id}", item);
    }

    public async Task<ServiceOutcome> UpdateCourseAsync(Guid courseId, UpdateCourseRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }

        Course? item;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            item = await db.Courses.FirstOrDefaultAsync(c => c.Id == courseId, ct);
            if (item is null) { return ServiceOutcome.Fail(404, "COURSE_NOT_FOUND", "Not found", "Course not found."); }
            if (!authz.HasBranchAccess(item.BranchId))
            {
                return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot modify courses in another branch.");
            }

            item.Code = AcademicDomainRules.NormalizeCode(req.Code);
            item.Name = req.Name.Trim();
            item.Description = req.Description?.Trim();
            item.DurationWeeks = req.DurationWeeks;
            item.IsActive = req.IsActive;
            item.UpdatedAtUtc = clock.UtcNow;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_COURSE", "Duplicate course", "Another course already uses that code in this session.");
        }

        await audit.RecordAsync(session.ActiveTenantId!.Value, item.BranchId, session.UserId, "user", "academics.course.updated",
            "course", item.Id.ToString("D"), "success", null, string.Empty, null, cancellationToken: ct);
        return ServiceOutcome.Ok(item);
    }

    public async Task<ServiceOutcome> ListBatchesAsync(Guid? courseId, BatchStatus? status, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckReadAccess(authz);
        if (err is not null || session is null) { return err!; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.Batches.AsNoTracking().Include(b => b.Course).AsQueryable();
        if (courseId.HasValue) { q = q.Where(b => b.CourseId == courseId.Value); }
        else if (!session.AllBranchesAllowed && AcademicAuthHelper.IsManager(session)) { q = q.Where(b => b.Course != null && session.AllowedBranchIds.Contains(b.Course.BranchId)); }
        if (status.HasValue) { q = q.Where(b => b.Status == status.Value); }

        return ServiceOutcome.Ok(await q.OrderBy(b => b.Name).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> GetBatchByIdAsync(Guid batchId, CancellationToken ct)
    {
        var (_, err) = AcademicAuthHelper.CheckReadAccess(authz);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var item = await db.Batches.AsNoTracking().Include(b => b.Course).FirstOrDefaultAsync(b => b.Id == batchId, ct);
        return item is null
            ? ServiceOutcome.Fail(404, "BATCH_NOT_FOUND", "Not found", "Batch not found.")
            : ServiceOutcome.Ok(item);
    }

    public async Task<ServiceOutcome> CreateBatchAsync(CreateBatchRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }
        var validation = await BatchValidator.ValidateAsync(req, ct);
        if (!validation.IsValid) { return AcademicAuthHelper.ValidationFailed(validation); }

        Guid tenantId = session.ActiveTenantId!.Value;
        Batch item;
        Guid branchId;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var course = await db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.Id == req.CourseId, ct);
            if (course is null) { return ServiceOutcome.Fail(404, "COURSE_NOT_FOUND", "Not found", "Parent course not found."); }
            if (!authz.HasBranchAccess(course.BranchId))
            {
                return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot manage batches in another branch.");
            }
            if (req.RoomId.HasValue && !await db.Rooms.AsNoTracking().AnyAsync(r => r.Id == req.RoomId.Value && r.BranchId == course.BranchId, ct))
            {
                return ServiceOutcome.Fail(400, "BRANCH_MISMATCH", "Invalid room", "Assigned room must belong to the same branch.");
            }

            branchId = course.BranchId;
            item = new Batch
            {
                TenantId = tenantId,
                CourseId = req.CourseId,
                Code = AcademicDomainRules.NormalizeCode(req.Code),
                Name = req.Name.Trim(),
                Capacity = req.Capacity,
                EnrolledCount = 0,
                StartDate = req.StartDate,
                EndDate = req.EndDate,
                RoomId = req.RoomId,
                Status = req.Status,
                IsActive = req.Status != BatchStatus.Archived,
                CreatedAtUtc = clock.UtcNow,
                CreatedBy = ActorName(session)
            };
            db.Batches.Add(item);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_BATCH", "Duplicate batch", $"Batch code '{req.Code.Trim()}' already exists in this course.");
        }

        await audit.RecordAsync(tenantId, branchId, session.UserId, "user", "academics.batch.created",
            "batch", item.Id.ToString("D"), "success", null, string.Empty, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/batches/{item.Id}", item);
    }

    public async Task<ServiceOutcome> UpdateBatchAsync(Guid batchId, UpdateBatchRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }
        if (!AcademicDomainRules.IsValidOptionalDateRange(req.StartDate, req.EndDate))
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Invalid dates", "Batch end date must be after start date.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        Batch? item;
        Guid branchId;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            item = await db.Batches.Include(b => b.Course).FirstOrDefaultAsync(b => b.Id == batchId, ct);
            if (item?.Course is null) { return ServiceOutcome.Fail(404, "BATCH_NOT_FOUND", "Not found", "Batch not found."); }
            if (!authz.HasBranchAccess(item.Course.BranchId))
            {
                return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot modify batches in another branch.");
            }
            if (!AcademicDomainRules.CanReduceBatchCapacity(item.EnrolledCount, req.Capacity))
            {
                return ServiceOutcome.Fail(409, "BATCH_CAPACITY_EXCEEDED", "Capacity too low",
                    $"Cannot set capacity to {req.Capacity} when {item.EnrolledCount} student(s) are already enrolled.");
            }
            if (!AcademicDomainRules.CanTransitionBatchStatus(item.Status, req.Status))
            {
                return ServiceOutcome.Fail(409, "INVALID_BATCH_STATUS", "Invalid transition",
                    $"Cannot transition batch status from {item.Status} to {req.Status}.");
            }
            if (req.RoomId.HasValue && !await db.Rooms.AsNoTracking().AnyAsync(r => r.Id == req.RoomId.Value && r.BranchId == item.Course.BranchId, ct))
            {
                return ServiceOutcome.Fail(400, "BRANCH_MISMATCH", "Invalid room", "Assigned room must belong to the same branch.");
            }

            branchId = item.Course.BranchId;
            item.Code = AcademicDomainRules.NormalizeCode(req.Code);
            item.Name = req.Name.Trim();
            item.Capacity = req.Capacity;
            item.StartDate = req.StartDate;
            item.EndDate = req.EndDate;
            item.RoomId = req.RoomId;
            item.Status = req.Status;
            item.IsActive = req.IsActive && req.Status != BatchStatus.Archived;
            item.UpdatedAtUtc = clock.UtcNow;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_BATCH", "Duplicate batch", "Another batch already uses that code in this course.");
        }

        await cache.InvalidateTimetableScopeAsync(tenantId, branchId, null, item.Id, ct);
        await audit.RecordAsync(tenantId, branchId, session.UserId, "user", "academics.batch.updated",
            "batch", item.Id.ToString("D"), "success", null, string.Empty, null, cancellationToken: ct);
        return ServiceOutcome.Ok(item);
    }

    // ─── Subjects Catalog (Shared) ────────────────────────────────────────────

    public async Task<ServiceOutcome> ListSubjectsAsync(string? search, SubjectType? subjectType, bool? isActive, CancellationToken ct)
    {
        var (_, err) = AcademicAuthHelper.CheckReadAccess(authz);
        if (err is not null) { return err; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.Subjects.AsNoTracking().AsQueryable();
        if (subjectType.HasValue) { q = q.Where(s => s.SubjectType == subjectType.Value); }
        if (isActive.HasValue) { q = q.Where(s => s.IsActive == isActive.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            string pattern = $"%{search.Trim()}%";
            q = q.Where(s => EF.Functions.ILike(s.Name, pattern) || EF.Functions.ILike(s.Code, pattern));
        }

        return ServiceOutcome.Ok(await q.OrderBy(s => s.Name).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> GetSubjectByIdAsync(Guid subjectId, CancellationToken ct)
    {
        var (_, err) = AcademicAuthHelper.CheckReadAccess(authz);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var item = await db.Subjects.AsNoTracking().FirstOrDefaultAsync(s => s.Id == subjectId, ct);
        return item is null
            ? ServiceOutcome.Fail(404, "SUBJECT_NOT_FOUND", "Not found", "Subject not found.")
            : ServiceOutcome.Ok(item);
    }

    public async Task<ServiceOutcome> CreateSubjectAsync(CreateSubjectRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }
        var validation = await SubjectValidator.ValidateAsync(req, ct);
        if (!validation.IsValid) { return AcademicAuthHelper.ValidationFailed(validation); }

        var item = new Subject
        {
            TenantId = session.ActiveTenantId!.Value,
            Code = AcademicDomainRules.NormalizeCode(req.Code),
            Name = req.Name.Trim(),
            SubjectType = req.SubjectType,
            Description = req.Description?.Trim(),
            IsActive = true,
            CreatedAtUtc = clock.UtcNow,
            CreatedBy = ActorName(session)
        };

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            db.Subjects.Add(item);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_SUBJECT", "Duplicate subject", $"Subject code '{item.Code}' already exists.");
        }

        return ServiceOutcome.Created($"/api/v1/subjects/{item.Id}", item);
    }

    public async Task<ServiceOutcome> UpdateSubjectAsync(Guid subjectId, UpdateSubjectRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }

        Subject? item;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            item = await db.Subjects.FirstOrDefaultAsync(s => s.Id == subjectId, ct);
            if (item is null) { return ServiceOutcome.Fail(404, "SUBJECT_NOT_FOUND", "Not found", "Subject not found."); }
            item.Code = AcademicDomainRules.NormalizeCode(req.Code);
            item.Name = req.Name.Trim();
            item.SubjectType = req.SubjectType;
            item.Description = req.Description?.Trim();
            item.IsActive = req.IsActive;
            item.UpdatedAtUtc = clock.UtcNow;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_SUBJECT", "Duplicate subject", "Another subject already uses that code.");
        }

        return ServiceOutcome.Ok(item);
    }

    // ─── Teacher Allocations & Workload ───────────────────────────────────────

    public async Task<ServiceOutcome> ListTeacherAllocationsAsync(
        Guid? teacherEmployeeId,
        Guid? subjectId,
        Guid? sectionId,
        Guid? batchId,
        Guid? sessionId,
        CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckReadAccess(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.TeacherAssignments.AsNoTracking().AsQueryable();

        if (AcademicAuthHelper.IsTeacherOnly(session))
        {
            Guid? linkedEmpId = await hrService.FindLinkedEmployeeIdAsync(tenantId, session.UserId, ct);
            q = q.Where(a => a.TeacherUserId == session.UserId || (linkedEmpId.HasValue && a.TeacherEmployeeId == linkedEmpId.Value));
        }

        if (teacherEmployeeId.HasValue) { q = q.Where(a => a.TeacherEmployeeId == teacherEmployeeId.Value); }
        if (subjectId.HasValue) { q = q.Where(a => a.SubjectId == subjectId.Value); }
        if (sectionId.HasValue) { q = q.Where(a => a.SectionId == sectionId.Value); }
        if (batchId.HasValue) { q = q.Where(a => a.BatchId == batchId.Value); }
        if (sessionId.HasValue) { q = q.Where(a => a.AcademicSessionId == sessionId.Value); }

        return ServiceOutcome.Ok(await q.OrderByDescending(a => a.AssignedAtUtc).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> GetTeacherWorkloadAsync(Guid teacherEmployeeId, Guid? sessionId, CancellationToken ct)
    {
        var (_, err) = AcademicAuthHelper.CheckReadAccess(authz);
        if (err is not null) { return err; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.TeacherAssignments.AsNoTracking().Where(a => a.TeacherEmployeeId == teacherEmployeeId);
        if (sessionId.HasValue) { q = q.Where(a => a.AcademicSessionId == sessionId.Value); }
        var rows = await q.ToListAsync(ct);

        int totalWeekly = rows.Sum(r => r.WeeklyPeriods);
        return ServiceOutcome.Ok(new
        {
            teacherEmployeeId,
            academicSessionId = sessionId,
            allocationCount = rows.Count,
            totalWeeklyPeriods = totalWeekly,
            maxWeeklyPeriods = AcademicDomainRules.DefaultMaxWeeklyPeriodsPerTeacher,
            remainingCapacity = Math.Max(0, AcademicDomainRules.DefaultMaxWeeklyPeriodsPerTeacher - totalWeekly)
        });
    }

    public async Task<ServiceOutcome> AssignTeacherAsync(AssignTeacherRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage, req.BranchId);
        if (err is not null || session is null) { return err!; }
        if (!AcademicDomainRules.ValidateTimetableScope(req.SectionId, req.BatchId))
        {
            return ServiceOutcome.Fail(400, "INVALID_ACADEMIC_SCOPE", "Invalid scope", "Provide exactly one of sectionId or batchId.");
        }
        if (req.WeeklyPeriods is < 0 or > 60)
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Invalid weekly periods", "Weekly periods must be between 0 and 60.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        if (!await hrService.EmployeeBelongsToTenantAsync(tenantId, req.TeacherEmployeeId, ct))
        {
            return ServiceOutcome.Fail(404, "EMPLOYEE_NOT_FOUND", "Not found", "Teacher employee not found in this tenant.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        Guid resolvedBranchId;
        Guid resolvedSessionId;

        if (req.SectionId.HasValue)
        {
            var sec = await db.Sections.AsNoTracking().Include(s => s.Class).FirstOrDefaultAsync(s => s.Id == req.SectionId.Value, ct);
            if (sec?.Class is null) { return ServiceOutcome.Fail(404, "SECTION_NOT_FOUND", "Not found", "Section not found."); }
            resolvedBranchId = sec.Class.BranchId;
            resolvedSessionId = req.AcademicSessionId ?? sec.Class.AcademicSessionId;
        }
        else
        {
            var batch = await db.Batches.AsNoTracking().Include(b => b.Course).FirstOrDefaultAsync(b => b.Id == req.BatchId!.Value, ct);
            if (batch?.Course is null) { return ServiceOutcome.Fail(404, "BATCH_NOT_FOUND", "Not found", "Batch not found."); }
            resolvedBranchId = batch.Course.BranchId;
            resolvedSessionId = req.AcademicSessionId ?? batch.Course.AcademicSessionId;
        }

        if (!authz.HasBranchAccess(resolvedBranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot manage teacher allocations for another branch.");
        }

        bool subjectExists = await db.Subjects.AsNoTracking().AnyAsync(s => s.Id == req.SubjectId && s.IsActive, ct);
        if (!subjectExists)
        {
            return ServiceOutcome.Fail(404, "SUBJECT_NOT_FOUND", "Not found", "Active subject not found.");
        }

        bool duplicate = await db.TeacherAssignments.AsNoTracking().AnyAsync(a =>
            a.TeacherEmployeeId == req.TeacherEmployeeId
            && a.SubjectId == req.SubjectId
            && a.SectionId == req.SectionId
            && a.BatchId == req.BatchId
            && a.AcademicSessionId == resolvedSessionId, ct);
        if (duplicate)
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_ALLOCATION", "Duplicate allocation", "This teacher is already allocated to this subject and class/batch for the session.");
        }

        int existingWeekly = await db.TeacherAssignments.AsNoTracking()
            .Where(a => a.TeacherEmployeeId == req.TeacherEmployeeId && a.AcademicSessionId == resolvedSessionId)
            .SumAsync(a => (int?)a.WeeklyPeriods, ct) ?? 0;

        if (existingWeekly + req.WeeklyPeriods > AcademicDomainRules.DefaultMaxWeeklyPeriodsPerTeacher)
        {
            return ServiceOutcome.Fail(409, "TEACHER_WORKLOAD_EXCEEDED", "Workload exceeded",
                $"Allocation would raise teacher workload to {existingWeekly + req.WeeklyPeriods}/{AcademicDomainRules.DefaultMaxWeeklyPeriodsPerTeacher} weekly periods.");
        }

        var assignment = new TeacherAssignment
        {
            TenantId = tenantId,
            BranchId = resolvedBranchId,
            AcademicSessionId = resolvedSessionId,
            TeacherEmployeeId = req.TeacherEmployeeId,
            TeacherUserId = req.TeacherUserId,
            SectionId = req.SectionId,
            BatchId = req.BatchId,
            SubjectId = req.SubjectId,
            WeeklyPeriods = req.WeeklyPeriods,
            IsClassTeacher = req.IsClassTeacher,
            AssignedAtUtc = clock.UtcNow,
            CreatedBy = ActorName(session)
        };

        db.TeacherAssignments.Add(assignment);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, resolvedBranchId, session.UserId, "user", "academics.allocation.created",
            "teacher_assignment", assignment.Id.ToString("D"), "success", null, string.Empty, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/teacher-allocations/{assignment.Id}", assignment);
    }

    public async Task<ServiceOutcome> UpdateTeacherAllocationAsync(Guid allocationId, UpdateTeacherAllocationRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }
        if (req.WeeklyPeriods is < 0 or > 60)
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Invalid weekly periods", "Weekly periods must be between 0 and 60.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var item = await db.TeacherAssignments.FirstOrDefaultAsync(a => a.Id == allocationId, ct);
        if (item is null) { return ServiceOutcome.Fail(404, "ALLOCATION_NOT_FOUND", "Not found", "Teacher allocation not found."); }
        if (item.BranchId.HasValue && !authz.HasBranchAccess(item.BranchId.Value))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot modify allocations in another branch.");
        }

        int otherWeekly = await db.TeacherAssignments.AsNoTracking()
            .Where(a => a.TeacherEmployeeId == item.TeacherEmployeeId && a.AcademicSessionId == item.AcademicSessionId && a.Id != item.Id)
            .SumAsync(a => (int?)a.WeeklyPeriods, ct) ?? 0;
        if (otherWeekly + req.WeeklyPeriods > AcademicDomainRules.DefaultMaxWeeklyPeriodsPerTeacher)
        {
            return ServiceOutcome.Fail(409, "TEACHER_WORKLOAD_EXCEEDED", "Workload exceeded",
                $"Allocation would raise teacher workload to {otherWeekly + req.WeeklyPeriods}/{AcademicDomainRules.DefaultMaxWeeklyPeriodsPerTeacher} weekly periods.");
        }

        item.WeeklyPeriods = req.WeeklyPeriods;
        item.IsClassTeacher = req.IsClassTeacher;
        item.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(session.ActiveTenantId!.Value, item.BranchId, session.UserId, "user", "academics.allocation.updated",
            "teacher_assignment", item.Id.ToString("D"), "success", null, string.Empty, null, cancellationToken: ct);
        return ServiceOutcome.Ok(item);
    }

    public async Task<ServiceOutcome> DeleteTeacherAllocationAsync(Guid allocationId, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var item = await db.TeacherAssignments.FirstOrDefaultAsync(a => a.Id == allocationId, ct);
        if (item is null) { return ServiceOutcome.Fail(404, "ALLOCATION_NOT_FOUND", "Not found", "Teacher allocation not found."); }
        if (item.BranchId.HasValue && !authz.HasBranchAccess(item.BranchId.Value))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot remove allocations in another branch.");
        }

        db.TeacherAssignments.Remove(item);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(session.ActiveTenantId!.Value, item.BranchId, session.UserId, "user", "academics.allocation.deleted",
            "teacher_assignment", item.Id.ToString("D"), "success", null, string.Empty, null, cancellationToken: ct);
        return ServiceOutcome.Ok(new { deleted = true, id = allocationId });
    }
}
