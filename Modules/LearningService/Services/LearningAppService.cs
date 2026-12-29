using EduCore.BuildingBlocks.Abstractions.Ports;
using EduCore.BuildingBlocks.Security;
using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.BuildingBlocks.Domain.Exceptions;
using EduCore.BuildingBlocks.Abstractions.Security;
using EduCore.Modules.Learning.Contracts;
using EduCore.Modules.Learning.Domain;
using EduCore.Modules.Learning.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using EduCore.BuildingBlocks.Application.Results;
using EduCore.Modules.Learning.Models;

namespace EduCore.Modules.Learning.Services;

public sealed class LearningAppService(IAuthorizationPolicyContext authz, LearningDbContext db, IClock clock, IStudentEnrollmentPort studentPort)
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

    public async Task<ServiceOutcome> ListCoursesAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.LmsCourses.AsNoTracking().Include(c => c.Modules).ThenInclude(m => m.Lessons).OrderBy(c => c.Code).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateCourseAsync(CreateLmsCourseRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.LmsManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }
        var c = new LmsCourse { TenantId = session.ActiveTenantId!.Value, Code = req.Code.Trim().ToUpperInvariant(), Title = req.Title.Trim(), Description = req.Description?.Trim(), TargetProgram = req.TargetProgram?.Trim(), CreatedByUserId = session.UserId, CreatedAtUtc = clock.UtcNow };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.LmsCourses.Add(c);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/lms/courses/{c.Id}", c);
    }

    public async Task<ServiceOutcome> CreateModuleAsync(Guid courseId, CreateModuleRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.LmsManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }
        var m = new LmsModule { TenantId = session.ActiveTenantId!.Value, LmsCourseId = courseId, Title = req.Title.Trim(), SortOrder = req.SortOrder };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.LmsModules.Add(m);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/lms/modules/{m.Id}", m);
    }

    public async Task<ServiceOutcome> CreateLessonAsync(Guid moduleId, CreateLessonRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.LmsManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }
        try { ApprovedVideoUrlValidator.EnsureSafeHttpsUrl(req.ApprovedVideoUrl); }
        catch (DomainException ex) { return ServiceOutcome.Fail( 400, ex.ErrorCode, "Invalid video link", ex.Message); }
        var l = new LmsLesson { TenantId = session.ActiveTenantId!.Value, LmsModuleId = moduleId, Title = req.Title.Trim(), ContentType = req.ContentType.Trim(), ContentBody = req.ContentBody, ApprovedVideoUrl = req.ApprovedVideoUrl?.Trim(), MaterialObjectKey = req.MaterialObjectKey?.Trim(), SortOrder = req.SortOrder, DurationMinutes = req.DurationMinutes };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.LmsLessons.Add(l);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/lms/lessons/{l.Id}", l);
    }

    public async Task<ServiceOutcome> CompleteLessonAsync(Guid lessonId, CompleteLessonRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null || session is null) { return authErr!; }
        if (!session.ActiveTenantId.HasValue) { return ServiceOutcome.Fail( 403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }
        Guid tenantId = session.ActiveTenantId.Value;
        Guid effectiveStudentId;
        if (authz.HasPermission(PermissionCodes.LmsManage))
        {
            effectiveStudentId = req.StudentId;
        }
        else
        {
            Guid? selfStudentId = await studentPort.FindLinkedStudentIdAsync(tenantId, session.UserId, ct);
            if (!selfStudentId.HasValue || (req.StudentId != Guid.Empty && req.StudentId != selfStudentId.Value))
            {
                return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Only a linked student or authorized teacher may record lesson completion.");
            }
            effectiveStudentId = selfStudentId.Value;
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        bool exists = await db.LessonCompletions.AnyAsync(c => c.LmsLessonId == lessonId && c.StudentId == effectiveStudentId, ct);
        if (!exists)
        {
            db.LessonCompletions.Add(new LessonCompletion { TenantId = tenantId, LmsLessonId = lessonId, StudentId = effectiveStudentId, CompletedAtUtc = clock.UtcNow });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        return ServiceOutcome.Ok(new { completed = true, lessonId, studentId = effectiveStudentId });
    }

    public async Task<ServiceOutcome> GetCourseProgressAsync(Guid courseId, Guid studentId, CancellationToken ct)
    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null || session is null || !session.ActiveTenantId.HasValue) { return authErr ?? ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }
        Guid tenantId = session.ActiveTenantId.Value;
        if (!authz.HasPermission(PermissionCodes.LmsManage) && !authz.HasPermission(PermissionCodes.StudentsRead))
        {
            Guid? selfId = await studentPort.FindLinkedStudentIdAsync(tenantId, session.UserId, ct);
            bool allowed = selfId == studentId || await studentPort.CanUserAccessStudentAsync(tenantId, session.UserId, studentId, ct);
            if (!allowed)
            {
                return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "You may only view your own or linked child's course progress.");
            }
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var lessonIds = await db.LmsLessons.AsNoTracking()
            .Where(l => db.LmsModules.Any(m => m.Id == l.LmsModuleId && m.LmsCourseId == courseId))
            .Select(l => l.Id).ToListAsync(ct);
        int completedCount = lessonIds.Count == 0 ? 0 : await db.LessonCompletions.AsNoTracking().CountAsync(c => c.StudentId == studentId && lessonIds.Contains(c.LmsLessonId), ct);
        decimal pct = lessonIds.Count == 0 ? 0m : decimal.Round(((decimal)completedCount / lessonIds.Count) * 100m, 2);
        return ServiceOutcome.Ok(new { courseId, studentId, totalLessons = lessonIds.Count, completedLessons = completedCount, progressPercent = pct });
    }

    public async Task<ServiceOutcome> ListAssignmentsAsync(CancellationToken ct)
    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null || session is null || !session.ActiveTenantId.HasValue) { return authErr ?? ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }
        Guid tenantId = session.ActiveTenantId.Value;
        bool isStaff = authz.HasPermission(PermissionCodes.LmsManage);
        HashSet<Guid> allowedStudentIds = [];
        if (!isStaff)
        {
            Guid? selfId = await studentPort.FindLinkedStudentIdAsync(tenantId, session.UserId, ct);
            if (selfId.HasValue) { allowedStudentIds.Add(selfId.Value); }
            foreach (Guid childId in await studentPort.ListLinkedChildIdsAsync(tenantId, session.UserId, ct)) { allowedStudentIds.Add(childId); }
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var list = await db.Assignments.AsNoTracking().Include(a => a.Submissions).OrderByDescending(a => a.DueAtUtc).Take(100).ToListAsync(ct);
        if (isStaff) { return ServiceOutcome.Ok(list); }
        return ServiceOutcome.Ok(list.Select(a => new
        {
            a.Id, a.BranchId, a.LmsCourseId, a.Title, a.Instructions, a.MaxMarks, a.DueAtUtc, a.CreatedAtUtc,
            submissions = a.Submissions.Where(s => allowedStudentIds.Contains(s.StudentId)).ToList()
        }).ToList());
    }

    public async Task<ServiceOutcome> GetAssignmentAsync(Guid assignmentId, CancellationToken ct)
    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null || session is null || !session.ActiveTenantId.HasValue) { return authErr ?? ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var a = await db.Assignments.AsNoTracking().Include(x => x.Submissions).FirstOrDefaultAsync(x => x.Id == assignmentId, ct);
        if (a is null) { return ServiceOutcome.Fail(404, "ASSIGNMENT_NOT_FOUND", "Not found", "Assignment not found."); }
        if (authz.HasPermission(PermissionCodes.LmsManage)) { return ServiceOutcome.Ok(a); }

        Guid tenantId = session.ActiveTenantId.Value;
        var allowedIds = new HashSet<Guid>();
        Guid? selfId = await studentPort.FindLinkedStudentIdAsync(tenantId, session.UserId, ct);
        if (selfId.HasValue) { allowedIds.Add(selfId.Value); }
        foreach (Guid childId in await studentPort.ListLinkedChildIdsAsync(tenantId, session.UserId, ct)) { allowedIds.Add(childId); }
        return ServiceOutcome.Ok(new
        {
            a.Id, a.BranchId, a.LmsCourseId, a.Title, a.Instructions, a.MaxMarks, a.DueAtUtc, a.CreatedAtUtc,
            submissions = a.Submissions.Where(s => allowedIds.Contains(s.StudentId)).ToList()
        });
    }

    public async Task<ServiceOutcome> CreateAssignmentAsync(CreateAssignmentRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.LmsManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }
        var a = new Assignment { TenantId = session.ActiveTenantId!.Value, BranchId = req.BranchId, LmsCourseId = req.LmsCourseId, Title = req.Title.Trim(), Instructions = req.Instructions.Trim(), MaxMarks = req.MaxMarks, DueAtUtc = req.DueAtUtc, CreatedByUserId = session.UserId, CreatedAtUtc = clock.UtcNow };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Assignments.Add(a);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/lms/assignments/{a.Id}", a);
    }

    public async Task<ServiceOutcome> SubmitAssignmentAsync(Guid assignmentId, SubmitAssignmentRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null || session is null) { return authErr!; }
        if (!session.ActiveTenantId.HasValue) { return ServiceOutcome.Fail( 403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }
        Guid tenantId = session.ActiveTenantId.Value;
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
                return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "You may only submit assignments for your own linked student account.");
            }
            effectiveStudentId = selfId.Value;
        }

        var sub = new AssignmentSubmission { TenantId = tenantId, AssignmentId = assignmentId, StudentId = effectiveStudentId, TextResponse = req.TextResponse, AttachmentObjectKey = req.AttachmentObjectKey, Status = "Submitted", SubmittedAtUtc = clock.UtcNow };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.AssignmentSubmissions.Add(sub);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/lms/submissions/{sub.Id}", sub);
    }

    public async Task<ServiceOutcome> GradeSubmissionAsync(Guid submissionId, GradeSubmissionRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.LmsManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var sub = await db.AssignmentSubmissions.FirstOrDefaultAsync(s => s.Id == submissionId, ct);
        if (sub is null) { return ServiceOutcome.Fail( 404, "SUBMISSION_NOT_FOUND", "Not found", "Submission not found."); }
        sub.MarksAwarded = decimal.Round(req.MarksAwarded, 4);
        sub.Feedback = req.Feedback?.Trim();
        sub.Status = "Graded";
        sub.GradedByUserId = session.UserId;
        sub.GradedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(sub);
    }

    public async Task<ServiceOutcome> ListDoubtsAsync(CancellationToken ct)
    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null || session is null || !session.ActiveTenantId.HasValue) { return authErr ?? ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }
        Guid tenantId = session.ActiveTenantId.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (authz.HasPermission(PermissionCodes.LmsManage))
        {
            return ServiceOutcome.Ok(await db.DoubtTickets.AsNoTracking().OrderByDescending(d => d.CreatedAtUtc).Take(100).ToListAsync(ct));
        }

        var allowedIds = new HashSet<Guid>();
        Guid? selfId = await studentPort.FindLinkedStudentIdAsync(tenantId, session.UserId, ct);
        if (selfId.HasValue) { allowedIds.Add(selfId.Value); }
        foreach (Guid childId in await studentPort.ListLinkedChildIdsAsync(tenantId, session.UserId, ct)) { allowedIds.Add(childId); }
        return ServiceOutcome.Ok(await db.DoubtTickets.AsNoTracking().Where(d => allowedIds.Contains(d.StudentId)).OrderByDescending(d => d.CreatedAtUtc).Take(100).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateDoubtAsync(CreateDoubtRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null || session is null) { return authErr!; }
        if (!session.ActiveTenantId.HasValue) { return ServiceOutcome.Fail( 403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }
        Guid tenantId = session.ActiveTenantId.Value;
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
                return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "You may only create doubt tickets for your own linked student account.");
            }
            effectiveStudentId = selfId.Value;
        }

        var d = new DoubtTicket { TenantId = tenantId, StudentId = effectiveStudentId, SubjectTopic = req.SubjectTopic.Trim(), QuestionText = req.QuestionText.Trim(), Status = DoubtStatus.Open, CreatedAtUtc = clock.UtcNow };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.DoubtTickets.Add(d);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/lms/doubts/{d.Id}", d);
    }

    public async Task<ServiceOutcome> AnswerDoubtAsync(Guid doubtId, AnswerDoubtRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.LmsManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var d = await db.DoubtTickets.FirstOrDefaultAsync(x => x.Id == doubtId, ct);
        if (d is null) { return ServiceOutcome.Fail( 404, "DOUBT_NOT_FOUND", "Not found", "Doubt ticket not found."); }
        d.MentorAnswer = req.MentorAnswer.Trim();
        d.AssignedMentorUserId = session.UserId;
        d.Status = DoubtStatus.Answered;
        d.AnsweredAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(d);
    }

    public async Task<ServiceOutcome> ListCoachingBatchesAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.CoachingBatchProfiles.AsNoTracking().OrderBy(b => b.BatchCode).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateCoachingBatchAsync(CreateCoachingBatchRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AcademicsManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }
        var b = new CoachingBatchProfile { TenantId = session.ActiveTenantId!.Value, BranchId = req.BranchId, AcademicBatchId = req.AcademicBatchId, BatchCode = req.BatchCode.Trim().ToUpperInvariant(), BatchName = req.BatchName.Trim(), MaxCapacity = Math.Max(1, req.MaxCapacity) };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.CoachingBatchProfiles.Add(b);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/coaching/batches/{b.Id}", b);
    }

    public async Task<ServiceOutcome> BookTrialClassAsync(Guid batchId, BookTrialClassRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }
        var trial = new TrialClassBooking { TenantId = session.ActiveTenantId!.Value, CoachingBatchProfileId = batchId, LeadId = req.LeadId, ProspectName = req.ProspectName.Trim(), ScheduledAtUtc = req.ScheduledAtUtc };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.TrialClassBookings.Add(trial);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/coaching/trials", trial);
    }

    public async Task<ServiceOutcome> TransferBatchAsync(TransferBatchRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AcademicsManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var from = await db.CoachingBatchProfiles.FirstOrDefaultAsync(b => b.Id == req.FromBatchProfileId, ct);
        var to = await db.CoachingBatchProfiles.FirstOrDefaultAsync(b => b.Id == req.ToBatchProfileId, ct);
        if (from is null || to is null) { return ServiceOutcome.Fail( 404, "BATCH_NOT_FOUND", "Not found", "Source or destination batch not found."); }
        if (to.EnrolledCount >= to.MaxCapacity) { return ServiceOutcome.Fail( 409, "BATCH_FULL", "Capacity reached", "Destination batch has reached maximum capacity (FR-COA-001)."); }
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
        var (_, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.SchoolHouses.AsNoTracking().OrderBy(h => h.Name).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateHouseAsync(CreateSchoolHouseRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AcademicsManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }
        var h = new SchoolHouse { TenantId = session.ActiveTenantId!.Value, Name = req.Name.Trim(), ColorHex = req.ColorHex.Trim() };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.SchoolHouses.Add(h);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/school/houses", h);
    }

    public async Task<ServiceOutcome> ListActivitiesAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.SchoolActivities.AsNoTracking().OrderByDescending(a => a.ScheduledDate).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateActivityAsync(CreateSchoolActivityRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AcademicsManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }
        var a = new SchoolActivity { TenantId = session.ActiveTenantId!.Value, SchoolHouseId = req.SchoolHouseId, Title = req.Title.Trim(), Category = req.Category.Trim(), ScheduledDate = req.ScheduledDate };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.SchoolActivities.Add(a);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/school/activities", a);
    }

    public async Task<ServiceOutcome> ListDiaryAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.SchoolDiaryEntries.AsNoTracking().OrderByDescending(d => d.EntryDate).Take(100).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateDiaryAsync(CreateDiaryEntryRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AcademicsManage, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }
        var d = new SchoolDiaryEntry { TenantId = session.ActiveTenantId!.Value, BranchId = req.BranchId, TargetClassSection = req.TargetClassSection.Trim(), EntryDate = req.EntryDate, Summary = req.Summary.Trim(), AuthorUserId = session.UserId, CreatedAtUtc = clock.UtcNow };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.SchoolDiaryEntries.Add(d);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/school/diary", d);
    }

    public async Task<ServiceOutcome> ListPtmAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.PtmBookings.AsNoTracking().OrderByDescending(p => p.SlotStartUtc).Take(100).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> BookPtmAsync(BookPtmRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null || session is null) { return authErr!; }
        if (!session.ActiveTenantId.HasValue) { return ServiceOutcome.Fail( 403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }
        Guid tenantId = session.ActiveTenantId.Value;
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
            return ServiceOutcome.Fail( 409, "SLOT_UNAVAILABLE", "Already booked", "That PTM slot is already reserved.");
        }
        return ServiceOutcome.Created("/api/v1/school/ptm", p);
    }

    public async Task<ServiceOutcome> ListCertificatesAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.StudentsRead, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.StudentCertificates.AsNoTracking().OrderByDescending(c => c.IssuedAtUtc).Take(100).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> IssueCertificateAsync(IssueCertificateRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsWrite, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }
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
        var (_, authErr) = CheckPermission(authz, PermissionCodes.StudentsRead, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.StudentPromotionRecords.AsNoTracking().OrderByDescending(p => p.DecidedAtUtc).Take(100).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> RecordPromotionAsync(RecordPromotionRequest req, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsWrite, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null || session is null) { return authErr!; }
        var pr = new StudentPromotionRecord { TenantId = session.ActiveTenantId!.Value, StudentId = req.StudentId, FromSessionClass = req.FromSessionClass.Trim(), ToSessionClass = req.ToSessionClass.Trim(), Outcome = req.Outcome.Trim(), DecidedByUserId = session.UserId, DecidedAtUtc = clock.UtcNow };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.StudentPromotionRecords.Add(pr);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/school/promotions", pr);
    }

}
