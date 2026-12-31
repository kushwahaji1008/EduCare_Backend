using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Ports;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.Modules.Learning.Contracts;
using EduCare.Modules.Learning.Domain;
using EduCare.Modules.Learning.Models;
using EduCare.Modules.Learning.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EduCare.Modules.Learning.Services;

public sealed class LearningAppService(
    IAuthorizationPolicyContext authz,
    LearningDbContext db,
    IClock clock,
    IStudentEnrollmentPort studentPort,
    ITeacherAllocationPort teacherAllocation,
    IAuditEventRecorder audit,
    LearningCacheHelper cache)
{
    private static readonly CreateCourseValidator CourseValidator = new();
    private static readonly CreateAssignmentValidator AssignmentValidator = new();

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckAuthenticated(IAuthorizationPolicyContext ctx)
    {
        var session = ctx.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA enrollment required", "Your role requires MFA enrollment before accessing this resource.")); }
        if (!session.ActiveTenantId.HasValue) { return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant scope required", "Select an active institution tenant to perform this action.")); }
        return (session, null);
    }

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckPermission(IAuthorizationPolicyContext ctx, string permissionCode)
    {
        var (session, err) = CheckAuthenticated(ctx);
        if (err is not null || session is null) { return (null, err); }
        if (!ctx.HasPermission(permissionCode)) { return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'.")); }
        return (session, null);
    }

    private async Task<HashSet<Guid>> GetPermittedStudentIdsAsync(Guid tenantId, Guid userId, CancellationToken ct)
    {
        var allowed = new HashSet<Guid>();
        Guid? selfId = await studentPort.FindLinkedStudentIdAsync(tenantId, userId, ct);
        if (selfId.HasValue) { allowed.Add(selfId.Value); }
        foreach (Guid childId in await studentPort.ListLinkedChildIdsAsync(tenantId, userId, ct))
        {
            allowed.Add(childId);
        }
        return allowed;
    }

    // ─── Courses, Modules & Lessons ───────────────────────────────────────────

    public async Task<ServiceOutcome> ListCoursesAsync(Guid? subjectId, string? status, CancellationToken ct)
    {
        var (_, err) = CheckAuthenticated(authz);
        if (err is not null) { return err; }
        bool isStaff = authz.HasPermission(PermissionCodes.LmsManage);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.LmsCourses.AsNoTracking().Include(c => c.Modules).ThenInclude(m => m.Lessons).AsQueryable();
        if (!isStaff) { q = q.Where(c => c.IsPublished || c.Status == CourseStatus.Published); }
        if (subjectId.HasValue) { q = q.Where(c => c.SubjectId == subjectId.Value); }
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<CourseStatus>(status, ignoreCase: true, out var st))
        {
            q = q.Where(c => c.Status == st);
        }

        var list = await q.OrderBy(c => c.Code).ToListAsync(ct);
        return ServiceOutcome.Ok(list.Select(c => ProjectCourse(c, includeUnpublished: isStaff)).ToList());
    }

    public async Task<ServiceOutcome> GetCourseByIdAsync(Guid courseId, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        bool isStaff = authz.HasPermission(PermissionCodes.LmsManage);

        if (!isStaff)
        {
            var cached = await cache.TryGetAsync<object>(LearningDomainRules.BuildCourseCacheKey(tenantId, courseId), ct);
            if (cached is not null) { return ServiceOutcome.Ok(cached); }
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var course = await db.LmsCourses.AsNoTracking().Include(c => c.Modules).ThenInclude(m => m.Lessons)
            .FirstOrDefaultAsync(c => c.Id == courseId, ct);
        if (course is null) { return ServiceOutcome.Fail(404, "COURSE_NOT_FOUND", "Not found", "Course not found."); }
        if (!isStaff && !LearningDomainRules.CanStudentAccessCourse(course.Status, course.IsPublished))
        {
            return ServiceOutcome.Fail(403, "COURSE_ACCESS_DENIED", "Access denied", "Unpublished courses cannot be accessed by students or parents.");
        }

        var projected = ProjectCourse(course, includeUnpublished: isStaff);
        if (!isStaff && LearningDomainRules.CanStudentAccessCourse(course.Status, course.IsPublished))
        {
            await cache.TrySetAsync(LearningDomainRules.BuildCourseCacheKey(tenantId, courseId), projected, LearningCacheHelper.CourseTtl, ct);
        }
        return ServiceOutcome.Ok(projected);
    }

    public async Task<ServiceOutcome> CreateCourseAsync(CreateLmsCourseRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.LmsManage);
        if (err is not null || session is null) { return err!; }
        var validation = await CourseValidator.ValidateAsync(req, ct);
        if (!validation.IsValid)
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Validation failed", string.Join(" ", validation.Errors.Select(e => e.ErrorMessage)));
        }

        var c = new LmsCourse
        {
            TenantId = session.ActiveTenantId!.Value,
            BranchId = req.BranchId,
            AcademicSessionId = req.AcademicSessionId,
            SubjectId = req.SubjectId,
            ScopeType = req.ScopeType?.Trim().ToLowerInvariant(),
            ScopeId = req.ScopeId,
            Code = req.Code.Trim().ToUpperInvariant(),
            Title = req.Title.Trim(),
            Description = req.Description?.Trim(),
            TargetProgram = req.TargetProgram?.Trim(),
            CoverImageObjectKey = req.CoverImageObjectKey,
            Status = CourseStatus.Draft,
            IsPublished = false,
            CreatedByUserId = session.UserId,
            CreatedAtUtc = clock.UtcNow,
            CreatedBy = session.UserId.ToString("D")
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.LmsCourses.Add(c);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/lms/courses/{c.Id}", ProjectCourse(c, includeUnpublished: true));
    }

    public async Task<ServiceOutcome> UpdateCourseAsync(Guid courseId, UpdateLmsCourseRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.LmsManage);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var c = await db.LmsCourses.Include(x => x.Modules).ThenInclude(m => m.Lessons).FirstOrDefaultAsync(x => x.Id == courseId, ct);
        if (c is null) { return ServiceOutcome.Fail(404, "COURSE_NOT_FOUND", "Not found", "Course not found."); }

        c.Title = req.Title.Trim();
        c.Description = req.Description?.Trim();
        c.TargetProgram = req.TargetProgram?.Trim();
        c.CoverImageObjectKey = req.CoverImageObjectKey;
        c.Status = req.Status;
        c.IsPublished = req.IsPublished || req.Status == CourseStatus.Published;
        c.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await cache.InvalidateCourseAsync(tenantId, courseId, ct);
        return ServiceOutcome.Ok(ProjectCourse(c, includeUnpublished: true));
    }

    public async Task<ServiceOutcome> CreateModuleAsync(Guid courseId, CreateModuleRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.LmsManage);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        bool exists = await db.LmsCourses.AsNoTracking().AnyAsync(c => c.Id == courseId, ct);
        if (!exists) { return ServiceOutcome.Fail(404, "COURSE_NOT_FOUND", "Not found", "Course not found."); }

        var m = new LmsModule
        {
            TenantId = tenantId,
            LmsCourseId = courseId,
            Title = req.Title.Trim(),
            SortOrder = req.SortOrder,
            IsPublished = req.IsPublished,
            CreatedAtUtc = clock.UtcNow,
            CreatedBy = session.UserId.ToString("D")
        };
        db.LmsModules.Add(m);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await cache.InvalidateCourseAsync(tenantId, courseId, ct);
        return ServiceOutcome.Created($"/api/v1/lms/modules/{m.Id}", m);
    }

    public async Task<ServiceOutcome> UpdateModuleAsync(Guid moduleId, UpdateModuleRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.LmsManage);
        if (err is not null || session is null) { return err!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var m = await db.LmsModules.FirstOrDefaultAsync(x => x.Id == moduleId, ct);
        if (m is null) { return ServiceOutcome.Fail(404, "MODULE_NOT_FOUND", "Not found", "Module not found."); }
        m.Title = req.Title.Trim();
        m.SortOrder = req.SortOrder;
        m.IsPublished = req.IsPublished;
        m.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await cache.InvalidateCourseAsync(session.ActiveTenantId!.Value, m.LmsCourseId, ct);
        return ServiceOutcome.Ok(m);
    }

    public async Task<ServiceOutcome> CreateLessonAsync(Guid moduleId, CreateLessonRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.LmsManage);
        if (err is not null || session is null) { return err!; }
        var (urlOk, safeEmbed, urlErr) = LearningDomainRules.ValidateVideoUrl(req.ApprovedVideoUrl);
        if (!urlOk)
        {
            return ServiceOutcome.Fail(400, "INVALID_VIDEO_URL", "Invalid video URL", urlErr ?? "Only allowlisted HTTPS video providers (YouTube, Vimeo) are permitted.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var mod = await db.LmsModules.AsNoTracking().FirstOrDefaultAsync(m => m.Id == moduleId, ct);
        if (mod is null) { return ServiceOutcome.Fail(404, "MODULE_NOT_FOUND", "Not found", "Module not found."); }

        var l = new LmsLesson
        {
            TenantId = tenantId,
            LmsModuleId = moduleId,
            Title = req.Title.Trim(),
            ContentType = req.ContentType.Trim().ToLowerInvariant(),
            ContentBody = req.ContentBody,
            ApprovedVideoUrl = safeEmbed,
            MaterialObjectKey = req.MaterialObjectKey?.Trim(),
            SortOrder = req.SortOrder,
            DurationMinutes = req.DurationMinutes,
            IsPublished = req.IsPublished,
            CreatedAtUtc = clock.UtcNow,
            CreatedBy = session.UserId.ToString("D")
        };
        db.LmsLessons.Add(l);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await cache.InvalidateCourseAsync(tenantId, mod.LmsCourseId, ct);
        return ServiceOutcome.Created($"/api/v1/lms/lessons/{l.Id}", l);
    }

    public async Task<ServiceOutcome> UpdateLessonAsync(Guid lessonId, UpdateLessonRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.LmsManage);
        if (err is not null || session is null) { return err!; }
        var (urlOk, safeEmbed, urlErr) = LearningDomainRules.ValidateVideoUrl(req.ApprovedVideoUrl);
        if (!urlOk)
        {
            return ServiceOutcome.Fail(400, "INVALID_VIDEO_URL", "Invalid video URL", urlErr ?? "Only allowlisted HTTPS video providers are permitted.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var l = await db.LmsLessons.FirstOrDefaultAsync(x => x.Id == lessonId, ct);
        if (l is null) { return ServiceOutcome.Fail(404, "LESSON_NOT_FOUND", "Not found", "Lesson not found."); }
        var mod = await db.LmsModules.AsNoTracking().FirstAsync(m => m.Id == l.LmsModuleId, ct);

        l.Title = req.Title.Trim();
        l.ContentType = req.ContentType.Trim().ToLowerInvariant();
        l.ContentBody = req.ContentBody;
        l.ApprovedVideoUrl = safeEmbed;
        l.MaterialObjectKey = req.MaterialObjectKey?.Trim();
        l.SortOrder = req.SortOrder;
        l.DurationMinutes = req.DurationMinutes;
        l.IsPublished = req.IsPublished;
        l.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await cache.InvalidateCourseAsync(session.ActiveTenantId!.Value, mod.LmsCourseId, ct);
        return ServiceOutcome.Ok(l);
    }

    // ─── Progress Tracking (Published-Only Denominator + Redis Cache) ─────────

    public async Task<ServiceOutcome> CompleteLessonAsync(Guid lessonId, CompleteLessonRequest req, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        Guid effectiveStudentId;
        bool isStaff = authz.HasPermission(PermissionCodes.LmsManage);
        if (isStaff)
        {
            effectiveStudentId = req.StudentId;
        }
        else
        {
            Guid? selfStudentId = await studentPort.FindLinkedStudentIdAsync(tenantId, session.UserId, ct);
            if (!selfStudentId.HasValue || (req.StudentId != Guid.Empty && req.StudentId != selfStudentId.Value))
            {
                return ServiceOutcome.Fail(403, "COURSE_ACCESS_DENIED", "Access denied", "Only a linked student or authorized teacher may record lesson completion.");
            }
            effectiveStudentId = selfStudentId.Value;
        }

        Guid courseId;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            var lesson = await db.LmsLessons.AsNoTracking().FirstOrDefaultAsync(l => l.Id == lessonId, ct);
            if (lesson is null) { return ServiceOutcome.Fail(404, "LESSON_NOT_FOUND", "Not found", "Lesson not found."); }
            var mod = await db.LmsModules.AsNoTracking().FirstOrDefaultAsync(m => m.Id == lesson.LmsModuleId, ct);
            if (mod is null) { return ServiceOutcome.Fail(404, "MODULE_NOT_FOUND", "Not found", "Parent module not found."); }
            var course = await db.LmsCourses.AsNoTracking().FirstOrDefaultAsync(c => c.Id == mod.LmsCourseId, ct);
            if (course is null) { return ServiceOutcome.Fail(404, "COURSE_NOT_FOUND", "Not found", "Parent course not found."); }
            if (!isStaff && (!LearningDomainRules.CanStudentAccessCourse(course.Status, course.IsPublished) || !mod.IsPublished || !lesson.IsPublished))
            {
                return ServiceOutcome.Fail(403, "COURSE_ACCESS_DENIED", "Access denied", "Unpublished lessons cannot be completed.");
            }

            courseId = course.Id;
            bool exists = await db.LessonCompletions.AnyAsync(c => c.LmsLessonId == lessonId && c.StudentId == effectiveStudentId, ct);
            if (!exists)
            {
                db.LessonCompletions.Add(new LessonCompletion
                {
                    TenantId = tenantId,
                    LmsLessonId = lessonId,
                    StudentId = effectiveStudentId,
                    CompletedAtUtc = clock.UtcNow
                });
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
        }

        await cache.InvalidateProgressAsync(tenantId, effectiveStudentId, courseId, ct);
        return await GetCourseProgressAsync(courseId, effectiveStudentId, ct);
    }

    public async Task<ServiceOutcome> GetCourseProgressAsync(Guid courseId, Guid studentId, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        if (!authz.HasPermission(PermissionCodes.LmsManage) && !authz.HasPermission(PermissionCodes.StudentsRead))
        {
            Guid? selfId = await studentPort.FindLinkedStudentIdAsync(tenantId, session.UserId, ct);
            bool allowed = selfId == studentId || await studentPort.CanUserAccessStudentAsync(tenantId, session.UserId, studentId, ct);
            if (!allowed)
            {
                return ServiceOutcome.Fail(403, "COURSE_ACCESS_DENIED", "Access denied", "You may only view your own or linked child's course progress.");
            }
        }

        string key = LearningDomainRules.BuildProgressCacheKey(tenantId, studentId, courseId);
        var cached = await cache.TryGetAsync<object>(key, ct);
        if (cached is not null) { return ServiceOutcome.Ok(cached); }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var publishedLessonIds = await db.LmsLessons.AsNoTracking()
            .Where(l => l.IsPublished && db.LmsModules.Any(m => m.Id == l.LmsModuleId && m.LmsCourseId == courseId && m.IsPublished))
            .Select(l => l.Id)
            .ToListAsync(ct);

        var completedIds = publishedLessonIds.Count == 0
            ? []
            : await db.LessonCompletions.AsNoTracking()
                .Where(c => c.StudentId == studentId && publishedLessonIds.Contains(c.LmsLessonId))
                .Select(c => c.LmsLessonId)
                .ToListAsync(ct);

        decimal pct = LearningDomainRules.ComputeCourseCompletionPercentage(completedIds.Count, publishedLessonIds.Count);
        var result = new
        {
            courseId,
            studentId,
            totalLessons = publishedLessonIds.Count,
            completedLessons = completedIds.Count,
            progressPercent = pct,
            completedLessonIds = completedIds
        };

        await cache.TrySetAsync(key, result, LearningCacheHelper.ProgressTtl, ct);
        return ServiceOutcome.Ok(result);
    }

    // ─── Assignments, Submissions & Grading ───────────────────────────────────

    public async Task<ServiceOutcome> ListAssignmentsAsync(AssignmentStatus? status, Guid? subjectId, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        bool isStaff = authz.HasPermission(PermissionCodes.LmsManage);
        HashSet<Guid> allowedStudentIds = isStaff ? [] : await GetPermittedStudentIdsAsync(tenantId, session.UserId, ct);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.Assignments.AsNoTracking().Include(a => a.Submissions).AsQueryable();
        if (!isStaff) { q = q.Where(a => a.Status == AssignmentStatus.Published || a.Status == AssignmentStatus.Closed); }
        if (status.HasValue) { q = q.Where(a => a.Status == status.Value); }
        if (subjectId.HasValue) { q = q.Where(a => a.SubjectId == subjectId.Value); }

        var list = await q.OrderByDescending(a => a.DueAtUtc).Take(100).ToListAsync(ct);
        if (isStaff) { return ServiceOutcome.Ok(list); }

        return ServiceOutcome.Ok(list.Select(a => new
        {
            a.Id, a.BranchId, a.LmsCourseId, a.SubjectId, a.Title, a.Instructions,
            a.AttachmentObjectKey, a.MaxMarks, a.DueAtUtc, a.AllowLateSubmission, status = a.Status.ToString(),
            submissions = a.Submissions.Where(s => allowedStudentIds.Contains(s.StudentId)).ToList()
        }).ToList());
    }

    public async Task<ServiceOutcome> GetAssignmentAsync(Guid assignmentId, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var a = await db.Assignments.AsNoTracking().Include(x => x.Submissions).FirstOrDefaultAsync(x => x.Id == assignmentId, ct);
        if (a is null) { return ServiceOutcome.Fail(404, "ASSIGNMENT_NOT_FOUND", "Not found", "Assignment not found."); }
        if (authz.HasPermission(PermissionCodes.LmsManage)) { return ServiceOutcome.Ok(a); }

        var allowedIds = await GetPermittedStudentIdsAsync(session.ActiveTenantId!.Value, session.UserId, ct);
        return ServiceOutcome.Ok(new
        {
            a.Id, a.BranchId, a.LmsCourseId, a.SubjectId, a.Title, a.Instructions,
            a.AttachmentObjectKey, a.MaxMarks, a.DueAtUtc, a.AllowLateSubmission, status = a.Status.ToString(),
            submissions = a.Submissions.Where(s => allowedIds.Contains(s.StudentId)).ToList()
        });
    }

    public async Task<ServiceOutcome> CreateAssignmentAsync(CreateAssignmentRequest req, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.LmsManage);
        if (err is not null || session is null) { return err!; }
        var validation = await AssignmentValidator.ValidateAsync(req, ct);
        if (!validation.IsValid)
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Validation failed", string.Join(" ", validation.Errors.Select(e => e.ErrorMessage)));
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        var a = new Assignment
        {
            TenantId = tenantId,
            BranchId = req.BranchId,
            LmsCourseId = req.LmsCourseId,
            SubjectId = req.SubjectId,
            ScopeType = req.ScopeType?.Trim().ToLowerInvariant(),
            ScopeId = req.ScopeId,
            Title = req.Title.Trim(),
            Instructions = req.Instructions.Trim(),
            AttachmentObjectKey = req.AttachmentObjectKey,
            MaxMarks = req.MaxMarks,
            DueAtUtc = req.DueAtUtc,
            AllowLateSubmission = req.AllowLateSubmission,
            Status = req.Status,
            CreatedByUserId = session.UserId,
            CreatedAtUtc = clock.UtcNow,
            CreatedBy = session.UserId.ToString("D")
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Assignments.Add(a);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        if (a.Status == AssignmentStatus.Published)
        {
            await audit.RecordAsync(tenantId, a.BranchId, session.UserId, "user", "lms.assignment.published",
                "assignment", a.Id.ToString("D"), "succeeded", a.Title, correlationId, null,
                outboxEventType: "AssignmentPublished",
                outboxPayloadJson: JsonSerializer.Serialize(new { tenantId, assignmentId = a.Id, a.Title, a.DueAtUtc }),
                cancellationToken: ct);
        }

        return ServiceOutcome.Created($"/api/v1/assignments/{a.Id}", a);
    }

    public async Task<ServiceOutcome> ListSubmissionsAsync(Guid assignmentId, CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.LmsManage);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var subs = await db.AssignmentSubmissions.AsNoTracking()
            .Where(s => s.AssignmentId == assignmentId)
            .OrderByDescending(s => s.SubmittedAtUtc)
            .ToListAsync(ct);
        return ServiceOutcome.Ok(subs);
    }

    public async Task<ServiceOutcome> SubmitAssignmentAsync(Guid assignmentId, SubmitAssignmentRequest req, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        Guid effectiveStudentId;
        if (authz.HasPermission(PermissionCodes.LmsManage))
        {
            effectiveStudentId = req.StudentId;
        }
        else
        {
            Guid? selfId = await studentPort.FindLinkedStudentIdAsync(tenantId, session.UserId, ct);
            if (!selfId.HasValue || (req.StudentId != Guid.Empty && req.StudentId != selfId.Value))
            {
                return ServiceOutcome.Fail(403, "STUDENT_NOT_ENROLLED", "Access denied", "You may only submit assignments for your own linked student account.");
            }
            effectiveStudentId = selfId.Value;
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var assignment = await db.Assignments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == assignmentId, ct);
        if (assignment is null) { return ServiceOutcome.Fail(404, "ASSIGNMENT_NOT_FOUND", "Not found", "Assignment not found."); }

        var (allowed, isLate, errCode, errMsg) = LearningDomainRules.EvaluateSubmissionWindow(
            assignment.Status, assignment.DueAtUtc, assignment.AllowLateSubmission, clock.UtcNow);
        if (!allowed)
        {
            return ServiceOutcome.Fail(errCode == "LATE_SUBMISSION_BLOCKED" ? 409 : 400, errCode!, "Submission blocked", errMsg!);
        }

        var existing = await db.AssignmentSubmissions
            .FirstOrDefaultAsync(s => s.AssignmentId == assignmentId && s.StudentId == effectiveStudentId, ct);
        if (existing is not null)
        {
            if (!LearningDomainRules.CanResubmit(existing.Status))
            {
                return ServiceOutcome.Fail(409, "SUBMISSION_ALREADY_GRADED", "Already graded", "Graded submissions cannot be overwritten.");
            }

            existing.PreviousSubmissionJson = JsonSerializer.Serialize(new
            {
                existing.VersionNumber,
                existing.TextResponse,
                existing.AttachmentObjectKey,
                existing.SubmittedAtUtc
            });
            existing.VersionNumber++;
            existing.TextResponse = req.TextResponse;
            existing.AttachmentObjectKey = req.AttachmentObjectKey;
            existing.IsLate = isLate;
            existing.Status = isLate ? "Late" : "Submitted";
            existing.SubmittedAtUtc = clock.UtcNow;
            existing.UpdatedAtUtc = clock.UtcNow;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ServiceOutcome.Ok(existing);
        }

        var sub = new AssignmentSubmission
        {
            TenantId = tenantId,
            AssignmentId = assignmentId,
            StudentId = effectiveStudentId,
            TextResponse = req.TextResponse,
            AttachmentObjectKey = req.AttachmentObjectKey,
            Status = isLate ? "Late" : "Submitted",
            IsLate = isLate,
            VersionNumber = 1,
            SubmittedAtUtc = clock.UtcNow
        };
        db.AssignmentSubmissions.Add(sub);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/lms/submissions/{sub.Id}", sub);
    }

    public async Task<ServiceOutcome> GradeSubmissionAsync(Guid submissionId, GradeSubmissionRequest req, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.LmsManage);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var sub = await db.AssignmentSubmissions.FirstOrDefaultAsync(s => s.Id == submissionId, ct);
        if (sub is null) { return ServiceOutcome.Fail(404, "SUBMISSION_NOT_FOUND", "Not found", "Submission not found."); }
        var assignment = await db.Assignments.AsNoTracking().FirstAsync(a => a.Id == sub.AssignmentId, ct);
        if (!LearningDomainRules.IsValidGrade(req.MarksAwarded, assignment.MaxMarks))
        {
            return ServiceOutcome.Fail(400, "INVALID_GRADE", "Invalid grade", $"Marks must be between 0 and {assignment.MaxMarks}.");
        }

        decimal? prevMarks = sub.MarksAwarded;
        sub.MarksAwarded = decimal.Round(req.MarksAwarded, 4);
        sub.Feedback = req.Feedback?.Trim();
        sub.Status = "Graded";
        sub.GradedByUserId = session.UserId;
        sub.GradedAtUtc = clock.UtcNow;
        sub.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, assignment.BranchId, session.UserId, "user", "lms.assignment.graded",
            "assignment_submission", sub.Id.ToString("D"), "succeeded",
            $"marks={prevMarks}->{sub.MarksAwarded}", correlationId, null,
            outboxEventType: "AssignmentGraded",
            outboxPayloadJson: JsonSerializer.Serialize(new { tenantId, assignmentId = assignment.Id, submissionId = sub.Id, sub.StudentId, sub.MarksAwarded }),
            cancellationToken: ct);
        return ServiceOutcome.Ok(sub);
    }

    // ─── Threaded Doubt Tickets ───────────────────────────────────────────────

    public async Task<ServiceOutcome> ListDoubtsAsync(DoubtStatus? status, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        bool isStaff = authz.HasPermission(PermissionCodes.LmsManage);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.DoubtTickets.AsNoTracking().Include(d => d.Messages).AsQueryable();
        if (status.HasValue) { q = q.Where(d => d.Status == status.Value); }
        if (!isStaff)
        {
            var allowedIds = await GetPermittedStudentIdsAsync(tenantId, session.UserId, ct);
            q = q.Where(d => allowedIds.Contains(d.StudentId));
        }

        return ServiceOutcome.Ok(await q.OrderByDescending(d => d.CreatedAtUtc).Take(100).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> GetDoubtByIdAsync(Guid ticketId, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var d = await db.DoubtTickets.AsNoTracking().Include(x => x.Messages.OrderBy(m => m.CreatedAtUtc)).FirstOrDefaultAsync(x => x.Id == ticketId, ct);
        if (d is null) { return ServiceOutcome.Fail(404, "DOUBT_TICKET_NOT_FOUND", "Not found", "Doubt ticket not found."); }
        if (!authz.HasPermission(PermissionCodes.LmsManage))
        {
            var allowed = await GetPermittedStudentIdsAsync(tenantId, session.UserId, ct);
            if (!allowed.Contains(d.StudentId))
            {
                return ServiceOutcome.Fail(403, "DOUBT_ACCESS_DENIED", "Access denied", "You may only view your own or linked child's doubt ticket.");
            }
        }
        return ServiceOutcome.Ok(d);
    }

    public async Task<ServiceOutcome> CreateDoubtAsync(CreateDoubtRequest req, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        Guid effectiveStudentId;
        if (authz.HasPermission(PermissionCodes.LmsManage))
        {
            effectiveStudentId = req.StudentId;
        }
        else
        {
            Guid? selfId = await studentPort.FindLinkedStudentIdAsync(tenantId, session.UserId, ct);
            if (!selfId.HasValue || (req.StudentId != Guid.Empty && req.StudentId != selfId.Value))
            {
                return ServiceOutcome.Fail(403, "DOUBT_ACCESS_DENIED", "Access denied", "You may only create doubt tickets for your own linked student account.");
            }
            effectiveStudentId = selfId.Value;
        }

        // Route automatically to subject teacher when allocation exists (never invent teachers)
        Guid? routedTeacherUserId = null;
        if (req.SubjectId.HasValue)
        {
            var teachers = await teacherAllocation.GetAllocatedTeachersAsync(tenantId, null, null, req.SubjectId.Value, ct);
            routedTeacherUserId = teachers.FirstOrDefault(t => t.TeacherUserId.HasValue)?.TeacherUserId;
        }

        var now = clock.UtcNow;
        var d = new DoubtTicket
        {
            TenantId = tenantId,
            StudentId = effectiveStudentId,
            SubjectId = req.SubjectId,
            LmsLessonId = req.LmsLessonId,
            Title = string.IsNullOrWhiteSpace(req.Title) ? req.SubjectTopic.Trim() : req.Title.Trim(),
            SubjectTopic = req.SubjectTopic.Trim(),
            QuestionText = req.QuestionText.Trim(),
            AssignedMentorUserId = routedTeacherUserId,
            Status = DoubtStatus.Open,
            CreatedAtUtc = now,
            CreatedBy = session.UserId.ToString("D")
        };
        d.Messages.Add(new DoubtMessage
        {
            TenantId = tenantId,
            DoubtTicketId = d.Id,
            SenderUserId = session.UserId,
            SenderRole = authz.HasPermission(PermissionCodes.LmsManage) ? "Teacher" : "Student",
            MessageText = req.QuestionText.Trim(),
            CreatedAtUtc = now,
            CreatedBy = session.UserId.ToString("D")
        });

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.DoubtTickets.Add(d);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/doubts/{d.Id}", d);
    }

    public async Task<ServiceOutcome> AddDoubtMessageAsync(Guid ticketId, AddDoubtMessageRequest req, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        bool isStaff = authz.HasPermission(PermissionCodes.LmsManage);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var d = await db.DoubtTickets.FirstOrDefaultAsync(x => x.Id == ticketId, ct);
        if (d is null) { return ServiceOutcome.Fail(404, "DOUBT_TICKET_NOT_FOUND", "Not found", "Doubt ticket not found."); }
        if (!isStaff)
        {
            var allowed = await GetPermittedStudentIdsAsync(tenantId, session.UserId, ct);
            if (!allowed.Contains(d.StudentId))
            {
                return ServiceOutcome.Fail(403, "DOUBT_ACCESS_DENIED", "Access denied", "You cannot reply to another student's doubt.");
            }
        }

        var now = clock.UtcNow;
        var msg = new DoubtMessage
        {
            TenantId = tenantId,
            DoubtTicketId = ticketId,
            SenderUserId = session.UserId,
            SenderRole = isStaff ? "Teacher" : "Student",
            MessageText = req.MessageText.Trim(),
            AttachmentObjectKey = req.AttachmentObjectKey,
            CreatedAtUtc = now,
            CreatedBy = session.UserId.ToString("D")
        };
        db.DoubtMessages.Add(msg);

        if (isStaff)
        {
            d.MentorAnswer = req.MessageText.Trim();
            d.AssignedMentorUserId ??= session.UserId;
            d.Status = DoubtStatus.Answered;
            d.AnsweredAtUtc = now;
        }
        d.UpdatedAtUtc = now;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        if (isStaff)
        {
            await audit.RecordAsync(tenantId, null, session.UserId, "user", "lms.doubt.replied",
                "doubt_ticket", ticketId.ToString("D"), "succeeded", d.Title, correlationId, null,
                outboxEventType: "DoubtReplied",
                outboxPayloadJson: JsonSerializer.Serialize(new { tenantId, ticketId, d.StudentId }),
                cancellationToken: ct);
        }

        return ServiceOutcome.Created($"/api/v1/doubts/{ticketId}/messages", msg);
    }

    public async Task<ServiceOutcome> UpdateDoubtStatusAsync(Guid ticketId, UpdateDoubtStatusRequest req, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var d = await db.DoubtTickets.FirstOrDefaultAsync(x => x.Id == ticketId, ct);
        if (d is null) { return ServiceOutcome.Fail(404, "DOUBT_TICKET_NOT_FOUND", "Not found", "Doubt ticket not found."); }
        if (!authz.HasPermission(PermissionCodes.LmsManage))
        {
            var allowed = await GetPermittedStudentIdsAsync(tenantId, session.UserId, ct);
            if (!allowed.Contains(d.StudentId))
            {
                return ServiceOutcome.Fail(403, "DOUBT_ACCESS_DENIED", "Access denied", "Not authorized to update this ticket.");
            }
        }
        if (!LearningDomainRules.CanTransitionDoubt(d.Status, req.Status))
        {
            return ServiceOutcome.Fail(409, "INVALID_DOUBT_TRANSITION", "Invalid transition", $"Cannot move doubt from {d.Status} to {req.Status}.");
        }

        d.Status = req.Status;
        if (req.Status == DoubtStatus.Resolved) { d.ResolvedAtUtc = clock.UtcNow; }
        d.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(d);
    }

    public Task<ServiceOutcome> AnswerDoubtAsync(Guid doubtId, AnswerDoubtRequest req, string correlationId, CancellationToken ct) =>
        AddDoubtMessageAsync(doubtId, new AddDoubtMessageRequest(req.MentorAnswer), correlationId, ct);

    // ─── LMS Analytics ────────────────────────────────────────────────────────

    public async Task<ServiceOutcome> GetLmsAnalyticsAsync(CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.LmsManage);
        if (err is not null) { return err; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        int totalCourses = await db.LmsCourses.AsNoTracking().CountAsync(ct);
        int publishedCourses = await db.LmsCourses.AsNoTracking().CountAsync(c => c.IsPublished || c.Status == CourseStatus.Published, ct);
        int totalLessons = await db.LmsLessons.AsNoTracking().CountAsync(l => l.IsPublished, ct);
        int totalAssignments = await db.Assignments.AsNoTracking().CountAsync(ct);
        int totalSubmissions = await db.AssignmentSubmissions.AsNoTracking().CountAsync(ct);
        int gradedSubmissions = await db.AssignmentSubmissions.AsNoTracking().CountAsync(s => s.Status == "Graded", ct);
        int openDoubts = await db.DoubtTickets.AsNoTracking().CountAsync(d => d.Status == DoubtStatus.Open, ct);
        int resolvedDoubts = await db.DoubtTickets.AsNoTracking().CountAsync(d => d.Status == DoubtStatus.Resolved || d.Status == DoubtStatus.Closed, ct);

        return ServiceOutcome.Ok(new
        {
            totalCourses,
            publishedCourses,
            totalPublishedLessons = totalLessons,
            totalAssignments,
            totalSubmissions,
            gradedSubmissions,
            pendingGrading = Math.Max(0, totalSubmissions - gradedSubmissions),
            gradingRatePercent = totalSubmissions > 0 ? decimal.Round(gradedSubmissions * 100m / totalSubmissions, 2) : 0m,
            openDoubts,
            resolvedDoubts
        });
    }

    // ─── Preserved Coaching & School Extras ───────────────────────────────────

    public async Task<ServiceOutcome> ListCoachingBatchesAsync(CancellationToken ct)
    {
        var (_, err) = CheckAuthenticated(authz);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.CoachingBatchProfiles.AsNoTracking().OrderBy(b => b.BatchCode).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateCoachingBatchAsync(CreateCoachingBatchRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }
        var b = new CoachingBatchProfile { TenantId = session.ActiveTenantId!.Value, BranchId = req.BranchId, AcademicBatchId = req.AcademicBatchId, BatchCode = req.BatchCode.Trim().ToUpperInvariant(), BatchName = req.BatchName.Trim(), MaxCapacity = Math.Max(1, req.MaxCapacity) };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.CoachingBatchProfiles.Add(b);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/coaching/batches/{b.Id}", b);
    }

    public async Task<ServiceOutcome> BookTrialClassAsync(Guid batchId, BookTrialClassRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.AdmissionsManage);
        if (err is not null || session is null) { return err!; }
        var trial = new TrialClassBooking { TenantId = session.ActiveTenantId!.Value, CoachingBatchProfileId = batchId, LeadId = req.LeadId, ProspectName = req.ProspectName.Trim(), ScheduledAtUtc = req.ScheduledAtUtc };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.TrialClassBookings.Add(trial);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/coaching/trials", trial);
    }

    public async Task<ServiceOutcome> TransferBatchAsync(TransferBatchRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var from = await db.CoachingBatchProfiles.FirstOrDefaultAsync(b => b.Id == req.FromBatchProfileId, ct);
        var to = await db.CoachingBatchProfiles.FirstOrDefaultAsync(b => b.Id == req.ToBatchProfileId, ct);
        if (from is null || to is null) { return ServiceOutcome.Fail(404, "BATCH_NOT_FOUND", "Not found", "Source or destination batch not found."); }
        if (to.EnrolledCount >= to.MaxCapacity) { return ServiceOutcome.Fail(409, "BATCH_FULL", "Capacity reached", "Destination batch has reached maximum capacity."); }
        if (from.EnrolledCount > 0) { from.EnrolledCount--; }
        to.EnrolledCount++;
        var rec = new BatchTransferRecord { TenantId = session.ActiveTenantId!.Value, StudentId = req.StudentId, FromBatchProfileId = from.Id, ToBatchProfileId = to.Id, Reason = req.Reason.Trim(), ApprovedByUserId = session.UserId, TransferredAtUtc = clock.UtcNow };
        db.BatchTransferRecords.Add(rec);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(rec);
    }

    public async Task<ServiceOutcome> ListHousesAsync(CancellationToken ct)
    {
        var (_, err) = CheckAuthenticated(authz);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.SchoolHouses.AsNoTracking().OrderBy(h => h.Name).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateHouseAsync(CreateSchoolHouseRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }
        var h = new SchoolHouse { TenantId = session.ActiveTenantId!.Value, Name = req.Name.Trim(), ColorHex = req.ColorHex.Trim() };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.SchoolHouses.Add(h);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/school/houses", h);
    }

    public async Task<ServiceOutcome> ListActivitiesAsync(CancellationToken ct)
    {
        var (_, err) = CheckAuthenticated(authz);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.SchoolActivities.AsNoTracking().OrderByDescending(a => a.ScheduledDate).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateActivityAsync(CreateSchoolActivityRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }
        var a = new SchoolActivity { TenantId = session.ActiveTenantId!.Value, SchoolHouseId = req.SchoolHouseId, Title = req.Title.Trim(), Category = req.Category.Trim(), ScheduledDate = req.ScheduledDate };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.SchoolActivities.Add(a);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/school/activities", a);
    }

    public async Task<ServiceOutcome> ListDiaryAsync(CancellationToken ct)
    {
        var (_, err) = CheckAuthenticated(authz);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.SchoolDiaryEntries.AsNoTracking().OrderByDescending(d => d.EntryDate).Take(100).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateDiaryAsync(CreateDiaryEntryRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }
        var d = new SchoolDiaryEntry { TenantId = session.ActiveTenantId!.Value, BranchId = req.BranchId, TargetClassSection = req.TargetClassSection.Trim(), EntryDate = req.EntryDate, Summary = req.Summary.Trim(), AuthorUserId = session.UserId, CreatedAtUtc = clock.UtcNow };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.SchoolDiaryEntries.Add(d);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/school/diary", d);
    }

    public async Task<ServiceOutcome> ListPtmAsync(CancellationToken ct)
    {
        var (_, err) = CheckAuthenticated(authz);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.PtmBookings.AsNoTracking().OrderByDescending(p => p.SlotStartUtc).Take(100).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> BookPtmAsync(BookPtmRequest req, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        Guid effectiveGuardianUserId = req.GuardianUserId;
        bool isStaff = authz.HasPermission(PermissionCodes.LmsManage) || authz.HasPermission(PermissionCodes.StudentsWrite);
        if (!isStaff)
        {
            if (!await studentPort.CanUserAccessStudentAsync(tenantId, session.UserId, req.StudentId, ct))
            {
                return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "You may only book PTMs for your own linked children.");
            }
            effectiveGuardianUserId = session.UserId;
        }

        var p = new PtmBooking { TenantId = tenantId, TeacherUserId = req.TeacherUserId, StudentId = req.StudentId, GuardianUserId = effectiveGuardianUserId, SlotStartUtc = req.SlotStartUtc, DurationMinutes = Math.Clamp(req.DurationMinutes, 10, 60) };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.PtmBookings.Add(p);
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return ServiceOutcome.Fail(409, "SLOT_UNAVAILABLE", "Already booked", "That PTM slot is already reserved.");
        }
        return ServiceOutcome.Created("/api/v1/school/ptm", p);
    }

    public async Task<ServiceOutcome> ListCertificatesAsync(CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.StudentsRead);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.StudentCertificates.AsNoTracking().OrderByDescending(c => c.IssuedAtUtc).Take(100).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> IssueCertificateAsync(IssueCertificateRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.StudentsWrite);
        if (err is not null || session is null) { return err!; }
        DateTimeOffset now = clock.UtcNow;
        var cert = new StudentCertificate { TenantId = session.ActiveTenantId!.Value, StudentId = req.StudentId, CertificateType = req.CertificateType.Trim(), CertificateNumber = $"CERT-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}", IssuedByUserId = session.UserId, IssuedAtUtc = now };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.StudentCertificates.Add(cert);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/school/certificates", cert);
    }

    public async Task<ServiceOutcome> ListPromotionsAsync(CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.StudentsRead);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.StudentPromotionRecords.AsNoTracking().OrderByDescending(p => p.DecidedAtUtc).Take(100).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> RecordPromotionAsync(RecordPromotionRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.StudentsWrite);
        if (err is not null || session is null) { return err!; }
        var pr = new StudentPromotionRecord { TenantId = session.ActiveTenantId!.Value, StudentId = req.StudentId, FromSessionClass = req.FromSessionClass.Trim(), ToSessionClass = req.ToSessionClass.Trim(), Outcome = req.Outcome.Trim(), DecidedByUserId = session.UserId, DecidedAtUtc = clock.UtcNow };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.StudentPromotionRecords.Add(pr);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/school/promotions", pr);
    }

    private static object ProjectCourse(LmsCourse c, bool includeUnpublished) => new
    {
        c.Id,
        c.Code,
        c.Title,
        c.Description,
        c.TargetProgram,
        c.BranchId,
        c.SubjectId,
        c.ScopeType,
        c.ScopeId,
        c.CoverImageObjectKey,
        status = c.Status.ToString(),
        isPublished = c.IsPublished || c.Status == CourseStatus.Published,
        c.CreatedAtUtc,
        modules = c.Modules
            .Where(m => includeUnpublished || m.IsPublished)
            .OrderBy(m => m.SortOrder)
            .Select(m => new
            {
                m.Id,
                m.LmsCourseId,
                m.Title,
                m.SortOrder,
                m.IsPublished,
                lessons = m.Lessons
                    .Where(l => includeUnpublished || l.IsPublished)
                    .OrderBy(l => l.SortOrder)
                    .ToList()
            }).ToList()
    };
}
