using Microsoft.AspNetCore.Http;

using EduCore.BuildingBlocks.Abstractions.Ports;

using System.Security.Cryptography;

using System.Text;

using System.Text.Json;

using EduCore.BuildingBlocks.Security;

using EduCore.BuildingBlocks.Application.Security;

using EduCore.BuildingBlocks.Domain.Abstractions;

using EduCore.BuildingBlocks.Infrastructure.Context;

using EduCore.Modules.Attendance.Contracts;

using EduCore.Modules.Attendance.Domain;

using EduCore.Modules.Attendance.Persistence;

using EduCore.BuildingBlocks.Abstractions.Security;

using Microsoft.EntityFrameworkCore;

using EduCore.BuildingBlocks.Application.Results;

using EduCore.Modules.Attendance.Models;



namespace EduCore.Modules.Attendance.Services;



public sealed class AttendanceAppService(IAuthorizationPolicyContext authz, AttendanceDbContext db, IClock clock, ITeacherAssignmentPort teacherChecker, IAuditEventRecorder audit, IEmployeeAvailabilityPort hrService, IStudentEnrollmentPort studentPort, ITokenGenerator tokenGenerator, ISecretProtector protector, IPlatformTenantPort platformService, ScopedTenantContext tenantContext)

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


    public async Task<ServiceOutcome> GetPolicyAsync(CancellationToken ct)

    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null || !session.ActiveTenantId.HasValue) { return err ?? ServiceOutcome.Fail( 403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active tenant."); }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var policy = await db.AttendancePolicies.AsNoTracking().FirstOrDefaultAsync(ct) ?? new AttendancePolicy { TenantId = session.ActiveTenantId.Value };
        return ServiceOutcome.Ok(policy);
    }



    public async Task<ServiceOutcome> UpdatePolicyAsync(UpdateAttendancePolicyRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AttendanceApprove, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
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



    public async Task<ServiceOutcome> ListSessionsAsync(DateOnly? date, CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.AttendanceMark, requireTenantScope: true);
        if (authErr is not null)
        {
            var (_, approveErr) = CheckPermission(authz, PermissionCodes.AttendanceApprove, requireTenantScope: true);
            if (approveErr is not null) { return approveErr; }
        }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.AttendanceSessions.AsNoTracking().Include(s => s.Entries).AsQueryable();
        if (date.HasValue) { q = q.Where(s => s.SessionDate == date.Value); }
        var items = await q.OrderByDescending(s => s.SessionDate).ThenByDescending(s => s.CreatedAtUtc).Take(100)
            .Select(s => new { s.Id, s.BranchId, sessionType = s.SessionType.ToString(), s.SessionDate, s.SectionId, s.BatchId, s.EventName, markedCount = s.Entries.Count, s.IsLocked })
            .ToListAsync(ct);
        return ServiceOutcome.Ok(items);
    }



    public async Task<ServiceOutcome> CreateSessionAsync(CreateAttendanceSessionRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AttendanceMark, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        // ACC-004: Teachers without admin override may create sessions ONLY for assigned section/batch!
        if (!authz.HasPermission(PermissionCodes.AttendanceApprove) && (req.SectionId.HasValue || req.BatchId.HasValue))
        {
            bool assigned = await teacherChecker.IsUserAssignedAsTeacherAsync(tenantId, session.UserId, req.SectionId, req.BatchId, ct);
            if (!assigned)
            {
                return ServiceOutcome.Fail( 403, "TEACHER_NOT_ASSIGNED", "Access denied",
                    "You can only create attendance sessions for your assigned classes or batches (ACC-004).");
            }
        }

        var attSession = new AttendanceSession
        {
            TenantId = tenantId, BranchId = req.BranchId, SessionType = req.SessionType,
            SessionDate = req.SessionDate, SectionId = req.SectionId, BatchId = req.BatchId,
            TimetableEntryId = req.TimetableEntryId, EventName = req.EventName?.Trim(),
            CreatedByUserId = session.UserId, CreatedAtUtc = clock.UtcNow
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.AttendanceSessions.Add(attSession);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/attendance/students/sessions/{attSession.Id}", attSession);
    }



    public async Task<ServiceOutcome> MarkStudentAttendanceAsync(Guid sessionId, MarkAttendanceRequest req, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AttendanceMark, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        AttendanceSession? attSession;
        await using (var readTx = await db.Database.BeginTransactionAsync(ct))
        {
            attSession = await db.AttendanceSessions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == sessionId, ct);
        }
        if (attSession is null) { return ServiceOutcome.Fail( 404, "SESSION_NOT_FOUND", "Not found", "Attendance session not found."); }
        if (attSession.IsLocked) { return ServiceOutcome.Fail( 409, "SESSION_LOCKED", "Locked", "Locked attendance sessions require a correction request."); }

        if (!authz.HasPermission(PermissionCodes.AttendanceApprove) && (attSession.SectionId.HasValue || attSession.BatchId.HasValue))
        {
            bool assigned = await teacherChecker.IsUserAssignedAsTeacherAsync(tenantId, session.UserId, attSession.SectionId, attSession.BatchId, ct);
            if (!assigned)
            {
                return ServiceOutcome.Fail( 403, "TEACHER_NOT_ASSIGNED", "Access denied",
                    "You are not assigned to mark attendance for this session (ACC-004).");
            }
        }

        // Reject duplicates inside the request batch
        if (req.Entries.Select(e => e.StudentId).Distinct().Count() != req.Entries.Count)
        {
            return ServiceOutcome.Fail( 409, "DUPLICATE_ATTENDANCE", "Duplicate entry",
                "Duplicate student attendance entries in the same session are not allowed (FR-ATT-003).");
        }

        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var studentIds = req.Entries.Select(e => e.StudentId).ToArray();
        var existing = await db.StudentAttendances.AsNoTracking()
            .Where(a => a.AttendanceSessionId == sessionId && studentIds.Contains(a.StudentId))
            .Select(a => a.StudentId).ToListAsync(ct);
        if (existing.Count > 0)
        {
            return ServiceOutcome.Fail( 409, "DUPLICATE_ATTENDANCE", "Duplicate entry",
                $"Attendance already recorded for {existing.Count} student(s) in this session (FR-ATT-003 / ACC-004).");
        }

        foreach (var entry in req.Entries)
        {
            db.StudentAttendances.Add(new StudentAttendance
            {
                TenantId = tenantId, AttendanceSessionId = sessionId, StudentId = entry.StudentId,
                Status = entry.Status, Remarks = entry.Remarks?.Trim(),
                MarkedByUserId = session.UserId, Source = "manual", MarkedAtUtc = now
            });
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, attSession.BranchId, session.UserId, "user",
            "attendance.marked", "attendance_session", sessionId.ToString("D"), "succeeded",
            $"{req.Entries.Count} record(s)", correlationId, null,
            outboxEventType: "attendance.session.marked",
            outboxPayloadJson: JsonSerializer.Serialize(new { tenantId, sessionId, count = req.Entries.Count }),
            cancellationToken: ct);

        return ServiceOutcome.Ok(new { sessionId, markedCount = req.Entries.Count });
    }



    public async Task<ServiceOutcome> GetStudentSummaryAsync(Guid studentId, CancellationToken ct)

    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);

        if (authErr is not null || session is null || !session.ActiveTenantId.HasValue) { return authErr ?? ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }
        Guid tenantId = session.ActiveTenantId.Value;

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

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var policy = await db.AttendancePolicies.AsNoTracking().FirstOrDefaultAsync(ct) ?? new AttendancePolicy();
        var statuses = await db.StudentAttendances.AsNoTracking().Where(a => a.StudentId == studentId).Select(a => a.Status).ToListAsync(ct);
        return ServiceOutcome.Ok(AttendanceSummaryCalculator.Calculate(statuses, policy.ShortageThresholdPercent, policy.LatePresentWeight, policy.HalfDayPresentWeight, policy.CountExcusedAsPresent));
    }



    public async Task<ServiceOutcome> ListShortagesAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.AttendanceMark, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var policy = await db.AttendancePolicies.AsNoTracking().FirstOrDefaultAsync(ct) ?? new AttendancePolicy();
        var records = await db.StudentAttendances.AsNoTracking().Select(a => new { a.StudentId, a.Status }).ToListAsync(ct);
        var shortages = records.GroupBy(r => r.StudentId)
            .Select(g => new { studentId = g.Key, summary = AttendanceSummaryCalculator.Calculate(g.Select(x => x.Status).ToList(), policy.ShortageThresholdPercent, policy.LatePresentWeight, policy.HalfDayPresentWeight, policy.CountExcusedAsPresent) })
            .Where(x => x.summary.IsBelowThreshold)
            .OrderBy(x => x.summary.WeightedPercentage)
            .ToList();
        return ServiceOutcome.Ok(new { thresholdPercent = policy.ShortageThresholdPercent, shortages });
    }



    public async Task<ServiceOutcome> ListCorrectionsAsync(string? status, CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.AttendanceMark, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.AttendanceCorrections.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) { q = q.Where(c => c.Status == status.Trim()); }
        return ServiceOutcome.Ok(await q.OrderByDescending(c => c.RequestedAtUtc).Take(100).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> RequestCorrectionAsync(RequestCorrectionRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AttendanceMark, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var record = await db.StudentAttendances.FirstOrDefaultAsync(a => a.Id == req.StudentAttendanceId, ct);
        if (record is null) { return ServiceOutcome.Fail( 404, "ATTENDANCE_NOT_FOUND", "Not found", "Attendance entry not found."); }

        var correction = new AttendanceCorrection
        {
            TenantId = tenantId, StudentAttendanceId = record.Id, RequestedByUserId = session.UserId,
            BeforeStatus = record.Status, AfterStatus = req.AfterStatus,
            BeforeRemarks = record.Remarks, AfterRemarks = req.AfterRemarks?.Trim(),
            Reason = req.Reason.Trim(), Status = "Pending", RequestedAtUtc = clock.UtcNow
        };
        db.AttendanceCorrections.Add(correction);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/attendance/corrections", correction);
    }



    public async Task<ServiceOutcome> DecideCorrectionAsync(Guid correctionId, DecideCorrectionRequest req, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AttendanceApprove, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var corr = await db.AttendanceCorrections.Include(c => c.StudentAttendance).FirstOrDefaultAsync(c => c.Id == correctionId, ct);
        if (corr is null) { return ServiceOutcome.Fail( 404, "CORRECTION_NOT_FOUND", "Not found", "Correction request not found."); }
        if (corr.RequestedByUserId == session.UserId) { return ServiceOutcome.Fail( 403, "SELF_APPROVAL_DENIED", "Denied", "Requestor cannot approve their own attendance correction."); }

        corr.Status = req.Approve ? "Approved" : "Rejected";
        corr.ApproverUserId = session.UserId;
        corr.ApproverRemarks = req.Remarks?.Trim();
        corr.DecidedAtUtc = clock.UtcNow;

        if (req.Approve && corr.StudentAttendance is not null)
        {
            corr.StudentAttendance.Status = corr.AfterStatus;
            corr.StudentAttendance.Remarks = corr.AfterRemarks;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "attendance.correction_decided", "attendance_correction",
            correctionId.ToString("D"), "succeeded", $"{corr.BeforeStatus} -> {corr.AfterStatus} ({corr.Status})", correlationId, null,
            JsonSerializer.Serialize(new { corr.BeforeStatus, corr.AfterStatus, corr.BeforeRemarks, corr.AfterRemarks, corr.Reason }), cancellationToken: ct);
        return ServiceOutcome.Ok(new { corr.Id, corr.Status, before = corr.BeforeStatus.ToString(), after = corr.AfterStatus.ToString() });
    }



    public async Task<ServiceOutcome> ListEmployeeAttendanceAsync(DateOnly? date, CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.HrRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.EmployeeAttendances.AsNoTracking().AsQueryable();
        if (date.HasValue) { q = q.Where(e => e.WorkDate == date.Value); }
        return ServiceOutcome.Ok(await q.OrderByDescending(e => e.WorkDate).Take(100).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> RecordEmployeeAttendanceAsync(EmployeeCheckInOutRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.HrRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        var onLeave = await hrService.GetEmployeeIdsOnApprovedLeaveAsync(tenantId, req.WorkDate, ct);
        bool isLeave = onLeave.Contains(req.EmployeeId);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var rec = await db.EmployeeAttendances.FirstOrDefaultAsync(e => e.TenantId == tenantId && e.EmployeeId == req.EmployeeId && e.WorkDate == req.WorkDate, ct);
        if (rec is null) { rec = new EmployeeAttendance { TenantId = tenantId, BranchId = req.BranchId, EmployeeId = req.EmployeeId, WorkDate = req.WorkDate }; db.EmployeeAttendances.Add(rec); }
        rec.CheckedInAtUtc = req.CheckedInAtUtc?.ToUniversalTime();
        rec.CheckedOutAtUtc = req.CheckedOutAtUtc?.ToUniversalTime();
        rec.LateMinutes = Math.Max(0, req.LateMinutes);
        rec.EarlyLeaveMinutes = Math.Max(0, req.EarlyLeaveMinutes);
        rec.IsOnApprovedLeave = isLeave;
        rec.Status = isLeave ? AttendanceStatus.Leave : AttendanceStatus.Present;
        rec.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(rec);
    }



    public async Task<ServiceOutcome> RegisterDeviceAsync(RegisterDeviceRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AttendanceApprove, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        string rawSecret = tokenGenerator.GenerateOpaqueToken(32);
        var device = new AttendanceDevice
        {
            TenantId = session.ActiveTenantId!.Value, BranchId = req.BranchId,
            DeviceCode = req.DeviceCode.Trim().ToUpperInvariant(), DeviceType = req.DeviceType.Trim(),
            Label = req.Label.Trim(), EncryptedSharedSecret = protector.Protect(rawSecret),
            IsActive = true, CreatedAtUtc = clock.UtcNow
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.AttendanceDevices.Add(device);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/attendance/devices", new { device.Id, device.DeviceCode, device.DeviceType, sharedSecretShownOnce = rawSecret });
    }



    public async Task<ServiceOutcome> SyncDeviceAsync(string deviceCode, DeviceSyncRequest req, string? tsHeader, string? sigHeader, CancellationToken ct)

    {
        // headers passed via method args
        if (!long.TryParse(tsHeader, out long unixTs) || string.IsNullOrWhiteSpace(sigHeader))
        {
            return ServiceOutcome.Fail( 401, "DEVICE_AUTH_MISSING", "Unauthorized", "Device timestamp and HMAC signature headers are required.");
        }

        if (Math.Abs(clock.UtcNow.ToUnixTimeSeconds() - unixTs) > 300)
        {
            return ServiceOutcome.Fail( 401, "DEVICE_TIMESTAMP_EXPIRED", "Replay rejected", "Device request timestamp outside 5-minute replay window.");
        }

        var tenant = await platformService.ResolveTenantBySlugAsync(req.TenantSlug, ct);
        if (tenant is null) { return ServiceOutcome.Fail( 401, "DEVICE_UNAUTHORIZED", "Unauthorized", "Invalid device credentials."); }

        tenantContext.SetVerifiedTenant(tenant.Id);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        string codeUpper = deviceCode.Trim().ToUpperInvariant();
        var device = await db.AttendanceDevices.FirstOrDefaultAsync(d => d.DeviceCode == codeUpper && d.IsActive, ct);
        if (device is null) { return ServiceOutcome.Fail( 401, "DEVICE_UNAUTHORIZED", "Unauthorized", "Invalid device credentials."); }

        string secret = protector.Unprotect(device.EncryptedSharedSecret);
        string payload = $"{unixTs}.{tenant.Slug}.{codeUpper}";
        string expectedSig = Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload)));
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expectedSig), Encoding.ASCII.GetBytes(sigHeader.Trim().ToLowerInvariant())))
        {
            return ServiceOutcome.Fail( 401, "DEVICE_SIGNATURE_INVALID", "Unauthorized", "Invalid device HMAC signature.");
        }

        int accepted = 0, duplicates = 0;
        DateTimeOffset now = clock.UtcNow;
        foreach (var e in req.Entries)
        {
            bool exists = await db.StudentAttendances.AnyAsync(a => a.AttendanceSessionId == e.AttendanceSessionId && a.StudentId == e.StudentId, ct);
            if (exists) { duplicates++; continue; }
            db.StudentAttendances.Add(new StudentAttendance
            {
                TenantId = tenant.Id, AttendanceSessionId = e.AttendanceSessionId, StudentId = e.StudentId,
                Status = e.Status, Remarks = e.Remarks, MarkedByUserId = device.Id,
                Source = device.DeviceType.ToLowerInvariant(), MarkedAtUtc = now
            });
            accepted++;
        }

        device.LastSyncAtUtc = now;
        var log = new AttendanceSyncLog
        {
            TenantId = tenant.Id, DeviceId = device.Id, ReceivedCount = req.Entries.Count,
            AcceptedCount = accepted, DuplicateCount = duplicates, RejectedCount = 0,
            Status = "Succeeded", SyncedAtUtc = now
        };
        db.AttendanceSyncLogs.Add(log);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(log);
    }

    public async Task<ServiceOutcome> ListDevicesAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.AttendanceApprove, requireTenantScope: true);
        if (authErr is not null) { return authErr; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var devices = await db.AttendanceDevices.AsNoTracking()
            .OrderBy(d => d.DeviceCode)
            .Select(d => new { d.Id, d.BranchId, d.DeviceCode, d.DeviceType, d.IsActive, d.LastSyncAtUtc })
            .ToListAsync(ct);
        return ServiceOutcome.Ok(devices);
    }

    public async Task<ServiceOutcome> ListDeviceSyncLogsAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.AttendanceApprove, requireTenantScope: true);
        if (authErr is not null) { return authErr; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var logs = await db.AttendanceSyncLogs.AsNoTracking()
            .OrderByDescending(l => l.SyncedAtUtc)
            .Take(100)
            .ToListAsync(ct);
        return ServiceOutcome.Ok(logs);
    }



}

