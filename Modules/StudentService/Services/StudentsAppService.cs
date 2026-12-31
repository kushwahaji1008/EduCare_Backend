using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Caching;
using EduCare.BuildingBlocks.Application.Pagination;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Application.Storage;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Domain.Exceptions;
using EduCare.Modules.Students.Contracts;
using EduCare.Modules.Students.Domain;
using EduCare.Modules.Students.Models;
using EduCare.Modules.Students.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Students.Services;

public sealed class StudentsAppService(
    IAuthorizationPolicyContext authz,
    StudentsDbContext db,
    IGuardianAccessChecker guardianChecker,
    IEntitlementResolver entitlementResolver,
    IClock clock,
    IAuditEventRecorder audit,
    IObjectStorageService storage,
    IMalwareScanner scanner,
    IServiceProvider serviceProvider)
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(15);
    private static string StudentCacheKey(Guid tenantId, Guid studentId) => $"student:{tenantId:D}:{studentId:D}";
    private static string GuardianChildrenCacheKey(Guid userId, Guid tenantId) => $"guardian:children:{userId:D}:{tenantId:D}";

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

    private async Task InvalidateStudentCacheAsync(Guid tenantId, Guid studentId, CancellationToken ct)
    {
        var cache = serviceProvider.GetService<IDistributedCacheService>();
        if (cache is not null) { await cache.RemoveAsync(StudentCacheKey(tenantId, studentId), ct); }
    }

    private async Task InvalidateGuardianCacheAsync(Guid? userId, Guid tenantId, CancellationToken ct)
    {
        if (!userId.HasValue) { return; }
        var cache = serviceProvider.GetService<IDistributedCacheService>();
        if (cache is not null) { await cache.RemoveAsync(GuardianChildrenCacheKey(userId.Value, tenantId), ct); }
    }

    public async Task<ServiceOutcome> GetSummaryAsync(CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsRead);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset monthStart = new(clock.UtcNow.Year, clock.UtcNow.Month, 1, 0, 0, 0, TimeSpan.Zero);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var query = db.Students.AsNoTracking().Where(s => s.TenantId == tenantId);
        if (!session.AllBranchesAllowed) { query = query.Where(s => session.AllowedBranchIds.Contains(s.BranchId)); }

        int total = await query.CountAsync(ct);
        int active = await query.CountAsync(s => s.Status == StudentStatus.Active, ct);
        int inactive = await query.CountAsync(s => s.Status == StudentStatus.Inactive, ct);
        int withdrawn = await query.CountAsync(s => s.Status == StudentStatus.Withdrawn, ct);
        int alumni = await query.CountAsync(s => s.Status == StudentStatus.Alumni, ct);
        int newThisMonth = await query.CountAsync(s => s.EnrolledAtUtc >= monthStart, ct);

        return ServiceOutcome.Ok(new { total, active, inactive, withdrawn, alumni, newThisMonth });
    }

    public async Task<ServiceOutcome> ListStudentsAsync(
        StudentStatus? status,
        int? page,
        int? pageSize,
        string? search,
        Guid? branchId = null,
        string? sessionName = null,
        CancellationToken ct = default)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsRead);
        if (authErr is not null || session is null) { return authErr!; }

        if (branchId.HasValue && !authz.HasBranchAccess(branchId.Value))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }

        var paging = PageRequest.CreateClamped(page, pageSize);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var query = db.Students.AsNoTracking().Include(s => s.Enrollments).AsQueryable();
        if (!session.AllBranchesAllowed) { query = query.Where(s => session.AllowedBranchIds.Contains(s.BranchId)); }
        if (branchId.HasValue) { query = query.Where(s => s.BranchId == branchId.Value); }
        if (status.HasValue) { query = query.Where(s => s.Status == status.Value); }
        if (!string.IsNullOrWhiteSpace(sessionName))
        {
            string sName = sessionName.Trim();
            query = query.Where(s => s.Enrollments.Any(e => e.IsCurrent && e.AcademicSessionName == sName));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            string pattern = $"%{search.Trim()}%";
            query = query.Where(s => EF.Functions.ILike(s.AdmissionNumber, pattern)
                || EF.Functions.ILike(s.FirstName, pattern)
                || EF.Functions.ILike(s.LastName, pattern));
        }

        long total = await query.LongCountAsync(ct);
        var items = await query.OrderByDescending(s => s.EnrolledAtUtc)
            .Skip(paging.Skip).Take(paging.PageSize)
            .Select(s => new
            {
                s.Id,
                s.AdmissionNumber,
                s.BranchId,
                s.RollNumber,
                fullName = s.FirstName + " " + s.LastName,
                s.Email,
                s.Phone,
                status = s.Status.ToString(),
                currentEnrollment = s.Enrollments.Where(e => e.IsCurrent)
                    .Select(e => new { e.AcademicSessionName, e.ClassName, e.SectionName, e.CourseName, e.BatchName, e.RollNumber })
                    .FirstOrDefault(),
                s.EnrolledAtUtc
            }).ToListAsync(ct);

        return ServiceOutcome.Ok(new PagedResponse<object>(items, paging.Page, paging.PageSize, total));
    }

    public async Task<ServiceOutcome> CreateStudentAsync(CreateStudentRequest request, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsWrite);
        if (authErr is not null || session is null) { return authErr!; }

        if (request.BranchId == Guid.Empty || !authz.HasBranchAccess(request.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "Select a branch you are authorized to manage.");
        }

        string admNo = (request.AdmissionNumber ?? string.Empty).Trim().ToUpperInvariant();
        string first = (request.FirstName ?? string.Empty).Trim();
        string last = (request.LastName ?? string.Empty).Trim();
        if (admNo.Length < 2 || first.Length < 1 || last.Length < 1)
        {
            return ServiceOutcome.Fail(400, "INVALID_STUDENT", "Invalid details", "Admission number, first name, and last name are required.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        var resolved = await entitlementResolver.ResolveAsync(tenantId, ct);
        long? maxStudents = resolved.UsageLimits.TryGetValue("students", out long l) && l > 0 ? l : null;

        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        long currentCount = await db.Students.CountAsync(s => s.TenantId == tenantId, ct);
        if (!StudentDomainRules.CanAddStudents(currentCount, 1, maxStudents))
        {
            return ServiceOutcome.Fail(403, "PLAN_LIMIT_REACHED", "Student quota reached",
                $"Your current plan allows up to {maxStudents} student(s). Upgrade your plan to enroll more.");
        }

        if (await db.Students.AnyAsync(s => s.TenantId == tenantId && s.AdmissionNumber == admNo, ct))
        {
            return ServiceOutcome.Fail(409, "ADMISSION_NUMBER_EXISTS", "Duplicate admission number", $"Admission number '{admNo}' is already assigned.");
        }

        var student = new Student
        {
            TenantId = tenantId,
            BranchId = request.BranchId,
            AdmissionNumber = admNo,
            FirstName = first,
            LastName = last,
            Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim().ToLowerInvariant(),
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : StudentDomainRules.NormalizePhone(request.Phone),
            RollNumber = string.IsNullOrWhiteSpace(request.RollNumber) ? null : request.RollNumber.Trim(),
            Status = StudentStatus.Active,
            EnrolledAtUtc = now,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.Students.Add(student);

        db.StudentProfiles.Add(new StudentProfile
        {
            TenantId = tenantId,
            StudentId = student.Id,
            DateOfBirth = request.DateOfBirth,
            Gender = request.Gender?.Trim(),
            BloodGroup = request.BloodGroup?.Trim(),
            AddressLine = request.AddressLine?.Trim(),
            EmergencyContactName = request.GuardianName?.Trim(),
            EmergencyContactPhone = StudentDomainRules.NormalizePhone(request.GuardianPhone),
            UpdatedAtUtc = now
        });

        if (!string.IsNullOrWhiteSpace(request.AcademicSessionName))
        {
            db.Enrollments.Add(new Enrollment
            {
                TenantId = tenantId,
                BranchId = request.BranchId,
                StudentId = student.Id,
                AcademicSessionName = request.AcademicSessionName.Trim(),
                ClassName = request.ClassName?.Trim(),
                SectionName = request.SectionName?.Trim(),
                CourseName = request.CourseName?.Trim(),
                BatchName = request.BatchName?.Trim(),
                RollNumber = student.RollNumber,
                IsCurrent = true,
                StartDateUtc = now
            });
        }

        if (!string.IsNullOrWhiteSpace(request.GuardianName) && !string.IsNullOrWhiteSpace(request.GuardianPhone))
        {
            var guardian = new Guardian
            {
                TenantId = tenantId,
                FullName = request.GuardianName.Trim(),
                Phone = StudentDomainRules.NormalizePhone(request.GuardianPhone),
                Email = request.GuardianEmail?.Trim().ToLowerInvariant(),
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            db.Guardians.Add(guardian);
            db.StudentGuardians.Add(new StudentGuardian
            {
                TenantId = tenantId,
                StudentId = student.Id,
                GuardianId = guardian.Id,
                RelationshipType = request.GuardianRelationship ?? GuardianRelationshipType.Father,
                IsPrimary = true,
                IsActive = true,
                LinkedAtUtc = now
            });
        }

        db.StudentLifecycleHistories.Add(new StudentLifecycleHistory
        {
            TenantId = tenantId,
            StudentId = student.Id,
            PreviousStatus = "None",
            NewStatus = StudentStatus.Active.ToString(),
            Reason = "Initial enrollment",
            EffectiveAtUtc = now,
            PerformedByUserId = session.UserId,
            CorrelationId = correlationId,
            CreatedAtUtc = now
        });

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, student.BranchId, session.UserId, "user",
            "student.created", "student", student.Id.ToString("D"), "succeeded", student.AdmissionNumber,
            correlationId, null, null,
            "students.created.v1",
            JsonSerializer.Serialize(new { tenantId, studentId = student.Id, student.BranchId, student.AdmissionNumber }),
            ct);

        return ServiceOutcome.Created($"/api/v1/students/{student.Id}", new { student.Id, student.AdmissionNumber, student.BranchId, status = student.Status.ToString() });
    }

    public async Task<ServiceOutcome> ListMyChildrenAsync(CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null || !session.ActiveTenantId.HasValue)
        {
            return err ?? ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution.");
        }

        Guid tenantId = session.ActiveTenantId.Value;
        var cache = serviceProvider.GetService<IDistributedCacheService>();
        string cKey = GuardianChildrenCacheKey(session.UserId, tenantId);
        if (cache is not null)
        {
            var cached = await cache.GetAsync<List<object>>(cKey, ct);
            if (cached is not null) { return ServiceOutcome.Ok(cached); }
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var children = await db.StudentGuardians
            .AsNoTracking()
            .Where(sg => sg.TenantId == tenantId && sg.IsActive && sg.Guardian != null && sg.Guardian.LinkedUserId == session.UserId)
            .Select(sg => new
            {
                studentId = sg.StudentId,
                admissionNumber = sg.Student!.AdmissionNumber,
                fullName = sg.Student.FirstName + " " + sg.Student.LastName,
                branchId = sg.Student.BranchId,
                status = sg.Student.Status.ToString(),
                relationship = sg.RelationshipType.ToString(),
                sg.CanViewAttendance,
                sg.CanViewFees,
                sg.CanViewResults,
                sg.IsAuthorizedPickup
            }).ToListAsync(ct);

        var boxed = children.Cast<object>().ToList();
        if (cache is not null) { await cache.SetAsync(cKey, boxed, CacheTtl, ct); }
        return ServiceOutcome.Ok(boxed);
    }

    public async Task<ServiceOutcome> GetStudentDetailAsync(Guid studentId, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null || !session.ActiveTenantId.HasValue)
        {
            return err ?? ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution.");
        }

        Guid tenantId = session.ActiveTenantId.Value;
        bool isStaffReader = authz.HasPermission(PermissionCodes.StudentsRead);
        bool isLinkedGuardian = false;
        bool isSelfStudent = false;

        if (!isStaffReader)
        {
            isLinkedGuardian = await guardianChecker.CanUserAccessStudentAsync(tenantId, session.UserId, studentId, ct);
            if (!isLinkedGuardian)
            {
                await using var selfTx = await db.Database.BeginTransactionAsync(ct);
                isSelfStudent = await db.Students.AsNoTracking().AnyAsync(s => s.TenantId == tenantId && s.Id == studentId && s.LinkedUserId == session.UserId, ct);
                if (!isSelfStudent)
                {
                    return ServiceOutcome.Fail(403, "STUDENT_ACCESS_DENIED", "Access denied", "You are not authorized to view this student record.");
                }
            }
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var student = await db.Students.AsNoTracking()
            .Include(s => s.Profile)
            .Include(s => s.Guardians).ThenInclude(sg => sg.Guardian)
            .Include(s => s.Enrollments)
            .Include(s => s.Transfers)
            .Include(s => s.Documents)
            .FirstOrDefaultAsync(s => s.TenantId == tenantId && s.Id == studentId, ct);

        if (student is null) { return ServiceOutcome.Fail(404, "STUDENT_NOT_FOUND", "Not found", "Student not found."); }
        if (isStaffReader && !authz.HasBranchAccess(student.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }

        // Never return staff notes or physical object storage keys via student detail!
        return ServiceOutcome.Ok(new
        {
            student.Id,
            student.AdmissionNumber,
            student.BranchId,
            student.FirstName,
            student.LastName,
            student.RollNumber,
            status = student.Status.ToString(),
            student.Email,
            student.Phone,
            student.EnrolledAtUtc,
            profile = student.Profile,
            guardians = isLinkedGuardian
                ? student.Guardians.Where(g => g.Guardian?.LinkedUserId == session.UserId)
                    .Select(g => new { g.GuardianId, g.RelationshipType, g.IsPrimary, g.Guardian!.FullName, g.Guardian.Phone, g.Guardian.Email, g.CanViewAttendance, g.CanViewFees, g.CanViewResults, g.IsAuthorizedPickup })
                : student.Guardians
                    .Select(g => new { g.GuardianId, g.RelationshipType, g.IsPrimary, g.Guardian!.FullName, g.Guardian.Phone, g.Guardian.Email, g.CanViewAttendance, g.CanViewFees, g.CanViewResults, g.IsAuthorizedPickup }),
            enrollments = student.Enrollments.OrderByDescending(e => e.StartDateUtc),
            transfers = isStaffReader ? student.Transfers.OrderByDescending(t => t.EffectiveAtUtc).ToList() : [],
            documents = student.Documents.Select(d => new { d.Id, d.DocumentType, d.OriginalFileName, d.ContentType, d.SizeBytes, d.ScanStatus, d.UploadedAtUtc })
        });
    }

    public async Task<ServiceOutcome> UpdateStudentAsync(Guid studentId, UpdateStudentRequest request, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsWrite);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var student = await db.Students.FirstOrDefaultAsync(s => s.TenantId == tenantId && s.Id == studentId, ct);
        if (student is null) { return ServiceOutcome.Fail(404, "STUDENT_NOT_FOUND", "Not found", "Student not found."); }
        if (!authz.HasBranchAccess(student.BranchId)) { return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "Branch access denied."); }

        student.FirstName = request.FirstName.Trim();
        student.LastName = request.LastName.Trim();
        student.Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim().ToLowerInvariant();
        student.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : StudentDomainRules.NormalizePhone(request.Phone);
        student.RollNumber = string.IsNullOrWhiteSpace(request.RollNumber) ? null : request.RollNumber.Trim();
        if (request.PhotoObjectKey is not null) { student.PhotoObjectKey = request.PhotoObjectKey.Trim(); }
        student.UpdatedAtUtc = clock.UtcNow;

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await InvalidateStudentCacheAsync(tenantId, studentId, ct);

        await audit.RecordAsync(tenantId, student.BranchId, session.UserId, "user",
            "student.updated", "student", student.Id.ToString("D"), "succeeded", null, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(new { student.Id, student.FirstName, student.LastName, student.Email, student.Phone, student.RollNumber });
    }

    public async Task<ServiceOutcome> ChangeStatusAsync(Guid studentId, ChangeStudentStatusRequest request, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsWrite);
        if (authErr is not null || session is null) { return authErr!; }

        string reason = (request.Reason ?? string.Empty).Trim();
        if (reason.Length < 3) { return ServiceOutcome.Fail(400, "REASON_REQUIRED", "Reason required", "Provide a reason for the status change."); }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var student = await db.Students.FirstOrDefaultAsync(s => s.TenantId == tenantId && s.Id == studentId, ct);
        if (student is null) { return ServiceOutcome.Fail(404, "STUDENT_NOT_FOUND", "Not found", "Student not found."); }
        if (!authz.HasBranchAccess(student.BranchId)) { return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "Branch access denied."); }

        if (!StudentDomainRules.IsValidLifecycleTransition(student.Status, request.Status))
        {
            return ServiceOutcome.Fail(409, "INVALID_STUDENT_STATUS_TRANSITION", "Invalid transition",
                $"Cannot transition student from '{student.Status}' to '{request.Status}'.");
        }

        string prev = student.Status.ToString();
        student.Status = request.Status;
        student.UpdatedAtUtc = now;

        DateTimeOffset effective = request.EffectiveDate.HasValue
            ? new DateTimeOffset(request.EffectiveDate.Value.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
            : now;

        db.StudentLifecycleHistories.Add(new StudentLifecycleHistory
        {
            TenantId = tenantId,
            StudentId = student.Id,
            PreviousStatus = prev,
            NewStatus = request.Status.ToString(),
            Reason = reason,
            EffectiveAtUtc = effective,
            PerformedByUserId = session.UserId,
            CorrelationId = correlationId,
            CreatedAtUtc = now
        });

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await InvalidateStudentCacheAsync(tenantId, studentId, ct);

        await audit.RecordAsync(tenantId, student.BranchId, session.UserId, "user",
            "student.status_changed", "student", student.Id.ToString("D"), "succeeded", $"{prev}->{request.Status}",
            correlationId, null, null,
            "students.status_changed.v1",
            JsonSerializer.Serialize(new { tenantId, studentId = student.Id, from = prev, to = request.Status.ToString() }),
            ct);

        return ServiceOutcome.Ok(new { student.Id, previousStatus = prev, status = student.Status.ToString() });
    }

    public async Task<ServiceOutcome> GetLifecycleHistoryAsync(Guid studentId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsRead);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var items = await db.StudentLifecycleHistories.AsNoTracking()
            .Where(h => h.TenantId == tenantId && h.StudentId == studentId)
            .OrderByDescending(h => h.CreatedAtUtc)
            .ToListAsync(ct);
        return ServiceOutcome.Ok(items);
    }

    public async Task<ServiceOutcome> PromoteStudentAsync(Guid studentId, PromoteStudentRequest request, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsWrite);
        if (authErr is not null || session is null) { return authErr!; }

        string targetSession = (request.TargetSessionName ?? string.Empty).Trim();
        if (targetSession.Length < 2) { return ServiceOutcome.Fail(400, "INVALID_ENROLLMENT_TARGET", "Target session required", "Specify the target academic session."); }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var student = await db.Students.Include(s => s.Enrollments).FirstOrDefaultAsync(s => s.TenantId == tenantId && s.Id == studentId, ct);
        if (student is null) { return ServiceOutcome.Fail(404, "STUDENT_NOT_FOUND", "Not found", "Student not found."); }
        if (!authz.HasBranchAccess(student.BranchId)) { return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "Branch access denied."); }

        if (student.Enrollments.Any(e => e.IsCurrent && string.Equals(e.AcademicSessionName, targetSession, StringComparison.OrdinalIgnoreCase)))
        {
            return ServiceOutcome.Fail(409, "ALREADY_ENROLLED_IN_SESSION", "Already enrolled", $"Student already has an active enrollment in '{targetSession}'.");
        }

        Guid destBranchId = request.TargetBranchId ?? student.BranchId;
        var current = student.Enrollments.FirstOrDefault(e => e.IsCurrent);
        if (current is not null)
        {
            current.IsCurrent = false;
            current.EndDateUtc = now;
        }

        var next = new Enrollment
        {
            TenantId = tenantId,
            BranchId = destBranchId,
            StudentId = student.Id,
            AcademicSessionName = targetSession,
            ClassName = request.TargetClassName?.Trim(),
            SectionName = request.TargetSectionName?.Trim(),
            CourseName = request.TargetCourseName?.Trim(),
            BatchName = request.TargetBatchName?.Trim(),
            RollNumber = request.RollNumber?.Trim(),
            IsCurrent = true,
            StartDateUtc = now
        };
        db.Enrollments.Add(next);

        db.StudentTransfers.Add(new StudentTransfer
        {
            TenantId = tenantId,
            StudentId = student.Id,
            TransferType = "Promotion",
            FromBranchId = student.BranchId,
            ToBranchId = destBranchId,
            FromGroup = current is null ? null : $"{current.AcademicSessionName}: {current.ClassName ?? current.CourseName}",
            ToGroup = $"{targetSession}: {request.TargetClassName ?? request.TargetCourseName}",
            Reason = string.IsNullOrWhiteSpace(request.Reason) ? "Annual promotion" : request.Reason.Trim(),
            ActorUserId = session.UserId,
            EffectiveAtUtc = now
        });

        student.BranchId = destBranchId;
        student.RollNumber = next.RollNumber ?? student.RollNumber;
        student.UpdatedAtUtc = now;

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await InvalidateStudentCacheAsync(tenantId, studentId, ct);

        await audit.RecordAsync(tenantId, destBranchId, session.UserId, "user",
            "student.promoted", "student", student.Id.ToString("D"), "succeeded", targetSession,
            correlationId, null, null,
            "students.promoted.v1",
            JsonSerializer.Serialize(new { tenantId, studentId = student.Id, targetSession, destBranchId }),
            ct);

        return ServiceOutcome.Ok(next);
    }

    public async Task<ServiceOutcome> UpdateStudentProfileAsync(Guid studentId, UpdateStudentProfileRequest request, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsWrite);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var profile = await db.StudentProfiles.FirstOrDefaultAsync(p => p.TenantId == tenantId && p.StudentId == studentId, ct);
        if (profile is null)
        {
            profile = new StudentProfile { TenantId = tenantId, StudentId = studentId };
            db.StudentProfiles.Add(profile);
        }

        profile.DateOfBirth = request.DateOfBirth;
        profile.Gender = request.Gender?.Trim();
        profile.BloodGroup = request.BloodGroup?.Trim();
        profile.AddressLine = request.AddressLine?.Trim();
        profile.City = request.City?.Trim();
        profile.State = request.State?.Trim();
        profile.PostalCode = request.PostalCode?.Trim();
        profile.EmergencyContactName = request.EmergencyContactName?.Trim();
        profile.EmergencyContactPhone = request.EmergencyContactPhone?.Trim();
        profile.MedicalNotes = request.MedicalNotes?.Trim();
        profile.UpdatedAtUtc = clock.UtcNow;

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await InvalidateStudentCacheAsync(tenantId, studentId, ct);
        return ServiceOutcome.Ok(profile);
    }

    public async Task<ServiceOutcome> ListGuardiansAsync(Guid studentId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsRead);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var items = await db.StudentGuardians.AsNoTracking()
            .Include(sg => sg.Guardian)
            .Where(sg => sg.TenantId == tenantId && sg.StudentId == studentId && sg.IsActive)
            .Select(sg => new
            {
                sg.Id,
                sg.GuardianId,
                fullName = sg.Guardian!.FullName,
                phone = sg.Guardian.Phone,
                email = sg.Guardian.Email,
                sg.Guardian.LinkedUserId,
                relationship = sg.RelationshipType.ToString(),
                sg.IsPrimary,
                sg.CanViewAttendance,
                sg.CanViewFees,
                sg.CanViewResults,
                sg.CanReceiveNotifications,
                sg.IsAuthorizedPickup
            }).ToListAsync(ct);

        return ServiceOutcome.Ok(items);
    }

    public async Task<ServiceOutcome> AddGuardianAsync(Guid studentId, AddGuardianLinkRequest request, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsWrite);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var student = await db.Students.FirstOrDefaultAsync(s => s.TenantId == tenantId && s.Id == studentId, ct);
        if (student is null) { return ServiceOutcome.Fail(404, "STUDENT_NOT_FOUND", "Not found", "Student not found."); }

        if (request.IsPrimary)
        {
            var existingPrimaries = await db.StudentGuardians.Where(sg => sg.TenantId == tenantId && sg.StudentId == studentId && sg.IsPrimary).ToListAsync(ct);
            foreach (var p in existingPrimaries) { p.IsPrimary = false; }
        }

        var guardian = new Guardian
        {
            TenantId = tenantId,
            LinkedUserId = request.LinkedUserId,
            FullName = request.FullName.Trim(),
            Phone = StudentDomainRules.NormalizePhone(request.Phone),
            Email = request.Email?.Trim().ToLowerInvariant(),
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.Guardians.Add(guardian);
        await db.SaveChangesAsync(ct);

        var link = new StudentGuardian
        {
            TenantId = tenantId,
            StudentId = studentId,
            GuardianId = guardian.Id,
            RelationshipType = request.RelationshipType,
            IsPrimary = request.IsPrimary,
            IsActive = true,
            CanViewAttendance = request.CanViewAttendance,
            CanViewFees = request.CanViewFees,
            CanViewResults = request.CanViewResults,
            CanReceiveNotifications = request.CanReceiveNotifications,
            IsAuthorizedPickup = request.IsAuthorizedPickup,
            LinkedAtUtc = now
        };
        db.StudentGuardians.Add(link);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await InvalidateStudentCacheAsync(tenantId, studentId, ct);
        await InvalidateGuardianCacheAsync(request.LinkedUserId, tenantId, ct);

        await audit.RecordAsync(tenantId, student.BranchId, session.UserId, "user",
            "student.guardian_linked", "student", studentId.ToString("D"), "succeeded",
            request.RelationshipType.ToString(), correlationId, null, null,
            "students.guardian_updated.v1",
            JsonSerializer.Serialize(new { tenantId, studentId, guardianId = guardian.Id, action = "linked" }),
            ct);

        return ServiceOutcome.Created($"/api/v1/students/{studentId}/guardians", new { guardianId = guardian.Id, linkId = link.Id });
    }

    public async Task<ServiceOutcome> UpdateGuardianLinkAsync(Guid studentId, Guid guardianId, UpdateGuardianLinkRequest request, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsWrite);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var link = await db.StudentGuardians.Include(sg => sg.Guardian)
            .FirstOrDefaultAsync(sg => sg.TenantId == tenantId && sg.StudentId == studentId && sg.GuardianId == guardianId && sg.IsActive, ct);
        if (link is null) { return ServiceOutcome.Fail(404, "INVALID_GUARDIAN_RELATIONSHIP", "Not found", "Guardian relationship not found."); }

        if (request.IsPrimary && !link.IsPrimary)
        {
            var others = await db.StudentGuardians.Where(sg => sg.TenantId == tenantId && sg.StudentId == studentId && sg.GuardianId != guardianId && sg.IsPrimary).ToListAsync(ct);
            foreach (var o in others) { o.IsPrimary = false; }
        }

        link.RelationshipType = request.RelationshipType;
        link.IsPrimary = request.IsPrimary;
        link.CanViewAttendance = request.CanViewAttendance;
        link.CanViewFees = request.CanViewFees;
        link.CanViewResults = request.CanViewResults;
        link.CanReceiveNotifications = request.CanReceiveNotifications;
        link.IsAuthorizedPickup = request.IsAuthorizedPickup;

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await InvalidateStudentCacheAsync(tenantId, studentId, ct);
        await InvalidateGuardianCacheAsync(link.Guardian?.LinkedUserId, tenantId, ct);

        await audit.RecordAsync(tenantId, null, session.UserId, "user",
            "student.guardian_permissions_updated", "student", studentId.ToString("D"), "succeeded",
            guardianId.ToString("D"), correlationId, null, null, cancellationToken: ct);

        return ServiceOutcome.Ok(new { updated = true, guardianId });
    }

    public async Task<ServiceOutcome> UnlinkGuardianAsync(Guid studentId, Guid guardianId, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsWrite);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var link = await db.StudentGuardians.Include(sg => sg.Guardian)
            .FirstOrDefaultAsync(sg => sg.TenantId == tenantId && sg.StudentId == studentId && sg.GuardianId == guardianId && sg.IsActive, ct);
        if (link is null) { return ServiceOutcome.Fail(404, "INVALID_GUARDIAN_RELATIONSHIP", "Not found", "Guardian relationship not found."); }

        link.IsActive = false;
        link.IsPrimary = false;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await InvalidateStudentCacheAsync(tenantId, studentId, ct);
        await InvalidateGuardianCacheAsync(link.Guardian?.LinkedUserId, tenantId, ct);

        await audit.RecordAsync(tenantId, null, session.UserId, "user",
            "student.guardian_unlinked", "student", studentId.ToString("D"), "succeeded",
            guardianId.ToString("D"), correlationId, null, null, cancellationToken: ct);

        return ServiceOutcome.Ok(new { unlinked = true, guardianId });
    }

    public async Task<ServiceOutcome> RecordTransferAsync(Guid studentId, StudentTransferRequest request, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsWrite);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var student = await db.Students.Include(s => s.Enrollments).FirstOrDefaultAsync(s => s.TenantId == tenantId && s.Id == studentId, ct);
        if (student is null) { return ServiceOutcome.Fail(404, "STUDENT_NOT_FOUND", "Not found", "Student not found."); }

        var current = student.Enrollments.FirstOrDefault(e => e.IsCurrent);
        var transfer = new StudentTransfer
        {
            TenantId = tenantId,
            StudentId = studentId,
            TransferType = request.TransferType.Trim(),
            FromBranchId = student.BranchId,
            ToBranchId = request.ToBranchId ?? student.BranchId,
            FromGroup = current is null ? null : $"{current.ClassName ?? current.CourseName} / {current.SectionName ?? current.BatchName}",
            ToGroup = $"{request.NewClassName ?? current?.CourseName} / {request.NewSectionName ?? request.NewBatchName}",
            Reason = request.Reason.Trim(),
            ActorUserId = session.UserId,
            EffectiveAtUtc = now
        };
        db.StudentTransfers.Add(transfer);

        student.Status = request.NewStatus;
        if (request.ToBranchId.HasValue) { student.BranchId = request.ToBranchId.Value; }
        student.UpdatedAtUtc = now;

        if (current is not null && (request.NewClassName is not null || request.NewSectionName is not null || request.NewBatchName is not null))
        {
            current.IsCurrent = false;
            current.EndDateUtc = now;
            db.Enrollments.Add(new Enrollment
            {
                TenantId = tenantId,
                BranchId = student.BranchId,
                StudentId = student.Id,
                AcademicSessionName = current.AcademicSessionName,
                ClassName = request.NewClassName ?? current.ClassName,
                SectionName = request.NewSectionName ?? current.SectionName,
                CourseName = current.CourseName,
                BatchName = request.NewBatchName ?? current.BatchName,
                IsCurrent = true,
                StartDateUtc = now
            });
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await InvalidateStudentCacheAsync(tenantId, studentId, ct);

        await audit.RecordAsync(tenantId, student.BranchId, session.UserId, "user",
            "student.transferred", "student", studentId.ToString("D"), "succeeded",
            request.TransferType, correlationId, null, null,
            "students.transferred.v1",
            JsonSerializer.Serialize(new { tenantId, studentId, transfer.FromBranchId, transfer.ToBranchId }),
            ct);

        return ServiceOutcome.Ok(transfer);
    }

    public async Task<ServiceOutcome> ListNotesAsync(Guid studentId, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsRead);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        bool canSeeConfidential = StudentDomainRules.CanAccessConfidentialNotes(session.Roles);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var query = db.StudentNotes.AsNoTracking().Where(n => n.TenantId == tenantId && n.StudentId == studentId);
        if (!canSeeConfidential) { query = query.Where(n => !n.IsConfidential); }

        var notes = await query.OrderByDescending(n => n.CreatedAtUtc).ToListAsync(ct);
        if (canSeeConfidential && notes.Any(n => n.IsConfidential))
        {
            await audit.RecordAsync(tenantId, session.ActiveBranchId, session.UserId, "user",
                "student.confidential_notes_revealed", "student", studentId.ToString("D"),
                "succeeded", $"count={notes.Count(n => n.IsConfidential)}", correlationId, null, cancellationToken: ct);
        }

        return ServiceOutcome.Ok(notes);
    }

    public async Task<ServiceOutcome> AddNoteAsync(Guid studentId, AddStudentNoteRequest request, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsWrite);
        if (authErr is not null || session is null) { return authErr!; }

        if (request.IsConfidential && !StudentDomainRules.CanAccessConfidentialNotes(session.Roles))
        {
            return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Only leadership roles can create confidential student notes.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        var note = new StudentNote
        {
            TenantId = tenantId,
            StudentId = studentId,
            Category = string.IsNullOrWhiteSpace(request.Category) ? "general" : request.Category.Trim(),
            Content = request.Content.Trim(),
            IsConfidential = request.IsConfidential,
            CreatedByUserId = session.UserId,
            CreatedAtUtc = clock.UtcNow
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.StudentNotes.Add(note);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/students/{studentId}/notes", note);
    }

    public async Task<ServiceOutcome> UpdateNoteAsync(Guid studentId, Guid noteId, UpdateStudentNoteRequest request, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsWrite);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var note = await db.StudentNotes.FirstOrDefaultAsync(n => n.TenantId == tenantId && n.StudentId == studentId && n.Id == noteId, ct);
        if (note is null) { return ServiceOutcome.Fail(404, "NOTE_NOT_FOUND", "Not found", "Note not found."); }
        if ((note.IsConfidential || request.IsConfidential) && !StudentDomainRules.CanAccessConfidentialNotes(session.Roles))
        {
            return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Insufficient permission for confidential notes.");
        }

        note.Category = string.IsNullOrWhiteSpace(request.Category) ? note.Category : request.Category.Trim();
        note.Content = request.Content.Trim();
        note.IsConfidential = request.IsConfidential;
        note.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(note);
    }

    public async Task<ServiceOutcome> DeleteNoteAsync(Guid studentId, Guid noteId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsWrite);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var note = await db.StudentNotes.FirstOrDefaultAsync(n => n.TenantId == tenantId && n.StudentId == studentId && n.Id == noteId, ct);
        if (note is null) { return ServiceOutcome.Fail(404, "NOTE_NOT_FOUND", "Not found", "Note not found."); }
        if (note.IsConfidential && !StudentDomainRules.CanAccessConfidentialNotes(session.Roles))
        {
            return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Insufficient permission for confidential notes.");
        }

        db.StudentNotes.Remove(note);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(new { deleted = true, noteId });
    }

    public async Task<ServiceOutcome> ListDocumentsAsync(Guid studentId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsRead);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var docs = await db.StudentDocuments.AsNoTracking()
            .Where(d => d.TenantId == tenantId && d.StudentId == studentId)
            .OrderByDescending(d => d.UploadedAtUtc)
            .Select(d => new { d.Id, d.DocumentType, d.OriginalFileName, d.ContentType, d.SizeBytes, d.ScanStatus, d.UploadedByUserId, d.UploadedAtUtc })
            .ToListAsync(ct);
        return ServiceOutcome.Ok(docs);
    }

    public async Task<ServiceOutcome> DeleteDocumentAsync(Guid studentId, Guid documentId, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsWrite);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var doc = await db.StudentDocuments.FirstOrDefaultAsync(d => d.TenantId == tenantId && d.StudentId == studentId && d.Id == documentId, ct);
        if (doc is null) { return ServiceOutcome.Fail(404, "DOCUMENT_NOT_FOUND", "Not found", "Document not found."); }

        db.StudentDocuments.Remove(doc);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, null, session.UserId, "user",
            "student.document_deleted", "student_document", documentId.ToString("D"), "succeeded", doc.OriginalFileName, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(new { deleted = true, documentId });
    }

    public async Task<ServiceOutcome> UploadStudentDocumentAsync(Guid studentId, IFormFile file, string documentType, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsWrite);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var stream = file.OpenReadStream();
        ValidatedFileInfo validated;
        try { validated = await FileUploadValidator.ValidateAsync(stream, file.FileName, file.ContentType, cancellationToken: ct); }
        catch (DomainException ex) { return ServiceOutcome.Fail(400, ex.ErrorCode, "Invalid upload", ex.Message); }

        var scan = await scanner.ScanAsync(stream, validated.OriginalFileNameSanitized, ct);
        if (scan.Status == MalwareScanStatus.Infected)
        {
            return ServiceOutcome.Fail(422, "FILE_INFECTED", "Upload rejected", "Malware detected in uploaded file.");
        }

        var stored = await storage.PutPrivateObjectAsync(tenantId, "students", validated.SafeExtension, stream, validated.ContentType, ct);

        var doc = new StudentDocument
        {
            TenantId = tenantId,
            StudentId = studentId,
            DocumentType = string.IsNullOrWhiteSpace(documentType) ? "general" : documentType.Trim().ToLowerInvariant(),
            OriginalFileName = validated.OriginalFileNameSanitized,
            StorageObjectKey = stored.ObjectKey,
            ContentType = stored.ContentType,
            SizeBytes = stored.SizeBytes,
            Sha256Checksum = stored.Sha256Checksum,
            ScanStatus = scan.Status.ToString(),
            UploadedByUserId = session.UserId,
            UploadedAtUtc = clock.UtcNow
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.StudentDocuments.Add(doc);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ServiceOutcome.Created($"/api/v1/students/{studentId}/documents",
            new { doc.Id, doc.DocumentType, doc.OriginalFileName, doc.ContentType, doc.SizeBytes, doc.ScanStatus, doc.UploadedAtUtc });
    }

    public async Task<ServiceOutcome> GetStudentDocumentDownloadUrlAsync(Guid studentId, Guid documentId, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null || !session.ActiveTenantId.HasValue)
        {
            return err ?? ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution.");
        }

        Guid tenantId = session.ActiveTenantId.Value;
        bool allowed = authz.HasPermission(PermissionCodes.StudentsRead)
            || await guardianChecker.CanUserAccessStudentAsync(tenantId, session.UserId, studentId, ct);
        if (!allowed)
        {
            return ServiceOutcome.Fail(403, "DOCUMENT_ACCESS_DENIED", "Access denied", "You are not authorized to access this file.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var doc = await db.StudentDocuments.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == documentId && d.StudentId == studentId && d.TenantId == tenantId, ct);
        if (doc is null) { return ServiceOutcome.Fail(404, "DOCUMENT_NOT_FOUND", "Not found", "Document not found."); }
        if (doc.ScanStatus == nameof(MalwareScanStatus.Infected))
        {
            return ServiceOutcome.Fail(403, "DOCUMENT_QUARANTINED", "Access blocked", "Infected documents cannot be downloaded.");
        }

        var url = await storage.CreatePresignedDownloadUrlAsync(tenantId, doc.StorageObjectKey, TimeSpan.FromMinutes(5), ct);
        return ServiceOutcome.Ok(new { downloadUrl = url, expiresInSeconds = 300, doc.ScanStatus });
    }
}
