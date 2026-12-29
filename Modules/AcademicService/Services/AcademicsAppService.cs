using Microsoft.AspNetCore.Http;
using EduCore.BuildingBlocks.Abstractions.Ports;
using EduCore.BuildingBlocks.Security;
using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.Modules.Academics.Contracts;
using EduCore.Modules.Academics.Domain;
using EduCore.Modules.Academics.Persistence;
using EduCore.BuildingBlocks.Abstractions.Security;
using Microsoft.EntityFrameworkCore;
using EduCore.BuildingBlocks.Application.Results;
using EduCore.Modules.Academics.Models;

namespace EduCore.Modules.Academics.Services;

public sealed class AcademicsAppService(IAuthorizationPolicyContext authz, AcademicsDbContext db, IEmployeeAvailabilityPort hrService, IClock clock)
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

    public async Task<ServiceOutcome> ListSessionsAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.AcademicSessions.AsNoTracking().OrderByDescending(s => s.StartDate).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateSessionAsync(CreateSessionRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AcademicsManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }
        var item = new AcademicSession { TenantId = session.ActiveTenantId!.Value, Name = req.Name.Trim(), StructureType = req.StructureType, StartDate = req.StartDate, EndDate = req.EndDate, IsCurrent = req.IsCurrent };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.AcademicSessions.Add(item);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/academics/sessions", item);
    }

    public async Task<ServiceOutcome> ListClassesAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.Classes.AsNoTracking().OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateClassAsync(CreateClassRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AcademicsManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }
        var item = new SchoolClass { TenantId = session.ActiveTenantId!.Value, BranchId = req.BranchId, AcademicSessionId = req.AcademicSessionId, Code = req.Code.Trim().ToUpperInvariant(), Name = req.Name.Trim(), SortOrder = req.SortOrder };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Classes.Add(item);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/academics/classes", item);
    }

    public async Task<ServiceOutcome> ListSectionsAsync(Guid? classId, CancellationToken ct)
    {
        var (_, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.Sections.AsNoTracking().AsQueryable();
        if (classId.HasValue) { q = q.Where(s => s.ClassId == classId.Value); }
        return ServiceOutcome.Ok(await q.OrderBy(s => s.Name).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateSectionAsync(CreateSectionRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AcademicsManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }
        var item = new Section { TenantId = session.ActiveTenantId!.Value, ClassId = req.ClassId, Name = req.Name.Trim().ToUpperInvariant(), Capacity = Math.Max(1, req.Capacity) };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Sections.Add(item);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/academics/sections", item);
    }

    public async Task<ServiceOutcome> ListCoursesAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.Courses.AsNoTracking().OrderBy(c => c.Name).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateCourseAsync(CreateCourseRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AcademicsManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }
        var item = new Course { TenantId = session.ActiveTenantId!.Value, BranchId = req.BranchId, AcademicSessionId = req.AcademicSessionId, Code = req.Code.Trim().ToUpperInvariant(), Name = req.Name.Trim(), Description = req.Description?.Trim() };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Courses.Add(item);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/academics/courses", item);
    }

    public async Task<ServiceOutcome> ListBatchesAsync(Guid? courseId, CancellationToken ct)
    {
        var (_, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.Batches.AsNoTracking().AsQueryable();
        if (courseId.HasValue) { q = q.Where(b => b.CourseId == courseId.Value); }
        return ServiceOutcome.Ok(await q.OrderBy(b => b.Name).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateBatchAsync(CreateBatchRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AcademicsManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }
        var item = new Batch { TenantId = session.ActiveTenantId!.Value, CourseId = req.CourseId, Code = req.Code.Trim().ToUpperInvariant(), Name = req.Name.Trim(), Capacity = Math.Max(1, req.Capacity), StartDate = req.StartDate, EndDate = req.EndDate };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Batches.Add(item);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/academics/batches", item);
    }

    public async Task<ServiceOutcome> ListSubjectsAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.Subjects.AsNoTracking().OrderBy(s => s.Name).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateSubjectAsync(CreateSubjectRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AcademicsManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }
        var item = new Subject { TenantId = session.ActiveTenantId!.Value, Code = req.Code.Trim().ToUpperInvariant(), Name = req.Name.Trim() };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Subjects.Add(item);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/academics/subjects", item);
    }

    public async Task<ServiceOutcome> ListTeacherAssignmentsAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.TeacherAssignments.AsNoTracking().ToListAsync(ct));
    }

    public async Task<ServiceOutcome> AssignTeacherAsync(AssignTeacherRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AcademicsManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        if (!await hrService.EmployeeBelongsToTenantAsync(tenantId, req.TeacherEmployeeId, ct))
        {
            return ServiceOutcome.Fail( 404, "EMPLOYEE_NOT_FOUND", "Not found", "Teacher employee not found in this tenant.");
        }
        var assignment = new TeacherAssignment
        {
            TenantId = tenantId, TeacherEmployeeId = req.TeacherEmployeeId, TeacherUserId = req.TeacherUserId,
            SectionId = req.SectionId, BatchId = req.BatchId, SubjectId = req.SubjectId,
            IsClassTeacher = req.IsClassTeacher, AssignedAtUtc = clock.UtcNow
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.TeacherAssignments.Add(assignment);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/academics/teacher-assignments", assignment);
    }

    public async Task<ServiceOutcome> ListRoomsAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.Rooms.AsNoTracking().OrderBy(r => r.Name).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateRoomAsync(CreateRoomRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AcademicsManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }
        var room = new Room { TenantId = session.ActiveTenantId!.Value, BranchId = req.BranchId, Code = req.Code.Trim().ToUpperInvariant(), Name = req.Name.Trim(), Capacity = Math.Max(1, req.Capacity) };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Rooms.Add(room);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/timetable/rooms", room);
    }

    public async Task<ServiceOutcome> ListEntriesAsync(Guid? academicSessionId, CancellationToken ct)
    {
        var (_, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.TimetableEntries.AsNoTracking().AsQueryable();
        if (academicSessionId.HasValue) { q = q.Where(e => e.AcademicSessionId == academicSessionId.Value); }
        return ServiceOutcome.Ok(await q.OrderBy(e => e.DayOfWeek).ThenBy(e => e.StartTime).Take(200).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateEntryAsync(CreateTimetableEntryRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AcademicsManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }
        if (req.EndTime <= req.StartTime) { return ServiceOutcome.Fail( 400, "INVALID_TIME_RANGE", "Invalid time range", "EndTime must be after StartTime."); }
        if (req.IsOneTime && !req.SpecificDate.HasValue) { return ServiceOutcome.Fail( 400, "DATE_REQUIRED", "Date required", "One-time entries require specificDate."); }
        if (!req.IsOneTime && !req.DayOfWeek.HasValue) { return ServiceOutcome.Fail( 400, "DAY_REQUIRED", "Day required", "Recurring entries require dayOfWeek."); }

        var entry = new TimetableEntry
        {
            TenantId = session.ActiveTenantId!.Value, BranchId = req.BranchId, AcademicSessionId = req.AcademicSessionId,
            SectionId = req.SectionId, BatchId = req.BatchId, SubjectId = req.SubjectId,
            TeacherEmployeeId = req.TeacherEmployeeId, RoomId = req.RoomId, IsOneTime = req.IsOneTime,
            DayOfWeek = req.DayOfWeek, SpecificDate = req.SpecificDate, StartTime = req.StartTime,
            EndTime = req.EndTime, Status = "Draft", CreatedAtUtc = clock.UtcNow
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.TimetableEntries.Add(entry);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/timetable/entries/{entry.Id}", entry);
    }

    public async Task<ServiceOutcome> PublishEntryAsync(Guid entryId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AcademicsManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var entry = await db.TimetableEntries.FirstOrDefaultAsync(e => e.Id == entryId, ct);
        if (entry is null) { return ServiceOutcome.Fail( 404, "ENTRY_NOT_FOUND", "Not found", "Timetable entry not found."); }

        var published = await db.TimetableEntries.AsNoTracking()
            .Where(e => e.AcademicSessionId == entry.AcademicSessionId && e.Status == "Published" && e.Id != entry.Id)
            .ToListAsync(ct);

        // FR-TT-002: Strictly block publish if teacher, group, or room overlaps
        var conflicts = TimetableConflictDetector.FindConflicts(entry, published);
        if (conflicts.Count > 0)
        {
            return new ServiceOutcome(409, Body: new
            {
                status = 409,
                errorCode = "TIMETABLE_CONFLICT",
                title = "Timetable overlap detected",
                detail = $"{conflicts.Count} scheduling conflict(s) prevent publishing this entry.",
                conflicts
            });
        }

        entry.Status = "Published";
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(entry);
    }

    public async Task<ServiceOutcome> SuggestSubstitutesAsync(Guid entryId, DateOnly date, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AcademicsManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        TimetableEntry? entry;
        List<TimetableEntry> published;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            entry = await db.TimetableEntries.AsNoTracking().FirstOrDefaultAsync(e => e.Id == entryId, ct);
            if (entry is null) { return ServiceOutcome.Fail( 404, "ENTRY_NOT_FOUND", "Not found", "Timetable entry not found."); }
            published = await db.TimetableEntries.AsNoTracking()
                .Where(e => e.AcademicSessionId == entry.AcademicSessionId && e.Status == "Published").ToListAsync(ct);
        }

        var teachers = await hrService.ListActiveTeachersAsync(tenantId, entry.BranchId, ct);
        var onLeave = await hrService.GetEmployeeIdsOnApprovedLeaveAsync(tenantId, date, ct);

        var suggestions = teachers
            .Where(t => t.EmployeeId != entry.TeacherEmployeeId && !onLeave.Contains(t.EmployeeId))
            .Where(t =>
            {
                var probe = new TimetableEntry
                {
                    Id = Guid.Empty, TenantId = tenantId, BranchId = entry.BranchId,
                    AcademicSessionId = entry.AcademicSessionId, TeacherEmployeeId = t.EmployeeId,
                    IsOneTime = true, SpecificDate = date, StartTime = entry.StartTime, EndTime = entry.EndTime
                };
                return TimetableConflictDetector.FindConflicts(probe, published).Count == 0;
            })
            .Select(t => new { t.EmployeeId, t.EmployeeCode, t.FullName, t.Specializations })
            .ToList();

        return ServiceOutcome.Ok(suggestions);
    }

}
