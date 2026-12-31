using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Ports;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Application.Security;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.Modules.Attendance.Contracts;
using EduCare.Modules.Attendance.Domain;
using EduCare.Modules.Attendance.Models;
using EduCare.Modules.Attendance.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Attendance.Services;

public sealed class AttendanceAppService(
    IAuthorizationPolicyContext authz,
    AttendanceDbContext db,
    IClock clock,
    ITeacherAllocationPort teacherAllocation,
    IAuditEventRecorder audit,
    IEmployeeAvailabilityPort hrService,
    IStudentEnrollmentPort studentPort,
    IStudentRosterPort rosterPort,
    ITokenGenerator tokenGenerator,
    ISecretProtector protector,
    IPlatformTenantPort platformService,
    AttendanceCacheHelper cache,
    ScopedTenantContext tenantContext)
{
    private static readonly CreateAttendanceSessionValidator SessionValidator = new();
    private static readonly RequestCorrectionValidator CorrectionValidator = new();
    private static readonly RegisterDeviceValidator DeviceValidator = new();

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException?.GetType().GetProperty("SqlState")?.GetValue(ex.InnerException) as string == "23505";

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckAuthenticated(IAuthorizationPolicyContext ctx)
    {
        var session = ctx.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA enrollment required", "Your role requires MFA enrollment before accessing this resource.")); }
        if (!session.ActiveTenantId.HasValue) { return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant scope required", "Select an active institution tenant to perform this action.")); }
        return (session, null);
    }

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckPermission(IAuthorizationPolicyContext ctx, string permissionCode, Guid? branchId = null)
    {
        var (session, err) = CheckAuthenticated(ctx);
        if (err is not null || session is null) { return (null, err); }
        if (!ctx.HasPermission(permissionCode)) { return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'.")); }
        if (branchId.HasValue && !ctx.HasBranchAccess(branchId.Value)) { return (null, ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You are not authorized to access records for this branch.")); }
        return (session, null);
    }

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckAnyAttendanceStaffPermission(IAuthorizationPolicyContext ctx)
    {
        var (session, err) = CheckAuthenticated(ctx);
        if (err is not null || session is null) { return (null, err); }
        if (ctx.HasPermission(PermissionCodes.AttendanceMark) || ctx.HasPermission(PermissionCodes.AttendanceApprove))
        {
            return (session, null);
        }
        return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Missing required attendance permission."));
    }

    private async Task<bool> IsTeacherAllocatedAsync(Guid tenantId, Guid userId, Guid? sectionId, Guid? batchId, CancellationToken ct)
    {
        if (!sectionId.HasValue && !batchId.HasValue) { return true; }
        Guid? empId = await hrService.FindLinkedEmployeeIdAsync(tenantId, userId, ct);
        if (!empId.HasValue) { return false; }
        return await teacherAllocation.IsTeacherAllocatedAsync(tenantId, empId.Value, sectionId, batchId, null, ct);
    }

    // ─── Policy ───────────────────────────────────────────────────────────────

    public async Task<ServiceOutcome> GetPolicyAsync(CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var policy = await db.AttendancePolicies.AsNoTracking().FirstOrDefaultAsync(ct) ?? new AttendancePolicy { TenantId = session.ActiveTenantId!.Value };
        return ServiceOutcome.Ok(policy);
    }

    public async Task<ServiceOutcome> UpdatePolicyAsync(UpdateAttendancePolicyRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.AttendanceApprove);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var policy = await db.AttendancePolicies.FirstOrDefaultAsync(p => p.TenantId == tenantId, ct);
        if (policy is null) { policy = new AttendancePolicy { TenantId = tenantId }; db.AttendancePolicies.Add(policy); }
        policy.ShortageThresholdPercent = Math.Clamp(req.ShortageThresholdPercent, 1m, 100m);
        policy.CorrectionWindowDays = Math.Clamp(req.CorrectionWindowDays, 1, 90);
        policy.LatePresentWeight = Math.Clamp(req.LatePresentWeight, 0m, 1m);
        policy.HalfDayPresentWeight = Math.Clamp(req.HalfDayPresentWeight, 0m, 1m);
        policy.CountExcusedAsPresent = req.CountExcusedAsPresent;
        policy.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(policy);
    }

    // ─── Student Attendance Sessions & Roster ─────────────────────────────────

    public async Task<ServiceOutcome> ListSessionsAsync(DateOnly? date, Guid? branchId, Guid? scopeId, string? status, CancellationToken ct)
    {
        var (session, err) = CheckAnyAttendanceStaffPermission(authz);
        if (err is not null || session is null) { return err!; }
        if (branchId.HasValue && !authz.HasBranchAccess(branchId.Value))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot view attendance sessions for another branch.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.AttendanceSessions.AsNoTracking().Include(s => s.Entries).AsQueryable();
        if (branchId.HasValue) { q = q.Where(s => s.BranchId == branchId.Value); }
        else if (!session.AllBranchesAllowed) { q = q.Where(s => session.AllowedBranchIds.Contains(s.BranchId)); }
        if (date.HasValue) { q = q.Where(s => s.SessionDate == date.Value); }
        if (scopeId.HasValue) { q = q.Where(s => s.ScopeId == scopeId.Value || s.SectionId == scopeId.Value || s.BatchId == scopeId.Value); }
        if (!string.IsNullOrWhiteSpace(status))
        {
            string normalized = status.Trim().ToLowerInvariant();
            q = q.Where(s => s.Status == normalized);
        }

        var items = await q.OrderByDescending(s => s.SessionDate).ThenByDescending(s => s.CreatedAtUtc).Take(100)
            .Select(s => new
            {
                s.Id,
                s.BranchId,
                s.AcademicSessionId,
                sessionType = s.SessionType.ToString(),
                s.SessionDate,
                s.ScopeType,
                s.ScopeId,
                s.SectionId,
                s.BatchId,
                s.PeriodId,
                s.EventName,
                s.Status,
                s.IsLocked,
                s.SubmittedAtUtc,
                markedCount = s.Entries.Count,
                presentCount = s.Entries.Count(e => e.Status == AttendanceStatus.Present),
                absentCount = s.Entries.Count(e => e.Status == AttendanceStatus.Absent),
                lateCount = s.Entries.Count(e => e.Status == AttendanceStatus.Late)
            })
            .ToListAsync(ct);
        return ServiceOutcome.Ok(items);
    }

    public async Task<ServiceOutcome> CreateSessionAsync(CreateAttendanceSessionRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.AttendanceMark, req.BranchId);
        if (err is not null || session is null) { return err!; }
        var validation = await SessionValidator.ValidateAsync(req, ct);
        if (!validation.IsValid)
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Validation failed", string.Join(" ", validation.Errors.Select(e => e.ErrorMessage)));
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        string scopeType = AttendanceDomainRules.NormalizeScopeType(req.SessionType, req.ScopeType, req.SectionId, req.BatchId);
        Guid? resolvedSectionId = req.SectionId ?? (scopeType == "section" ? req.ScopeId : null);
        Guid? resolvedBatchId = req.BatchId ?? (scopeType == "batch" ? req.ScopeId : null);
        Guid? resolvedScopeId = req.ScopeId ?? resolvedSectionId ?? resolvedBatchId;

        if (!authz.HasPermission(PermissionCodes.AttendanceApprove) && (resolvedSectionId.HasValue || resolvedBatchId.HasValue))
        {
            bool assigned = await IsTeacherAllocatedAsync(tenantId, session.UserId, resolvedSectionId, resolvedBatchId, ct);
            if (!assigned)
            {
                return ServiceOutcome.Fail(403, "SESSION_NOT_ALLOCATED", "Access denied",
                    "You can only create attendance sessions for your assigned classes or batches.");
            }
        }

        var attSession = new AttendanceSession
        {
            TenantId = tenantId,
            BranchId = req.BranchId,
            AcademicSessionId = req.AcademicSessionId,
            SessionType = req.SessionType,
            SessionDate = req.SessionDate,
            ScopeType = scopeType,
            ScopeId = resolvedScopeId,
            SectionId = resolvedSectionId,
            BatchId = resolvedBatchId,
            PeriodId = req.PeriodId,
            TimetableEntryId = req.TimetableEntryId,
            EventName = req.EventName?.Trim(),
            CreatedByUserId = session.UserId,
            Status = AttendanceDomainRules.SessionDraft,
            IsLocked = false,
            CreatedAtUtc = clock.UtcNow,
            CreatedBy = session.UserId.ToString("D")
        };

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            bool duplicate = await db.AttendanceSessions.AsNoTracking().AnyAsync(s =>
                s.SessionDate == req.SessionDate
                && s.ScopeType == scopeType
                && s.ScopeId == resolvedScopeId
                && s.PeriodId == req.PeriodId, ct);
            if (duplicate)
            {
                return ServiceOutcome.Fail(409, "ATTENDANCE_SESSION_EXISTS", "Session already exists",
                    "An attendance session already exists for this date, scope, and period.");
            }

            db.AttendanceSessions.Add(attSession);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "ATTENDANCE_SESSION_EXISTS", "Session already exists",
                "An attendance session already exists for this date, scope, and period.");
        }

        return ServiceOutcome.Created($"/api/v1/attendance/students/sessions/{attSession.Id}", attSession);
    }

    public async Task<ServiceOutcome> GetSessionRosterAsync(Guid sessionId, CancellationToken ct)
    {
        var (session, err) = CheckAnyAttendanceStaffPermission(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        AttendanceSession? attSession;
        List<StudentAttendance> existingMarks;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            attSession = await db.AttendanceSessions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == sessionId, ct);
            if (attSession is null) { return ServiceOutcome.Fail(404, "SESSION_NOT_FOUND", "Not found", "Attendance session not found."); }
            if (!authz.HasBranchAccess(attSession.BranchId))
            {
                return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot access rosters in another branch.");
            }
            existingMarks = await db.StudentAttendances.AsNoTracking().Where(a => a.AttendanceSessionId == sessionId).ToListAsync(ct);
        }

        if (!authz.HasPermission(PermissionCodes.AttendanceApprove) && (attSession.SectionId.HasValue || attSession.BatchId.HasValue))
        {
            if (!await IsTeacherAllocatedAsync(tenantId, session.UserId, attSession.SectionId, attSession.BatchId, ct))
            {
                return ServiceOutcome.Fail(403, "SESSION_NOT_ALLOCATED", "Access denied", "You are not allocated to this section or batch.");
            }
        }

        var markMap = existingMarks.ToDictionary(m => m.StudentId);
        IReadOnlyList<StudentRosterItemPortDto> roster = [];
        if (attSession.ScopeId.HasValue && (attSession.ScopeType == "section" || attSession.ScopeType == "batch"))
        {
            roster = await rosterPort.ListStudentsForScopeAsync(tenantId, attSession.BranchId, attSession.ScopeType, attSession.ScopeId.Value, ct);
        }

        var merged = new List<object>();
        var seenIds = new HashSet<Guid>();
        foreach (var student in roster)
        {
            seenIds.Add(student.StudentId);
            markMap.TryGetValue(student.StudentId, out var mark);
            merged.Add(new
            {
                studentId = student.StudentId,
                student.AdmissionNumber,
                student.RollNumber,
                student.FullName,
                student.PhotoObjectKey,
                recordId = mark?.Id,
                status = mark?.Status.ToString(),
                remarks = mark?.Remarks,
                source = mark?.Source
            });
        }

        foreach (var orphan in existingMarks.Where(m => !seenIds.Contains(m.StudentId)))
        {
            merged.Add(new
            {
                studentId = orphan.StudentId,
                admissionNumber = orphan.StudentId.ToString("N")[..8].ToUpperInvariant(),
                rollNumber = (string?)null,
                fullName = $"Student {orphan.StudentId.ToString("N")[..6]}",
                photoObjectKey = (string?)null,
                recordId = (Guid?)orphan.Id,
                status = orphan.Status.ToString(),
                remarks = orphan.Remarks,
                source = orphan.Source
            });
        }

        return ServiceOutcome.Ok(new
        {
            session = new
            {
                attSession.Id,
                attSession.BranchId,
                attSession.SessionDate,
                attSession.ScopeType,
                attSession.ScopeId,
                attSession.PeriodId,
                attSession.Status,
                attSession.IsLocked
            },
            roster = merged
        });
    }

    public async Task<ServiceOutcome> MarkStudentAttendanceAsync(Guid sessionId, MarkAttendanceRequest req, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.AttendanceMark);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        if (req.Entries.Select(e => e.StudentId).Distinct().Count() != req.Entries.Count)
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_ATTENDANCE", "Duplicate entry", "Duplicate student entries inside one request are not allowed.");
        }

        AttendanceSession? attSession;
        await using (var readTx = await db.Database.BeginTransactionAsync(ct))
        {
            attSession = await db.AttendanceSessions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == sessionId, ct);
        }
        if (attSession is null) { return ServiceOutcome.Fail(404, "SESSION_NOT_FOUND", "Not found", "Attendance session not found."); }
        if (!authz.HasBranchAccess(attSession.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot mark attendance for another branch.");
        }
        if (!AttendanceDomainRules.CanDirectlyEditSession(attSession.Status, attSession.IsLocked))
        {
            return ServiceOutcome.Fail(409, "SESSION_LOCKED", "Session locked", "Locked attendance sessions require an approval-gated correction request.");
        }

        if (!authz.HasPermission(PermissionCodes.AttendanceApprove) && (attSession.SectionId.HasValue || attSession.BatchId.HasValue))
        {
            if (!await IsTeacherAllocatedAsync(tenantId, session.UserId, attSession.SectionId, attSession.BatchId, ct))
            {
                return ServiceOutcome.Fail(403, "SESSION_NOT_ALLOCATED", "Access denied", "You are not allocated to mark attendance for this section or batch.");
            }
        }

        DateTimeOffset now = clock.UtcNow;
        var absentStudentIds = new List<Guid>();
        var shortageAlerts = new List<object>();
        AttendancePolicy policy;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var trackedSession = await db.AttendanceSessions.FirstAsync(s => s.Id == sessionId, ct);
        policy = await db.AttendancePolicies.AsNoTracking().FirstOrDefaultAsync(ct) ?? new AttendancePolicy { TenantId = tenantId };

        var studentIds = req.Entries.Select(e => e.StudentId).ToArray();
        var existingRows = await db.StudentAttendances
            .Where(a => a.AttendanceSessionId == sessionId && studentIds.Contains(a.StudentId))
            .ToDictionaryAsync(a => a.StudentId, ct);

        foreach (var entry in req.Entries)
        {
            if (existingRows.TryGetValue(entry.StudentId, out var existing))
            {
                existing.Status = entry.Status;
                existing.Remarks = entry.Remarks?.Trim();
                existing.MarkedByUserId = session.UserId;
                existing.UpdatedAtUtc = now;
            }
            else
            {
                db.StudentAttendances.Add(new StudentAttendance
                {
                    TenantId = tenantId,
                    AttendanceSessionId = sessionId,
                    StudentId = entry.StudentId,
                    Status = entry.Status,
                    Remarks = entry.Remarks?.Trim(),
                    MarkedByUserId = session.UserId,
                    Source = "manual",
                    MarkedAtUtc = now
                });
            }

            if (entry.Status == AttendanceStatus.Absent)
            {
                absentStudentIds.Add(entry.StudentId);
            }
        }

        if (req.Submit || req.Lock)
        {
            trackedSession.Status = req.Lock ? AttendanceDomainRules.SessionLocked : AttendanceDomainRules.SessionSubmitted;
            trackedSession.SubmittedAtUtc ??= now;
            trackedSession.IsLocked = req.Lock;
            trackedSession.UpdatedAtUtc = now;
        }

        await db.SaveChangesAsync(ct);

        if (req.Submit && absentStudentIds.Count > 0)
        {
            var history = await db.StudentAttendances.AsNoTracking()
                .Where(a => absentStudentIds.Contains(a.StudentId))
                .Select(a => new { a.StudentId, a.Status })
                .ToListAsync(ct);

            foreach (var group in history.GroupBy(h => h.StudentId))
            {
                var summary = AttendanceSummaryCalculator.Calculate(
                    group.Select(x => x.Status).ToList(),
                    policy.ShortageThresholdPercent,
                    policy.LatePresentWeight,
                    policy.HalfDayPresentWeight,
                    policy.CountExcusedAsPresent);
                if (summary.IsBelowThreshold)
                {
                    shortageAlerts.Add(new { studentId = group.Key, summary.WeightedPercentage, threshold = policy.ShortageThresholdPercent });
                }
            }
        }

        await tx.CommitAsync(ct);

        // Invalidate cached summaries for updated students
        foreach (var sid in studentIds)
        {
            await cache.InvalidateStudentSummaryAsync(tenantId, sid, attSession.AcademicSessionId, ct);
        }

        await audit.RecordAsync(tenantId, attSession.BranchId, session.UserId, "user",
            "attendance.marked", "attendance_session", sessionId.ToString("D"), "succeeded",
            $"{req.Entries.Count} record(s), status={trackedSession.Status}", correlationId, null,
            outboxEventType: "AttendanceMarked",
            outboxPayloadJson: JsonSerializer.Serialize(new { tenantId, sessionId, branchId = attSession.BranchId, count = req.Entries.Count, status = trackedSession.Status }),
            cancellationToken: ct);

        if (req.Submit && absentStudentIds.Count > 0)
        {
            await audit.RecordAsync(tenantId, attSession.BranchId, session.UserId, "user",
                "attendance.absent_detected", "attendance_session", sessionId.ToString("D"), "succeeded",
                $"{absentStudentIds.Count} absent", correlationId, null,
                outboxEventType: "StudentAbsentDetected",
                outboxPayloadJson: JsonSerializer.Serialize(new { tenantId, sessionId, date = attSession.SessionDate, studentIds = absentStudentIds }),
                cancellationToken: ct);
        }

        if (shortageAlerts.Count > 0)
        {
            await audit.RecordAsync(tenantId, attSession.BranchId, session.UserId, "user",
                "attendance.shortage_alert", "attendance_session", sessionId.ToString("D"), "succeeded",
                $"{shortageAlerts.Count} shortage alert(s)", correlationId, null,
                outboxEventType: "AttendanceShortageAlert",
                outboxPayloadJson: JsonSerializer.Serialize(new { tenantId, sessionId, alerts = shortageAlerts }),
                cancellationToken: ct);
        }

        return ServiceOutcome.Ok(new
        {
            sessionId,
            status = trackedSession.Status,
            isLocked = trackedSession.IsLocked,
            markedCount = req.Entries.Count,
            absentCount = absentStudentIds.Count,
            shortageAlertsCount = shortageAlerts.Count
        });
    }

    public async Task<ServiceOutcome> LockSessionAsync(Guid sessionId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.AttendanceApprove);
        if (err is not null || session is null) { return err!; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var attSession = await db.AttendanceSessions.FirstOrDefaultAsync(s => s.Id == sessionId, ct);
        if (attSession is null) { return ServiceOutcome.Fail(404, "SESSION_NOT_FOUND", "Not found", "Attendance session not found."); }
        if (!authz.HasBranchAccess(attSession.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot lock sessions in another branch.");
        }

        attSession.Status = AttendanceDomainRules.SessionLocked;
        attSession.IsLocked = true;
        attSession.SubmittedAtUtc ??= clock.UtcNow;
        attSession.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(new { attSession.Id, attSession.Status, attSession.IsLocked });
    }

    // ─── Summaries & Shortages (Redis Cached) ─────────────────────────────────

    public async Task<ServiceOutcome> GetStudentSummaryAsync(Guid studentId, Guid? academicSessionId, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        bool isStaffReader = authz.HasPermission(PermissionCodes.AttendanceMark)
            || authz.HasPermission(PermissionCodes.AttendanceApprove)
            || authz.HasPermission(PermissionCodes.StudentsRead);
        if (!isStaffReader)
        {
            Guid? selfStudentId = await studentPort.FindLinkedStudentIdAsync(tenantId, session.UserId, ct);
            bool isSelf = selfStudentId == studentId;
            bool isLinkedGuardian = !isSelf && await studentPort.CanUserAccessStudentAspectAsync(tenantId, session.UserId, studentId, "attendance", ct);
            if (!isSelf && !isLinkedGuardian)
            {
                return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "You may only view your own or linked child's attendance summary.");
            }
        }

        string key = AttendanceDomainRules.BuildSummaryCacheKey(tenantId, studentId, academicSessionId);
        var cached = await cache.TryGetAsync<AttendanceSummaryResult>(key, ct);
        if (cached is not null)
        {
            return ServiceOutcome.Ok(cached);
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var policy = await db.AttendancePolicies.AsNoTracking().FirstOrDefaultAsync(ct) ?? new AttendancePolicy();
        var q = db.StudentAttendances.AsNoTracking().Include(a => a.Session).Where(a => a.StudentId == studentId);
        if (academicSessionId.HasValue) { q = q.Where(a => a.Session != null && a.Session.AcademicSessionId == academicSessionId.Value); }

        var statuses = await q.Select(a => a.Status).ToListAsync(ct);
        var result = AttendanceSummaryCalculator.Calculate(statuses, policy.ShortageThresholdPercent, policy.LatePresentWeight, policy.HalfDayPresentWeight, policy.CountExcusedAsPresent);
        await cache.TrySetAsync(key, result, AttendanceCacheHelper.SummaryTtl, ct);
        return ServiceOutcome.Ok(result);
    }

    public async Task<ServiceOutcome> ListStudentsSummaryAsync(Guid? branchId, Guid? scopeId, bool onlyShortages, CancellationToken ct)
    {
        var (session, err) = CheckAnyAttendanceStaffPermission(authz);
        if (err is not null || session is null) { return err!; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var policy = await db.AttendancePolicies.AsNoTracking().FirstOrDefaultAsync(ct) ?? new AttendancePolicy();
        var q = db.StudentAttendances.AsNoTracking().Include(a => a.Session).AsQueryable();
        if (branchId.HasValue) { q = q.Where(a => a.Session != null && a.Session.BranchId == branchId.Value); }
        else if (!session.AllBranchesAllowed) { q = q.Where(a => a.Session != null && session.AllowedBranchIds.Contains(a.Session.BranchId)); }
        if (scopeId.HasValue) { q = q.Where(a => a.Session != null && (a.Session.ScopeId == scopeId.Value || a.Session.SectionId == scopeId.Value || a.Session.BatchId == scopeId.Value)); }

        var records = await q.Select(a => new { a.StudentId, a.Status }).ToListAsync(ct);
        var list = records.GroupBy(r => r.StudentId)
            .Select(g => new
            {
                studentId = g.Key,
                summary = AttendanceSummaryCalculator.Calculate(g.Select(x => x.Status).ToList(), policy.ShortageThresholdPercent, policy.LatePresentWeight, policy.HalfDayPresentWeight, policy.CountExcusedAsPresent)
            })
            .Where(x => !onlyShortages || x.summary.IsBelowThreshold)
            .OrderBy(x => x.summary.WeightedPercentage)
            .ToList();

        return ServiceOutcome.Ok(new { thresholdPercent = policy.ShortageThresholdPercent, items = list, shortages = list.Where(x => x.summary.IsBelowThreshold).ToList() });
    }

    public Task<ServiceOutcome> ListShortagesAsync(CancellationToken ct) =>
        ListStudentsSummaryAsync(null, null, onlyShortages: true, ct);

    // ─── Approval-Gated Corrections ───────────────────────────────────────────

    public async Task<ServiceOutcome> ListCorrectionsAsync(string? status, CancellationToken ct)
    {
        var (_, err) = CheckAnyAttendanceStaffPermission(authz);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.AttendanceCorrections.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status))
        {
            string normalized = status.Trim();
            q = q.Where(c => EF.Functions.ILike(c.Status, normalized));
        }
        return ServiceOutcome.Ok(await q.OrderByDescending(c => c.RequestedAtUtc).Take(100).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> RequestCorrectionAsync(RequestCorrectionRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.AttendanceMark);
        if (err is not null || session is null) { return err!; }
        var validation = await CorrectionValidator.ValidateAsync(req, ct);
        if (!validation.IsValid)
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Validation failed", string.Join(" ", validation.Errors.Select(e => e.ErrorMessage)));
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var record = await db.StudentAttendances.Include(a => a.Session).FirstOrDefaultAsync(a => a.Id == req.StudentAttendanceId, ct);
        if (record is null) { return ServiceOutcome.Fail(404, "ATTENDANCE_NOT_FOUND", "Not found", "Attendance entry not found."); }

        var correction = new AttendanceCorrection
        {
            TenantId = tenantId,
            StudentAttendanceId = record.Id,
            StudentId = record.StudentId,
            RequestedByUserId = session.UserId,
            BeforeStatus = record.Status,
            AfterStatus = req.AfterStatus,
            BeforeRemarks = record.Remarks,
            AfterRemarks = req.AfterRemarks?.Trim(),
            Reason = req.Reason.Trim(),
            Status = "Pending",
            RequestedAtUtc = clock.UtcNow
        };
        db.AttendanceCorrections.Add(correction);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/attendance/corrections", correction);
    }

    public async Task<ServiceOutcome> DecideCorrectionAsync(Guid correctionId, DecideCorrectionRequest req, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.AttendanceApprove);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var corr = await db.AttendanceCorrections.Include(c => c.StudentAttendance!).ThenInclude(a => a.Session)
            .FirstOrDefaultAsync(c => c.Id == correctionId, ct);
        if (corr is null) { return ServiceOutcome.Fail(404, "CORRECTION_NOT_FOUND", "Not found", "Correction request not found."); }
        if (!string.Equals(corr.Status, "Pending", StringComparison.OrdinalIgnoreCase))
        {
            return ServiceOutcome.Fail(409, "CORRECTION_ALREADY_DECIDED", "Already decided", $"This correction request was already marked '{corr.Status}'.");
        }
        if (corr.RequestedByUserId == session.UserId)
        {
            return ServiceOutcome.Fail(403, "SELF_APPROVAL_DENIED", "Denied", "Requestor cannot approve their own attendance correction.");
        }

        corr.Status = req.Approve ? "Approved" : "Rejected";
        corr.ApproverUserId = session.UserId;
        corr.ApproverRemarks = req.Remarks?.Trim();
        corr.DecidedAtUtc = clock.UtcNow;

        Guid? affectedStudentId = corr.StudentId ?? corr.StudentAttendance?.StudentId;
        Guid? affectedSessionId = corr.StudentAttendance?.Session?.AcademicSessionId;
        if (req.Approve && corr.StudentAttendance is not null)
        {
            corr.StudentAttendance.Status = corr.AfterStatus;
            corr.StudentAttendance.Remarks = corr.AfterRemarks;
            corr.StudentAttendance.Source = "correction";
            corr.StudentAttendance.UpdatedAtUtc = clock.UtcNow;
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        if (affectedStudentId.HasValue)
        {
            await cache.InvalidateStudentSummaryAsync(tenantId, affectedStudentId.Value, affectedSessionId, ct);
        }

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "attendance.correction_decided", "attendance_correction",
            correctionId.ToString("D"), "succeeded", $"{corr.BeforeStatus} -> {corr.AfterStatus} ({corr.Status})", correlationId, null,
            JsonSerializer.Serialize(new
            {
                previous_status = corr.BeforeStatus.ToString(),
                requested_status = corr.AfterStatus.ToString(),
                decision_status = corr.Status,
                corr.BeforeRemarks,
                corr.AfterRemarks,
                corr.Reason,
                corr.ApproverRemarks
            }),
            cancellationToken: ct);

        return ServiceOutcome.Ok(new { corr.Id, corr.Status, before = corr.BeforeStatus.ToString(), after = corr.AfterStatus.ToString() });
    }

    // ─── Staff Check-In / Check-Out & Payroll Summary ─────────────────────────

    public async Task<ServiceOutcome> ListEmployeeAttendanceAsync(DateOnly? date, CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.HrRead);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.EmployeeAttendances.AsNoTracking().AsQueryable();
        if (date.HasValue) { q = q.Where(e => e.WorkDate == date.Value); }
        return ServiceOutcome.Ok(await q.OrderByDescending(e => e.WorkDate).Take(200).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> EmployeeCheckInAsync(EmployeePunchRequest req, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        Guid employeeId = req.EmployeeId ?? (await hrService.FindLinkedEmployeeIdAsync(tenantId, session.UserId, ct) ?? Guid.Empty);
        if (employeeId == Guid.Empty)
        {
            return ServiceOutcome.Fail(404, "EMPLOYEE_NOT_FOUND", "Employee not linked", "No employee profile is linked to your account.");
        }

        if (req.EmployeeId.HasValue && !authz.HasPermission(PermissionCodes.HrWrite) && !authz.HasPermission(PermissionCodes.AttendanceApprove))
        {
            Guid? selfEmp = await hrService.FindLinkedEmployeeIdAsync(tenantId, session.UserId, ct);
            if (selfEmp != req.EmployeeId.Value)
            {
                return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "You may only record your own check-in.");
            }
        }

        DateOnly workDate = req.WorkDate ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var onLeave = await hrService.GetEmployeeIdsOnApprovedLeaveAsync(tenantId, workDate, ct);
        bool isLeave = onLeave.Contains(employeeId);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var rec = await db.EmployeeAttendances.FirstOrDefaultAsync(e => e.EmployeeId == employeeId && e.WorkDate == workDate, ct);
        if (rec is null)
        {
            rec = new EmployeeAttendance { TenantId = tenantId, BranchId = req.BranchId, EmployeeId = employeeId, WorkDate = workDate };
            db.EmployeeAttendances.Add(rec);
        }

        rec.CheckedInAtUtc ??= clock.UtcNow;
        rec.LateMinutes = Math.Max(0, req.LateMinutes);
        rec.IsOnApprovedLeave = isLeave;
        rec.Status = AttendanceDomainRules.ResolveEmployeeCheckInStatus(rec.LateMinutes, isLeave);
        rec.Source = string.IsNullOrWhiteSpace(req.Source) ? "web" : req.Source.Trim().ToLowerInvariant();
        rec.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(rec);
    }

    public async Task<ServiceOutcome> EmployeeCheckOutAsync(EmployeePunchRequest req, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        Guid employeeId = req.EmployeeId ?? (await hrService.FindLinkedEmployeeIdAsync(tenantId, session.UserId, ct) ?? Guid.Empty);
        if (employeeId == Guid.Empty)
        {
            return ServiceOutcome.Fail(404, "EMPLOYEE_NOT_FOUND", "Employee not linked", "No employee profile is linked to your account.");
        }

        DateOnly workDate = req.WorkDate ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var rec = await db.EmployeeAttendances.FirstOrDefaultAsync(e => e.EmployeeId == employeeId && e.WorkDate == workDate, ct);
        if (rec is null)
        {
            rec = new EmployeeAttendance { TenantId = tenantId, BranchId = req.BranchId, EmployeeId = employeeId, WorkDate = workDate };
            db.EmployeeAttendances.Add(rec);
        }

        rec.CheckedOutAtUtc = clock.UtcNow;
        rec.EarlyLeaveMinutes = Math.Max(0, req.EarlyLeaveMinutes);
        rec.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(rec);
    }

    public async Task<ServiceOutcome> GetEmployeesSummaryAsync(DateOnly? fromDate, DateOnly? toDate, Guid? branchId, CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.HrRead);
        if (err is not null) { return err; }

        DateOnly start = fromDate ?? new DateOnly(clock.UtcNow.Year, clock.UtcNow.Month, 1);
        DateOnly end = toDate ?? start.AddMonths(1).AddDays(-1);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.EmployeeAttendances.AsNoTracking().Where(e => e.WorkDate >= start && e.WorkDate <= end);
        if (branchId.HasValue) { q = q.Where(e => e.BranchId == branchId.Value); }
        var rows = await q.ToListAsync(ct);

        var summary = rows.GroupBy(r => r.EmployeeId)
            .Select(g => new
            {
                employeeId = g.Key,
                daysLogged = g.Count(),
                presentDays = g.Count(x => x.Status == AttendanceStatus.Present),
                lateDays = g.Count(x => x.Status == AttendanceStatus.Late),
                halfDays = g.Count(x => x.Status == AttendanceStatus.HalfDay),
                absentDays = g.Count(x => x.Status == AttendanceStatus.Absent),
                leaveDays = g.Count(x => x.Status == AttendanceStatus.Leave || x.IsOnApprovedLeave),
                totalLateMinutes = g.Sum(x => x.LateMinutes),
                payableEquivalentDays = AttendanceDomainRules.ComputeStaffPresentEquivalent(g.Select(x => x.Status).ToList())
            })
            .ToList();

        return ServiceOutcome.Ok(new { fromDate = start, toDate = end, employees = summary });
    }

    public async Task<ServiceOutcome> RecordEmployeeAttendanceAsync(EmployeeCheckInOutRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.HrRead, req.BranchId);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        var onLeave = await hrService.GetEmployeeIdsOnApprovedLeaveAsync(tenantId, req.WorkDate, ct);
        bool isLeave = onLeave.Contains(req.EmployeeId);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var rec = await db.EmployeeAttendances.FirstOrDefaultAsync(e => e.EmployeeId == req.EmployeeId && e.WorkDate == req.WorkDate, ct);
        if (rec is null) { rec = new EmployeeAttendance { TenantId = tenantId, BranchId = req.BranchId, EmployeeId = req.EmployeeId, WorkDate = req.WorkDate }; db.EmployeeAttendances.Add(rec); }
        rec.CheckedInAtUtc = req.CheckedInAtUtc?.ToUniversalTime();
        rec.CheckedOutAtUtc = req.CheckedOutAtUtc?.ToUniversalTime();
        rec.LateMinutes = Math.Max(0, req.LateMinutes);
        rec.EarlyLeaveMinutes = Math.Max(0, req.EarlyLeaveMinutes);
        rec.IsOnApprovedLeave = isLeave;
        rec.Status = AttendanceDomainRules.ResolveEmployeeCheckInStatus(rec.LateMinutes, isLeave);
        rec.Source = string.IsNullOrWhiteSpace(req.Source) ? "manual" : req.Source.Trim().ToLowerInvariant();
        rec.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(rec);
    }

    // ─── Hardware Devices & Redis-Deduplicated Sync ───────────────────────────

    public async Task<ServiceOutcome> RegisterDeviceAsync(RegisterDeviceRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.AttendanceApprove, req.BranchId);
        if (err is not null || session is null) { return err!; }
        var validation = await DeviceValidator.ValidateAsync(req, ct);
        if (!validation.IsValid)
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Validation failed", string.Join(" ", validation.Errors.Select(e => e.ErrorMessage)));
        }

        string rawApiKey = "ec_dev_" + tokenGenerator.GenerateOpaqueToken(32);
        var device = new AttendanceDevice
        {
            TenantId = session.ActiveTenantId!.Value,
            BranchId = req.BranchId,
            DeviceCode = req.DeviceCode.Trim().ToUpperInvariant(),
            DeviceType = req.DeviceType.Trim(),
            Label = req.Label.Trim(),
            EncryptedSharedSecret = protector.Protect(rawApiKey),
            ApiKeyId = req.ApiKeyId,
            ApiKeyHash = AttendanceDomainRules.HashApiKey(rawApiKey),
            IsActive = true,
            CreatedAtUtc = clock.UtcNow
        };

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            db.AttendanceDevices.Add(device);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_DEVICE", "Duplicate device", $"Device serial/code '{device.DeviceCode}' already exists.");
        }

        return ServiceOutcome.Created("/api/v1/attendance/devices", new
        {
            device.Id,
            device.BranchId,
            device.DeviceCode,
            device.DeviceType,
            device.Label,
            device.ApiKeyId,
            apiKeyShownOnce = rawApiKey,
            sharedSecretShownOnce = rawApiKey
        });
    }

    public async Task<ServiceOutcome> SyncDeviceByApiKeyAsync(
        ApiKeyDeviceSyncRequest req,
        string? deviceKeyHeader,
        string? authHeader,
        CancellationToken ct)
    {
        string? rawKey = !string.IsNullOrWhiteSpace(deviceKeyHeader)
            ? deviceKeyHeader.Trim()
            : authHeader is not null && authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? authHeader["Bearer ".Length..].Trim()
                : null;

        if (string.IsNullOrWhiteSpace(rawKey) || string.IsNullOrWhiteSpace(req.TenantSlug))
        {
            return ServiceOutcome.Fail(401, "INVALID_DEVICE_KEY", "Unauthorized", "Valid X-Device-Key header and tenantSlug are required.");
        }

        var tenant = await platformService.ResolveTenantBySlugAsync(req.TenantSlug.Trim(), ct);
        if (tenant is null)
        {
            return ServiceOutcome.Fail(401, "INVALID_DEVICE_KEY", "Unauthorized", "Invalid device API key or tenant.");
        }

        tenantContext.SetVerifiedTenant(tenant.Id);
        string hash = AttendanceDomainRules.HashApiKey(rawKey);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var device = await db.AttendanceDevices.FirstOrDefaultAsync(d => d.IsActive && d.ApiKeyHash == hash, ct);
        if (device is null || !AttendanceDomainRules.ConstantTimeHashEquals(device.ApiKeyHash ?? string.Empty, rawKey))
        {
            return ServiceOutcome.Fail(401, "INVALID_DEVICE_KEY", "Unauthorized", "Invalid device API key.");
        }

        int accepted = 0, duplicates = 0, rejected = 0;
        var errors = new List<object>();
        DateTimeOffset now = clock.UtcNow;

        foreach (var punch in req.Punches)
        {
            var punchTime = punch.PunchedAtUtc?.ToUniversalTime() ?? now;
            if (await cache.IsDevicePunchDuplicateAsync(device.Id, punch.ExternalUserId, punchTime, ct))
            {
                duplicates++;
                continue;
            }

            if (punch.StudentId.HasValue && punch.AttendanceSessionId.HasValue)
            {
                bool exists = await db.StudentAttendances.AnyAsync(a =>
                    a.AttendanceSessionId == punch.AttendanceSessionId.Value && a.StudentId == punch.StudentId.Value, ct);
                if (exists) { duplicates++; continue; }

                db.StudentAttendances.Add(new StudentAttendance
                {
                    TenantId = tenant.Id,
                    AttendanceSessionId = punch.AttendanceSessionId.Value,
                    StudentId = punch.StudentId.Value,
                    Status = punch.Status,
                    Remarks = punch.Remarks?.Trim(),
                    MarkedByUserId = device.Id,
                    Source = device.DeviceType.ToLowerInvariant(),
                    MarkedAtUtc = punchTime
                });
                accepted++;
            }
            else if (punch.EmployeeId.HasValue)
            {
                var date = DateOnly.FromDateTime(punchTime.UtcDateTime);
                var emp = await db.EmployeeAttendances.FirstOrDefaultAsync(e => e.EmployeeId == punch.EmployeeId.Value && e.WorkDate == date, ct);
                if (emp is null)
                {
                    emp = new EmployeeAttendance
                    {
                        TenantId = tenant.Id,
                        BranchId = device.BranchId,
                        EmployeeId = punch.EmployeeId.Value,
                        WorkDate = date,
                        CheckedInAtUtc = punchTime,
                        Status = punch.Status,
                        Source = device.DeviceType.ToLowerInvariant(),
                        UpdatedAtUtc = now
                    };
                    db.EmployeeAttendances.Add(emp);
                }
                else
                {
                    emp.CheckedOutAtUtc = punchTime;
                    emp.UpdatedAtUtc = now;
                }
                accepted++;
            }
            else
            {
                rejected++;
                errors.Add(new { punch.ExternalUserId, reason = "Missing studentId+attendanceSessionId or employeeId mapping." });
            }
        }

        device.LastSyncAtUtc = now;
        device.UpdatedAtUtc = now;
        var log = new AttendanceSyncLog
        {
            TenantId = tenant.Id,
            DeviceId = device.Id,
            ReceivedCount = req.Punches.Count,
            AcceptedCount = accepted,
            DuplicateCount = duplicates,
            RejectedCount = rejected,
            Status = rejected == 0 ? "Succeeded" : accepted > 0 ? "Partial" : "Failed",
            ErrorSummary = rejected > 0 ? $"{rejected} unmapped punch(es) rejected." : null,
            ErrorSummaryJson = errors.Count > 0 ? JsonSerializer.Serialize(errors) : null,
            SyncedAtUtc = now
        };
        db.AttendanceSyncLogs.Add(log);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(log);
    }

    public async Task<ServiceOutcome> SyncDeviceAsync(string deviceCode, DeviceSyncRequest req, string? tsHeader, string? sigHeader, CancellationToken ct)
    {
        if (!long.TryParse(tsHeader, out long unixTs) || string.IsNullOrWhiteSpace(sigHeader))
        {
            return ServiceOutcome.Fail(401, "INVALID_DEVICE_KEY", "Unauthorized", "Device timestamp and HMAC signature headers are required.");
        }
        if (Math.Abs(clock.UtcNow.ToUnixTimeSeconds() - unixTs) > 300)
        {
            return ServiceOutcome.Fail(401, "DEVICE_TIMESTAMP_EXPIRED", "Replay rejected", "Device request timestamp outside 5-minute replay window.");
        }

        var tenant = await platformService.ResolveTenantBySlugAsync(req.TenantSlug, ct);
        if (tenant is null) { return ServiceOutcome.Fail(401, "INVALID_DEVICE_KEY", "Unauthorized", "Invalid device credentials."); }

        tenantContext.SetVerifiedTenant(tenant.Id);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        string codeUpper = deviceCode.Trim().ToUpperInvariant();
        var device = await db.AttendanceDevices.FirstOrDefaultAsync(d => d.DeviceCode == codeUpper && d.IsActive, ct);
        if (device is null) { return ServiceOutcome.Fail(401, "INVALID_DEVICE_KEY", "Unauthorized", "Invalid device credentials."); }

        string secret = protector.Unprotect(device.EncryptedSharedSecret);
        string payload = $"{unixTs}.{tenant.Slug}.{codeUpper}";
        string expectedSig = Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload)));
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expectedSig), Encoding.ASCII.GetBytes(sigHeader.Trim().ToLowerInvariant())))
        {
            return ServiceOutcome.Fail(401, "INVALID_DEVICE_KEY", "Unauthorized", "Invalid device HMAC signature.");
        }

        int accepted = 0, duplicates = 0;
        DateTimeOffset now = clock.UtcNow;
        foreach (var e in req.Entries)
        {
            var ts = e.PunchedAtUtc?.ToUniversalTime() ?? now;
            if (await cache.IsDevicePunchDuplicateAsync(device.Id, e.StudentId.ToString("D"), ts, ct))
            {
                duplicates++;
                continue;
            }

            bool exists = await db.StudentAttendances.AnyAsync(a => a.AttendanceSessionId == e.AttendanceSessionId && a.StudentId == e.StudentId, ct);
            if (exists) { duplicates++; continue; }
            db.StudentAttendances.Add(new StudentAttendance
            {
                TenantId = tenant.Id,
                AttendanceSessionId = e.AttendanceSessionId,
                StudentId = e.StudentId,
                Status = e.Status,
                Remarks = e.Remarks,
                MarkedByUserId = device.Id,
                Source = device.DeviceType.ToLowerInvariant(),
                MarkedAtUtc = ts
            });
            accepted++;
        }

        device.LastSyncAtUtc = now;
        var log = new AttendanceSyncLog
        {
            TenantId = tenant.Id,
            DeviceId = device.Id,
            ReceivedCount = req.Entries.Count,
            AcceptedCount = accepted,
            DuplicateCount = duplicates,
            RejectedCount = 0,
            Status = "Succeeded",
            SyncedAtUtc = now
        };
        db.AttendanceSyncLogs.Add(log);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(log);
    }

    public async Task<ServiceOutcome> ListDevicesAsync(CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.AttendanceApprove);
        if (err is not null) { return err; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var devices = await db.AttendanceDevices.AsNoTracking()
            .OrderBy(d => d.DeviceCode)
            .Select(d => new { d.Id, d.BranchId, d.DeviceCode, d.DeviceType, d.Label, d.ApiKeyId, d.IsActive, d.LastSyncAtUtc })
            .ToListAsync(ct);
        return ServiceOutcome.Ok(devices);
    }

    public async Task<ServiceOutcome> ListDeviceSyncLogsAsync(int page, int pageSize, CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.AttendanceApprove);
        if (err is not null) { return err; }

        int safePage = Math.Max(1, page);
        int safeSize = Math.Clamp(pageSize, 1, 100);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var logs = await db.AttendanceSyncLogs.AsNoTracking()
            .OrderByDescending(l => l.SyncedAtUtc)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(ct);
        return ServiceOutcome.Ok(logs);
    }
}
