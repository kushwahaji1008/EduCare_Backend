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

public sealed class TimetableEngineService(
    IAuthorizationPolicyContext authz,
    AcademicsDbContext db,
    IEmployeeAvailabilityPort hrService,
    IStudentEnrollmentPort studentPort,
    IPlatformTenantPort platformPort,
    AcademicCacheHelper cache,
    IAuditEventRecorder audit,
    IClock clock)
{
    private static readonly CreateTimetablePeriodValidator PeriodValidator = new();
    private static readonly CreateTimetableEntryValidator EntryValidator = new();

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException?.GetType().GetProperty("SqlState")?.GetValue(ex.InnerException) as string == "23505";

    private static string ActorName(AuthenticatedSessionSnapshot s) => s.UserId.ToString("D");

    // ─── Rooms ────────────────────────────────────────────────────────────────

    public async Task<ServiceOutcome> ListRoomsAsync(Guid? branchId, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckReadAccess(authz, branchId);
        if (err is not null || session is null) { return err!; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.Rooms.AsNoTracking().AsQueryable();
        if (branchId.HasValue) { q = q.Where(r => r.BranchId == branchId.Value); }
        else if (!session.AllBranchesAllowed && AcademicAuthHelper.IsManager(session)) { q = q.Where(r => session.AllowedBranchIds.Contains(r.BranchId)); }
        return ServiceOutcome.Ok(await q.OrderBy(r => r.Name).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateRoomAsync(CreateRoomRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage, req.BranchId);
        if (err is not null || session is null) { return err!; }
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name) || req.Capacity < 1)
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Invalid room", "Code, name, and positive capacity are required.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        if (!await platformPort.BranchBelongsToTenantAsync(tenantId, req.BranchId, ct))
        {
            return ServiceOutcome.Fail(400, "BRANCH_MISMATCH", "Invalid branch", "Branch does not belong to this institution.");
        }

        var room = new Room
        {
            TenantId = tenantId,
            BranchId = req.BranchId,
            Code = AcademicDomainRules.NormalizeCode(req.Code),
            Name = req.Name.Trim(),
            RoomType = string.IsNullOrWhiteSpace(req.RoomType) ? "Classroom" : req.RoomType.Trim(),
            Capacity = req.Capacity,
            IsActive = true,
            CreatedAtUtc = clock.UtcNow,
            CreatedBy = ActorName(session)
        };

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            db.Rooms.Add(room);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_ROOM", "Duplicate room", $"Room code '{room.Code}' already exists in this branch.");
        }

        return ServiceOutcome.Created($"/api/v1/timetable/rooms", room);
    }

    public async Task<ServiceOutcome> UpdateRoomAsync(Guid roomId, UpdateRoomRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var room = await db.Rooms.FirstOrDefaultAsync(r => r.Id == roomId, ct);
        if (room is null) { return ServiceOutcome.Fail(404, "ROOM_NOT_FOUND", "Not found", "Room not found."); }
        if (!authz.HasBranchAccess(room.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot modify rooms in another branch.");
        }

        room.Code = AcademicDomainRules.NormalizeCode(req.Code);
        room.Name = req.Name.Trim();
        room.Capacity = Math.Max(1, req.Capacity);
        room.RoomType = string.IsNullOrWhiteSpace(req.RoomType) ? "Classroom" : req.RoomType.Trim();
        room.IsActive = req.IsActive;
        room.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(room);
    }

    // ─── Timetable Periods ────────────────────────────────────────────────────

    public async Task<ServiceOutcome> ListPeriodsAsync(Guid? branchId, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckReadAccess(authz, branchId);
        if (err is not null || session is null) { return err!; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.TimetablePeriods.AsNoTracking().AsQueryable();
        if (branchId.HasValue) { q = q.Where(p => p.BranchId == branchId.Value); }
        else if (!session.AllBranchesAllowed && AcademicAuthHelper.IsManager(session)) { q = q.Where(p => session.AllowedBranchIds.Contains(p.BranchId)); }

        return ServiceOutcome.Ok(await q.OrderBy(p => p.SortOrder).ThenBy(p => p.StartTime).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreatePeriodAsync(CreateTimetablePeriodRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage, req.BranchId);
        if (err is not null || session is null) { return err!; }
        var validation = await PeriodValidator.ValidateAsync(req, ct);
        if (!validation.IsValid) { return AcademicAuthHelper.ValidationFailed(validation); }

        Guid tenantId = session.ActiveTenantId!.Value;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var existing = await db.TimetablePeriods.AsNoTracking()
                .Where(p => p.BranchId == req.BranchId && p.IsActive)
                .ToListAsync(ct);
            if (existing.Any(p => AcademicDomainRules.PeriodsOverlap(req.StartTime, req.EndTime, p.StartTime, p.EndTime)))
            {
                return ServiceOutcome.Fail(409, "INVALID_TIMETABLE_PERIOD", "Overlapping period", "This period overlaps an existing active period in the branch.");
            }

            var item = new TimetablePeriod
            {
                TenantId = tenantId,
                BranchId = req.BranchId,
                Name = req.Name.Trim(),
                SortOrder = req.SortOrder,
                StartTime = req.StartTime,
                EndTime = req.EndTime,
                IsBreak = req.IsBreak,
                IsActive = true,
                CreatedAtUtc = clock.UtcNow,
                CreatedBy = ActorName(session)
            };
            db.TimetablePeriods.Add(item);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ServiceOutcome.Created("/api/v1/timetable/periods", item);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_PERIOD", "Duplicate period order", $"Period order {req.SortOrder} already exists in this branch.");
        }
    }

    public async Task<ServiceOutcome> UpdatePeriodAsync(Guid periodId, UpdateTimetablePeriodRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }
        if (!AcademicDomainRules.IsValidTimeRange(req.StartTime, req.EndTime))
        {
            return ServiceOutcome.Fail(400, "INVALID_TIMETABLE_PERIOD", "Invalid time range", "End time must be after start time.");
        }

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var item = await db.TimetablePeriods.FirstOrDefaultAsync(p => p.Id == periodId, ct);
            if (item is null) { return ServiceOutcome.Fail(404, "PERIOD_NOT_FOUND", "Not found", "Timetable period not found."); }
            if (!authz.HasBranchAccess(item.BranchId))
            {
                return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot modify periods in another branch.");
            }

            if (req.IsActive)
            {
                var others = await db.TimetablePeriods.AsNoTracking()
                    .Where(p => p.BranchId == item.BranchId && p.IsActive && p.Id != item.Id)
                    .ToListAsync(ct);
                if (others.Any(p => AcademicDomainRules.PeriodsOverlap(req.StartTime, req.EndTime, p.StartTime, p.EndTime)))
                {
                    return ServiceOutcome.Fail(409, "INVALID_TIMETABLE_PERIOD", "Overlapping period", "Updated times overlap another active period.");
                }
            }

            item.Name = req.Name.Trim();
            item.SortOrder = req.SortOrder;
            item.StartTime = req.StartTime;
            item.EndTime = req.EndTime;
            item.IsBreak = req.IsBreak;
            item.IsActive = req.IsActive;
            item.UpdatedAtUtc = clock.UtcNow;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ServiceOutcome.Ok(item);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_PERIOD", "Duplicate period order", "Another period already uses this sort order.");
        }
    }

    public async Task<ServiceOutcome> DeletePeriodAsync(Guid periodId, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var item = await db.TimetablePeriods.FirstOrDefaultAsync(p => p.Id == periodId, ct);
        if (item is null) { return ServiceOutcome.Fail(404, "PERIOD_NOT_FOUND", "Not found", "Timetable period not found."); }
        if (!authz.HasBranchAccess(item.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot delete periods in another branch.");
        }

        bool inUse = await db.TimetableEntries.AsNoTracking().AnyAsync(e => e.PeriodId == periodId && e.Status != "Cancelled", ct);
        if (inUse)
        {
            return ServiceOutcome.Fail(409, "PERIOD_IN_USE", "Period in use", "Remove or reassign timetable entries referencing this period before deleting it.");
        }

        db.TimetablePeriods.Remove(item);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(new { deleted = true, id = periodId });
    }

    // ─── Timetable Entries & Scoped Queries (Redis Cached) ────────────────────

    public async Task<ServiceOutcome> ListEntriesAsync(
        Guid? academicSessionId,
        Guid? branchId,
        Guid? sectionId,
        Guid? batchId,
        Guid? teacherEmployeeId,
        Guid? roomId,
        DayOfWeek? dayOfWeek,
        string? status,
        CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckReadAccess(authz, branchId);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        // Serve published single-scope queries from Redis when available
        bool isManager = AcademicAuthHelper.IsManager(session);
        bool canCache = branchId.HasValue && (sectionId.HasValue ^ batchId.HasValue) && !teacherEmployeeId.HasValue && !roomId.HasValue && !dayOfWeek.HasValue
            && (!isManager || string.Equals(status, "Published", StringComparison.OrdinalIgnoreCase));

        string? scopeCacheKey = null;
        if (canCache)
        {
            string scopeType = sectionId.HasValue ? "section" : "batch";
            Guid scopeId = sectionId ?? batchId!.Value;
            scopeCacheKey = AcademicDomainRules.BuildTimetableCacheKey(tenantId, branchId!.Value, scopeType, scopeId);
        }

        // Strict resource-level scoping for Student / Parent / Teacher
        HashSet<Guid>? allowedSections = null;
        HashSet<Guid>? allowedBatches = null;
        Guid? selfTeacherEmpId = null;

        if (AcademicAuthHelper.IsStudentOnly(session) || AcademicAuthHelper.IsParentOnly(session))
        {
            var (secSet, batchSet) = await ResolveEnrolledScopeIdsAsync(tenantId, session.UserId, AcademicAuthHelper.IsParentOnly(session), ct);
            allowedSections = secSet;
            allowedBatches = batchSet;

            if ((sectionId.HasValue && !allowedSections.Contains(sectionId.Value))
                || (batchId.HasValue && !allowedBatches.Contains(batchId.Value)))
            {
                return ServiceOutcome.Fail(403, "UNAUTHORIZED_ACADEMIC_SCOPE", "Access denied", "You may only view published timetables for enrolled classes or batches.");
            }
            status = "Published";
        }
        else if (AcademicAuthHelper.IsTeacherOnly(session))
        {
            selfTeacherEmpId = await hrService.FindLinkedEmployeeIdAsync(tenantId, session.UserId, ct);
            if (selfTeacherEmpId.HasValue && teacherEmployeeId.HasValue && teacherEmployeeId != selfTeacherEmpId)
            {
                return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Teachers may only view their own timetable or allocated classes.");
            }
        }

        if (scopeCacheKey is not null && string.Equals(status, "Published", StringComparison.OrdinalIgnoreCase))
        {
            var cached = await cache.TryGetAsync<List<TimetableEntry>>(scopeCacheKey, ct);
            if (cached is not null)
            {
                return ServiceOutcome.Ok(cached);
            }
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.TimetableEntries.AsNoTracking().AsQueryable();

        if (academicSessionId.HasValue) { q = q.Where(e => e.AcademicSessionId == academicSessionId.Value); }
        if (branchId.HasValue) { q = q.Where(e => e.BranchId == branchId.Value); }
        else if (!session.AllBranchesAllowed && isManager) { q = q.Where(e => session.AllowedBranchIds.Contains(e.BranchId)); }

        if (sectionId.HasValue) { q = q.Where(e => e.SectionId == sectionId.Value); }
        if (batchId.HasValue) { q = q.Where(e => e.BatchId == batchId.Value); }
        if (teacherEmployeeId.HasValue) { q = q.Where(e => e.TeacherEmployeeId == teacherEmployeeId.Value); }
        if (roomId.HasValue) { q = q.Where(e => e.RoomId == roomId.Value); }
        if (dayOfWeek.HasValue) { q = q.Where(e => e.DayOfWeek == dayOfWeek.Value); }
        if (!string.IsNullOrWhiteSpace(status)) { q = q.Where(e => e.Status == status); }

        if (allowedSections is not null && allowedBatches is not null)
        {
            q = q.Where(e =>
                (e.SectionId.HasValue && allowedSections.Contains(e.SectionId.Value))
                || (e.BatchId.HasValue && allowedBatches.Contains(e.BatchId.Value)));
            q = q.Where(e => e.Status == "Published");
        }
        else if (AcademicAuthHelper.IsTeacherOnly(session))
        {
            if (selfTeacherEmpId.HasValue)
            {
                q = q.Where(e => e.TeacherEmployeeId == selfTeacherEmpId.Value && e.Status == "Published");
            }
            else
            {
                return ServiceOutcome.Ok(Array.Empty<TimetableEntry>());
            }
        }

        var rows = await q.OrderBy(e => e.DayOfWeek).ThenBy(e => e.StartTime).Take(500).ToListAsync(ct);

        if (scopeCacheKey is not null && string.Equals(status, "Published", StringComparison.OrdinalIgnoreCase))
        {
            await cache.TrySetAsync(scopeCacheKey, rows, AcademicCacheHelper.TimetableTtl, ct);
        }

        return ServiceOutcome.Ok(rows);
    }

    public async Task<ServiceOutcome> CreateEntryAsync(CreateTimetableEntryRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage, req.BranchId);
        if (err is not null || session is null) { return err!; }
        var validation = await EntryValidator.ValidateAsync(req, ct);
        if (!validation.IsValid) { return AcademicAuthHelper.ValidationFailed(validation); }
        if (req.IsOneTime && !req.SpecificDate.HasValue) { return ServiceOutcome.Fail(400, "DATE_REQUIRED", "Date required", "One-time entries require specificDate."); }
        if (!req.IsOneTime && !req.DayOfWeek.HasValue) { return ServiceOutcome.Fail(400, "DAY_REQUIRED", "Day required", "Recurring entries require dayOfWeek."); }

        Guid tenantId = session.ActiveTenantId!.Value;
        if (!await hrService.EmployeeBelongsToTenantAsync(tenantId, req.TeacherEmployeeId, ct))
        {
            return ServiceOutcome.Fail(404, "EMPLOYEE_NOT_FOUND", "Not found", "Teacher employee not found in this tenant.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var scopeErr = await ValidateEntryForeignKeysAsync(req.BranchId, req.AcademicSessionId, req.SectionId, req.BatchId, req.SubjectId, req.RoomId, req.PeriodId, ct);
        if (scopeErr is not null) { return scopeErr; }

        var entry = new TimetableEntry
        {
            TenantId = tenantId,
            BranchId = req.BranchId,
            AcademicSessionId = req.AcademicSessionId,
            PeriodId = req.PeriodId,
            SectionId = req.SectionId,
            BatchId = req.BatchId,
            SubjectId = req.SubjectId,
            TeacherEmployeeId = req.TeacherEmployeeId,
            RoomId = req.RoomId,
            IsOneTime = req.IsOneTime,
            DayOfWeek = req.DayOfWeek,
            SpecificDate = req.SpecificDate,
            StartTime = req.StartTime,
            EndTime = req.EndTime,
            Status = "Draft",
            CreatedAtUtc = clock.UtcNow,
            CreatedBy = ActorName(session)
        };

        db.TimetableEntries.Add(entry);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await cache.InvalidateTimetableScopeAsync(tenantId, req.BranchId, req.SectionId, req.BatchId, ct);
        await audit.RecordAsync(tenantId, req.BranchId, session.UserId, "user", "academics.timetable.entry_created",
            "timetable_entry", entry.Id.ToString("D"), "success", null, string.Empty, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/timetable/entries/{entry.Id}", entry);
    }

    public async Task<ServiceOutcome> UpdateEntryAsync(Guid entryId, UpdateTimetableEntryRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }
        if (!AcademicDomainRules.IsValidTimeRange(req.StartTime, req.EndTime))
        {
            return ServiceOutcome.Fail(400, "INVALID_TIME_RANGE", "Invalid time range", "EndTime must be after StartTime.");
        }
        Guid tenantId = session.ActiveTenantId!.Value;
        if (!await hrService.EmployeeBelongsToTenantAsync(tenantId, req.TeacherEmployeeId, ct))
        {
            return ServiceOutcome.Fail(404, "EMPLOYEE_NOT_FOUND", "Not found", "Teacher employee not found in this tenant.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var entry = await db.TimetableEntries.FirstOrDefaultAsync(e => e.Id == entryId, ct);
        if (entry is null) { return ServiceOutcome.Fail(404, "ENTRY_NOT_FOUND", "Not found", "Timetable entry not found."); }
        if (!authz.HasBranchAccess(entry.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot modify timetable entries in another branch.");
        }

        var fkErr = await ValidateEntryForeignKeysAsync(entry.BranchId, entry.AcademicSessionId, entry.SectionId, entry.BatchId, req.SubjectId, req.RoomId, req.PeriodId, ct);
        if (fkErr is not null) { return fkErr; }

        entry.PeriodId = req.PeriodId;
        entry.SubjectId = req.SubjectId;
        entry.TeacherEmployeeId = req.TeacherEmployeeId;
        entry.RoomId = req.RoomId;
        entry.IsOneTime = req.IsOneTime;
        entry.DayOfWeek = req.DayOfWeek;
        entry.SpecificDate = req.SpecificDate;
        entry.StartTime = req.StartTime;
        entry.EndTime = req.EndTime;
        entry.UpdatedAtUtc = clock.UtcNow;

        if (entry.Status == "Published")
        {
            var others = await db.TimetableEntries.AsNoTracking()
                .Where(e => e.AcademicSessionId == entry.AcademicSessionId && e.Status == "Published" && e.Id != entry.Id)
                .ToListAsync(ct);
            var conflicts = DetailedConflictDetector.FindConflicts(entry, others);
            if (conflicts.Count > 0)
            {
                return AcademicAuthHelper.ConflictProblem(conflicts, "Editing this published entry introduces scheduling conflicts.");
            }
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await cache.InvalidateTimetableScopeAsync(tenantId, entry.BranchId, entry.SectionId, entry.BatchId, ct);
        await audit.RecordAsync(tenantId, entry.BranchId, session.UserId, "user", "academics.timetable.entry_updated",
            "timetable_entry", entry.Id.ToString("D"), "success", null, string.Empty, null, cancellationToken: ct);
        return ServiceOutcome.Ok(entry);
    }

    public async Task<ServiceOutcome> DeleteEntryAsync(Guid entryId, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var entry = await db.TimetableEntries.FirstOrDefaultAsync(e => e.Id == entryId, ct);
        if (entry is null) { return ServiceOutcome.Fail(404, "ENTRY_NOT_FOUND", "Not found", "Timetable entry not found."); }
        if (!authz.HasBranchAccess(entry.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot delete entries in another branch.");
        }

        entry.Status = "Cancelled";
        entry.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await cache.InvalidateTimetableScopeAsync(session.ActiveTenantId!.Value, entry.BranchId, entry.SectionId, entry.BatchId, ct);
        await audit.RecordAsync(session.ActiveTenantId!.Value, entry.BranchId, session.UserId, "user", "academics.timetable.entry_cancelled",
            "timetable_entry", entry.Id.ToString("D"), "success", null, string.Empty, null, cancellationToken: ct);
        return ServiceOutcome.Ok(new { cancelled = true, id = entryId });
    }

    // ─── Conflict Validation & Atomic Publishing ──────────────────────────────

    public async Task<ServiceOutcome> ValidateConflictsAsync(ValidateConflictsRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage, req.BranchId);
        if (err is not null || session is null) { return err!; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var activeEntries = await db.TimetableEntries.AsNoTracking()
            .Where(e => e.AcademicSessionId == req.AcademicSessionId && e.Status != "Cancelled")
            .ToListAsync(ct);

        IReadOnlyList<DetailedTimetableConflict> conflicts;
        if (req.StartTime.HasValue && req.EndTime.HasValue && req.TeacherEmployeeId.HasValue)
        {
            var probe = new TimetableEntry
            {
                Id = req.EntryId ?? Guid.Empty,
                TenantId = session.ActiveTenantId!.Value,
                BranchId = req.BranchId,
                AcademicSessionId = req.AcademicSessionId,
                SectionId = req.SectionId,
                BatchId = req.BatchId,
                SubjectId = req.SubjectId ?? Guid.Empty,
                TeacherEmployeeId = req.TeacherEmployeeId.Value,
                RoomId = req.RoomId,
                IsOneTime = req.IsOneTime,
                DayOfWeek = req.DayOfWeek,
                SpecificDate = req.SpecificDate,
                StartTime = req.StartTime.Value,
                EndTime = req.EndTime.Value
            };
            conflicts = DetailedConflictDetector.FindConflicts(probe, activeEntries);
        }
        else
        {
            conflicts = DetailedConflictDetector.FindInternalBatchConflicts(activeEntries);
        }

        if (conflicts.Count > 0)
        {
            return AcademicAuthHelper.ConflictProblem(conflicts, $"{conflicts.Count} scheduling conflict(s) detected.");
        }

        return ServiceOutcome.Ok(new { valid = true, conflicts = Array.Empty<DetailedTimetableConflict>() });
    }

    public async Task<ServiceOutcome> PublishEntryAsync(Guid entryId, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var entry = await db.TimetableEntries.FirstOrDefaultAsync(e => e.Id == entryId, ct);
        if (entry is null) { return ServiceOutcome.Fail(404, "ENTRY_NOT_FOUND", "Not found", "Timetable entry not found."); }
        if (!authz.HasBranchAccess(entry.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot publish entries for another branch.");
        }

        var published = await db.TimetableEntries.AsNoTracking()
            .Where(e => e.AcademicSessionId == entry.AcademicSessionId && e.Status == "Published" && e.Id != entry.Id)
            .ToListAsync(ct);

        var conflicts = DetailedConflictDetector.FindConflicts(entry, published);
        if (conflicts.Count > 0)
        {
            return AcademicAuthHelper.ConflictProblem(conflicts, $"{conflicts.Count} scheduling conflict(s) prevent publishing this entry.");
        }

        entry.Status = "Published";
        entry.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await cache.InvalidateTimetableScopeAsync(session.ActiveTenantId!.Value, entry.BranchId, entry.SectionId, entry.BatchId, ct);
        await audit.RecordAsync(session.ActiveTenantId!.Value, entry.BranchId, session.UserId, "user", "academics.timetable.entry_published",
            "timetable_entry", entry.Id.ToString("D"), "success", null, string.Empty, null, cancellationToken: ct);
        return ServiceOutcome.Ok(entry);
    }

    public async Task<ServiceOutcome> PublishTimetableAsync(PublishTimetableRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage, req.BranchId);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Acquire transaction-scoped advisory lock per tenant+branch+session to serialize concurrent publishes
        long lockKey = HashCode.Combine(tenantId, req.BranchId, req.AcademicSessionId);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({lockKey})", ct);

        var draftsQuery = db.TimetableEntries
            .Where(e => e.BranchId == req.BranchId && e.AcademicSessionId == req.AcademicSessionId && e.Status == "Draft");
        if (req.SectionId.HasValue) { draftsQuery = draftsQuery.Where(e => e.SectionId == req.SectionId.Value); }
        if (req.BatchId.HasValue) { draftsQuery = draftsQuery.Where(e => e.BatchId == req.BatchId.Value); }

        var drafts = await draftsQuery.ToListAsync(ct);
        if (drafts.Count == 0)
        {
            return ServiceOutcome.Ok(new { publishedCount = 0, message = "No draft timetable entries to publish." });
        }

        var existingPublished = await db.TimetableEntries.AsNoTracking()
            .Where(e => e.AcademicSessionId == req.AcademicSessionId && e.Status == "Published")
            .ToListAsync(ct);

        var allConflicts = new List<DetailedTimetableConflict>();
        allConflicts.AddRange(DetailedConflictDetector.FindInternalBatchConflicts(drafts));
        foreach (var d in drafts)
        {
            allConflicts.AddRange(DetailedConflictDetector.FindConflicts(d, existingPublished));
        }

        if (allConflicts.Count > 0)
        {
            return AcademicAuthHelper.ConflictProblem(allConflicts,
                $"Atomic publish rejected: {allConflicts.Count} conflict(s) detected across draft and published entries.");
        }

        var now = clock.UtcNow;
        foreach (var d in drafts)
        {
            d.Status = "Published";
            d.UpdatedAtUtc = now;
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        // Invalidate every affected scope cache
        foreach (var pair in drafts.Select(d => (d.SectionId, d.BatchId)).Distinct())
        {
            await cache.InvalidateTimetableScopeAsync(tenantId, req.BranchId, pair.SectionId, pair.BatchId, ct);
        }

        await audit.RecordAsync(tenantId, req.BranchId, session.UserId, "user", "academics.timetable.published_batch",
            "academic_session", req.AcademicSessionId.ToString("D"), "success", null, string.Empty, null,
            metadataJson: $"{{\"publishedCount\":{drafts.Count}}}", cancellationToken: ct);
        return ServiceOutcome.Ok(new { publishedCount = drafts.Count });
    }

    // ─── Substitute Suggestions & Assignment ──────────────────────────────────

    public async Task<ServiceOutcome> SuggestSubstitutesAsync(
        Guid? entryId,
        DateOnly date,
        Guid? branchId,
        Guid? academicSessionId,
        Guid? periodId,
        Guid? absentTeacherEmployeeId,
        Guid? sectionId,
        Guid? batchId,
        Guid? subjectId,
        CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage, branchId);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        TimetableEntry? probeEntry;
        List<TimetableEntry> published;
        List<SubstituteAssignment> existingSubs;
        Subject? subject;
        List<TeacherAssignment> allocations;

        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            if (entryId.HasValue)
            {
                probeEntry = await db.TimetableEntries.AsNoTracking().FirstOrDefaultAsync(e => e.Id == entryId.Value, ct);
                if (probeEntry is null) { return ServiceOutcome.Fail(404, "ENTRY_NOT_FOUND", "Not found", "Timetable entry not found."); }
                if (!authz.HasBranchAccess(probeEntry.BranchId))
                {
                    return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot inspect substitutes for another branch.");
                }
            }
            else
            {
                if (!branchId.HasValue || !academicSessionId.HasValue || !absentTeacherEmployeeId.HasValue || !subjectId.HasValue)
                {
                    return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Missing query parameters",
                        "Provide entryId OR branchId, academicSessionId, absentTeacherEmployeeId, and subjectId.");
                }
                TimetablePeriod? period = periodId.HasValue
                    ? await db.TimetablePeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == periodId.Value, ct)
                    : null;
                probeEntry = new TimetableEntry
                {
                    Id = Guid.Empty,
                    TenantId = tenantId,
                    BranchId = branchId.Value,
                    AcademicSessionId = academicSessionId.Value,
                    PeriodId = periodId,
                    SectionId = sectionId,
                    BatchId = batchId,
                    SubjectId = subjectId.Value,
                    TeacherEmployeeId = absentTeacherEmployeeId.Value,
                    StartTime = period?.StartTime ?? new TimeOnly(9, 0),
                    EndTime = period?.EndTime ?? new TimeOnly(10, 0),
                    IsOneTime = true,
                    SpecificDate = date
                };
            }

            published = await db.TimetableEntries.AsNoTracking()
                .Where(e => e.AcademicSessionId == probeEntry.AcademicSessionId && e.Status == "Published")
                .ToListAsync(ct);

            existingSubs = await db.SubstituteAssignments.AsNoTracking()
                .Where(s => s.SubstitutionDate == date && s.Status == SubstituteAssignmentStatus.Assigned)
                .ToListAsync(ct);

            subject = await db.Subjects.AsNoTracking().FirstOrDefaultAsync(s => s.Id == probeEntry.SubjectId, ct);
            allocations = await db.TeacherAssignments.AsNoTracking()
                .Where(a => a.AcademicSessionId == probeEntry.AcademicSessionId)
                .ToListAsync(ct);
        }

        var teachers = await hrService.ListActiveTeachersAsync(tenantId, probeEntry.BranchId, ct);
        var onLeave = await hrService.GetEmployeeIdsOnApprovedLeaveAsync(tenantId, date, ct);

        var suggestions = new List<object>();
        foreach (var t in teachers)
        {
            if (t.EmployeeId == probeEntry.TeacherEmployeeId || onLeave.Contains(t.EmployeeId))
            {
                continue;
            }

            var probe = new TimetableEntry
            {
                Id = Guid.Empty,
                TenantId = tenantId,
                BranchId = probeEntry.BranchId,
                AcademicSessionId = probeEntry.AcademicSessionId,
                TeacherEmployeeId = t.EmployeeId,
                IsOneTime = true,
                SpecificDate = date,
                StartTime = probeEntry.StartTime,
                EndTime = probeEntry.EndTime
            };

            if (DetailedConflictDetector.FindConflicts(probe, published, existingSubs).Count > 0)
            {
                continue;
            }

            var teacherAllocs = allocations.Where(a => a.TeacherEmployeeId == t.EmployeeId).ToList();
            bool hasDirectSubject = teacherAllocs.Any(a => a.SubjectId == probeEntry.SubjectId);
            bool hasSpecMatch = subject is not null && AcademicDomainRules.HasSpecializationMatch(t.Specializations, subject.Name, subject.Code);
            bool teachesGroup = teacherAllocs.Any(a =>
                (probeEntry.SectionId.HasValue && a.SectionId == probeEntry.SectionId)
                || (probeEntry.BatchId.HasValue && a.BatchId == probeEntry.BatchId));
            int weeklyLoad = teacherAllocs.Sum(a => a.WeeklyPeriods);

            var (score, reason) = AcademicDomainRules.ScoreSubstituteCandidate(
                hasDirectSubject, hasSpecMatch, teachesGroup, weeklyLoad, AcademicDomainRules.DefaultMaxWeeklyPeriodsPerTeacher);

            suggestions.Add(new
            {
                teacherEmployeeId = t.EmployeeId,
                t.EmployeeCode,
                t.FullName,
                t.Specializations,
                subjectCompatibility = hasDirectSubject ? "Direct Allocation" : hasSpecMatch ? "Specialization Match" : "General Available",
                existingWeeklyPeriods = weeklyLoad,
                maxWeeklyPeriods = AcademicDomainRules.DefaultMaxWeeklyPeriodsPerTeacher,
                score,
                reason
            });
        }

        var ranked = suggestions
            .OrderByDescending(x => (int)x.GetType().GetProperty("score")!.GetValue(x)!)
            .ToList();

        return ServiceOutcome.Ok(ranked);
    }

    public async Task<ServiceOutcome> AssignSubstituteAsync(AssignSubstituteRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        if (!await hrService.EmployeeBelongsToTenantAsync(tenantId, req.SubstituteTeacherEmployeeId, ct))
        {
            return ServiceOutcome.Fail(404, "EMPLOYEE_NOT_FOUND", "Not found", "Substitute teacher not found in this tenant.");
        }

        var onLeave = await hrService.GetEmployeeIdsOnApprovedLeaveAsync(tenantId, req.Date, ct);
        if (onLeave.Contains(req.SubstituteTeacherEmployeeId))
        {
            return ServiceOutcome.Fail(409, "TEACHER_ON_LEAVE", "Teacher unavailable", "Selected substitute teacher has approved leave on this date.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var entry = await db.TimetableEntries.AsNoTracking().FirstOrDefaultAsync(e => e.Id == req.TimetableEntryId, ct);
        if (entry is null) { return ServiceOutcome.Fail(404, "ENTRY_NOT_FOUND", "Not found", "Timetable entry not found."); }
        if (!authz.HasBranchAccess(entry.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot assign substitutes for another branch.");
        }
        if (entry.TeacherEmployeeId == req.SubstituteTeacherEmployeeId)
        {
            return ServiceOutcome.Fail(400, "INVALID_SUBSTITUTE", "Invalid substitute", "Absent teacher cannot be assigned as their own substitute.");
        }

        var published = await db.TimetableEntries.AsNoTracking()
            .Where(e => e.AcademicSessionId == entry.AcademicSessionId && e.Status == "Published")
            .ToListAsync(ct);
        var existingSubs = await db.SubstituteAssignments.AsNoTracking()
            .Where(s => s.SubstitutionDate == req.Date && s.Status == SubstituteAssignmentStatus.Assigned)
            .ToListAsync(ct);

        var probe = new TimetableEntry
        {
            Id = Guid.Empty,
            TenantId = tenantId,
            BranchId = entry.BranchId,
            AcademicSessionId = entry.AcademicSessionId,
            TeacherEmployeeId = req.SubstituteTeacherEmployeeId,
            IsOneTime = true,
            SpecificDate = req.Date,
            StartTime = entry.StartTime,
            EndTime = entry.EndTime
        };
        var conflicts = DetailedConflictDetector.FindConflicts(probe, published, existingSubs);
        if (conflicts.Count > 0)
        {
            return AcademicAuthHelper.ConflictProblem(conflicts, "Selected substitute teacher is not free during this period.");
        }

        var sub = new SubstituteAssignment
        {
            TenantId = tenantId,
            BranchId = entry.BranchId,
            AcademicSessionId = entry.AcademicSessionId,
            TimetableEntryId = entry.Id,
            SubstitutionDate = req.Date,
            PeriodId = entry.PeriodId,
            StartTime = entry.StartTime,
            EndTime = entry.EndTime,
            AbsentTeacherEmployeeId = entry.TeacherEmployeeId,
            SubstituteTeacherEmployeeId = req.SubstituteTeacherEmployeeId,
            SectionId = entry.SectionId,
            BatchId = entry.BatchId,
            SubjectId = entry.SubjectId,
            RoomId = entry.RoomId,
            Reason = req.Reason?.Trim(),
            Status = SubstituteAssignmentStatus.Assigned,
            AssignedByUserId = session.UserId,
            CreatedAtUtc = clock.UtcNow,
            CreatedBy = ActorName(session)
        };

        db.SubstituteAssignments.Add(sub);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, entry.BranchId, session.UserId, "user", "academics.substitute.assigned",
            "substitute_assignment", sub.Id.ToString("D"), "success", null, string.Empty, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/timetable/substitutes/{sub.Id}", sub);
    }

    public async Task<ServiceOutcome> ListSubstitutesAsync(Guid? branchId, DateOnly? date, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckReadAccess(authz, branchId);
        if (err is not null || session is null) { return err!; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.SubstituteAssignments.AsNoTracking().AsQueryable();
        if (branchId.HasValue) { q = q.Where(s => s.BranchId == branchId.Value); }
        else if (!session.AllBranchesAllowed && AcademicAuthHelper.IsManager(session)) { q = q.Where(s => session.AllowedBranchIds.Contains(s.BranchId)); }
        if (date.HasValue) { q = q.Where(s => s.SubstitutionDate == date.Value); }

        return ServiceOutcome.Ok(await q.OrderByDescending(s => s.SubstitutionDate).ThenBy(s => s.StartTime).Take(200).ToListAsync(ct));
    }

    // ─── Helpers ──────────────────────────────────────────────────────────────

    private async Task<ServiceOutcome?> ValidateEntryForeignKeysAsync(
        Guid branchId, Guid sessionId, Guid? sectionId, Guid? batchId, Guid subjectId, Guid? roomId, Guid? periodId, CancellationToken ct)
    {
        if (!await db.AcademicSessions.AsNoTracking().AnyAsync(s => s.Id == sessionId && s.IsActive, ct))
        {
            return ServiceOutcome.Fail(404, "SESSION_NOT_FOUND", "Not found", "Active academic session not found.");
        }
        if (!await db.Subjects.AsNoTracking().AnyAsync(s => s.Id == subjectId && s.IsActive, ct))
        {
            return ServiceOutcome.Fail(404, "SUBJECT_NOT_FOUND", "Not found", "Active subject not found.");
        }
        if (sectionId.HasValue)
        {
            bool valid = await db.Sections.AsNoTracking().Include(s => s.Class)
                .AnyAsync(s => s.Id == sectionId.Value && s.Class != null && s.Class.BranchId == branchId, ct);
            if (!valid) { return ServiceOutcome.Fail(400, "INVALID_ACADEMIC_SCOPE", "Invalid section", "Section does not exist in this branch."); }
        }
        if (batchId.HasValue)
        {
            bool valid = await db.Batches.AsNoTracking().Include(b => b.Course)
                .AnyAsync(b => b.Id == batchId.Value && b.Course != null && b.Course.BranchId == branchId, ct);
            if (!valid) { return ServiceOutcome.Fail(400, "INVALID_ACADEMIC_SCOPE", "Invalid batch", "Batch does not exist in this branch."); }
        }
        if (roomId.HasValue && !await db.Rooms.AsNoTracking().AnyAsync(r => r.Id == roomId.Value && r.BranchId == branchId, ct))
        {
            return ServiceOutcome.Fail(400, "BRANCH_MISMATCH", "Invalid room", "Room does not exist in this branch.");
        }
        if (periodId.HasValue && !await db.TimetablePeriods.AsNoTracking().AnyAsync(p => p.Id == periodId.Value && p.BranchId == branchId, ct))
        {
            return ServiceOutcome.Fail(400, "INVALID_TIMETABLE_PERIOD", "Invalid period", "Timetable period does not exist in this branch.");
        }

        return null;
    }

    private async Task<(HashSet<Guid> Sections, HashSet<Guid> Batches)> ResolveEnrolledScopeIdsAsync(
        Guid tenantId, Guid userId, bool asGuardian, CancellationToken ct)
    {
        var enrollments = await studentPort.ListCurrentEnrollmentsForUserAsync(tenantId, userId, asGuardian, ct);
        if (enrollments.Count == 0)
        {
            return ([], []);
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var sectionSet = new HashSet<Guid>();
        var batchSet = new HashSet<Guid>();

        var sections = await db.Sections.AsNoTracking().Include(s => s.Class).Where(s => s.IsActive).ToListAsync(ct);
        var batches = await db.Batches.AsNoTracking().Include(b => b.Course).Where(b => b.IsActive).ToListAsync(ct);

        foreach (var en in enrollments)
        {
            if (!string.IsNullOrWhiteSpace(en.ClassName) && !string.IsNullOrWhiteSpace(en.SectionName))
            {
                foreach (var sec in sections.Where(s => s.Class != null
                    && s.Class.BranchId == en.BranchId
                    && string.Equals(s.Class.Name, en.ClassName, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(s.Name, en.SectionName, StringComparison.OrdinalIgnoreCase)))
                {
                    sectionSet.Add(sec.Id);
                }
            }

            if (!string.IsNullOrWhiteSpace(en.CourseName) && !string.IsNullOrWhiteSpace(en.BatchName))
            {
                foreach (var b in batches.Where(x => x.Course != null
                    && x.Course.BranchId == en.BranchId
                    && string.Equals(x.Course.Name, en.CourseName, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(x.Name, en.BatchName, StringComparison.OrdinalIgnoreCase)))
                {
                    batchSet.Add(b.Id);
                }
            }
        }

        return (sectionSet, batchSet);
    }
}
