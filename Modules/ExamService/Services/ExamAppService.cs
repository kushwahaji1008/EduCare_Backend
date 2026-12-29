using EduCore.BuildingBlocks.Abstractions.Ports;

using System.Security.Cryptography;

using System.Text;

using System.Text.Json;

using EduCore.BuildingBlocks.Security;

using EduCore.BuildingBlocks.Domain.Abstractions;

using EduCore.BuildingBlocks.Domain.Exceptions;

using EduCore.Modules.Exam.Contracts;

using EduCore.Modules.Exam.Domain;

using EduCore.Modules.Exam.Persistence;

using EduCore.BuildingBlocks.Abstractions.Security;

using Microsoft.AspNetCore.Http;

using Microsoft.EntityFrameworkCore;

using EduCore.BuildingBlocks.Application.Results;
using EduCore.BuildingBlocks.Common.Pdf;
using EduCore.Modules.Exam.Models;



namespace EduCore.Modules.Exam.Services;



public sealed class ExamAppService(IAuthorizationPolicyContext authz, ExamDbContext db, IClock clock, IOmrSheetProcessor omr, IAuditEventRecorder audit, IStudentEnrollmentPort studentPort)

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


    public async Task<ServiceOutcome> ListGradingScalesAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.GradingScales.AsNoTracking().Include(s => s.Bands).OrderBy(s => s.Code).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateGradingScaleAsync(CreateGradingScaleRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.ExamsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        var scale = new GradingScale { TenantId = tenantId, Code = req.Code.Trim().ToUpperInvariant(), Name = req.Name.Trim(), IsDefault = req.IsDefault };
        foreach (var b in req.Bands)
        {
            scale.Bands.Add(new GradeBand { TenantId = tenantId, GradingScaleId = scale.Id, GradeLetter = b.GradeLetter.Trim().ToUpperInvariant(), MinPercentage = b.MinPercentage, MaxPercentage = b.MaxPercentage, GradePoint = b.GradePoint, IsPass = b.IsPass });
        }
        try { GradingEngine.ValidateScale(scale.Bands.ToList()); }
        catch (DomainException ex) { return ServiceOutcome.Fail( 400, ex.ErrorCode, "Invalid grading scale", ex.Message); }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.GradingScales.Add(scale);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/exams/grading-scales/{scale.Id}", scale);
    }



    public async Task<ServiceOutcome> ListTestSeriesAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.TestSeries.AsNoTracking().OrderBy(s => s.Code).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateTestSeriesAsync(CreateTestSeriesRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.ExamsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        var series = new TestSeries { TenantId = session.ActiveTenantId!.Value, Code = req.Code.Trim().ToUpperInvariant(), Name = req.Name.Trim(), TargetCourseOrBatchId = req.TargetCourseOrBatchId };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.TestSeries.Add(series);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/exams/test-series/{series.Id}", series);
    }



    public async Task<ServiceOutcome> ListExamsAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);

        if (authErr is not null) { return authErr; }
        bool canManage = authz.HasPermission(PermissionCodes.ExamsManage);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.Exams.AsNoTracking().Include(e => e.Subjects).AsQueryable();
        if (!canManage) { q = q.Where(e => e.Status == ExamStatus.Published); }
        return ServiceOutcome.Ok(await q.OrderByDescending(e => e.CreatedAtUtc).Take(100).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateExamAsync(CreateExamRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.ExamsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        if (req.Subjects.Count == 0 || req.Subjects.Any(s => s.MaxMarks <= 0m || s.PassMarks < 0m || s.PassMarks > s.MaxMarks))
        {
            return ServiceOutcome.Fail( 400, "INVALID_EXAM_SUBJECTS", "Invalid subjects", "Exams require subjects with positive maxMarks and passMarks <= maxMarks.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        var exam = new EduCore.Modules.Exam.Domain.Exam
        {
            TenantId = tenantId, BranchId = req.BranchId, TestSeriesId = req.TestSeriesId, GradingScaleId = req.GradingScaleId,
            Code = req.Code.Trim().ToUpperInvariant(), Title = req.Title.Trim(), ExamType = req.ExamType.Trim(),
            AcademicSessionName = req.AcademicSessionName.Trim(), Status = ExamStatus.Draft,
            CreatedByUserId = session.UserId, CreatedAtUtc = clock.UtcNow
        };
        foreach (var s in req.Subjects)
        {
            exam.Subjects.Add(new ExamSubject
            {
                TenantId = tenantId, ExamId = exam.Id, SubjectId = s.SubjectId, SubjectName = s.SubjectName.Trim(),
                MaxMarks = decimal.Round(s.MaxMarks, 4), PassMarks = decimal.Round(s.PassMarks, 4),
                ScheduledStartUtc = s.ScheduledStartUtc, DurationMinutes = Math.Clamp(s.DurationMinutes, 10, 480)
            });
        }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Exams.Add(exam);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/exams/{exam.Id}", exam);
    }



    public async Task<ServiceOutcome> AddExamRosterAsync(Guid examId, AddExamRosterRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.ExamsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        bool exists = await db.Exams.AsNoTracking().AnyAsync(e => e.Id == examId, ct);
        if (!exists) { return ServiceOutcome.Fail( 404, "EXAM_NOT_FOUND", "Not found", "Exam not found."); }
        foreach (var entry in req.Entries)
        {
            db.ExamRosterEntries.Add(new ExamRosterEntry { TenantId = tenantId, ExamId = examId, StudentId = entry.StudentId, RollNumber = entry.RollNumber.Trim() });
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(new { added = req.Entries.Count });
    }



    public async Task<ServiceOutcome> RecordExamMarksAsync(Guid examId, Guid examSubjectId, RecordExamMarksRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.ExamsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var exam = await db.Exams.AsNoTracking().FirstOrDefaultAsync(e => e.Id == examId, ct);
        var subject = await db.ExamSubjects.AsNoTracking().FirstOrDefaultAsync(s => s.Id == examSubjectId && s.ExamId == examId, ct);
        if (exam is null || subject is null) { return ServiceOutcome.Fail( 404, "EXAM_SUBJECT_NOT_FOUND", "Not found", "Exam subject not found."); }
        if (exam.Status == ExamStatus.Published) { return ServiceOutcome.Fail( 409, "EXAM_PUBLISHED", "Immutable", "Published exam marks cannot be overwritten; submit a re-evaluation request (FR-EXM-004)."); }

        foreach (var m in req.Marks)
        {
            if (!m.IsAbsent && (!m.MarksObtained.HasValue || m.MarksObtained.Value < 0m || m.MarksObtained.Value > subject.MaxMarks))
            {
                return ServiceOutcome.Fail( 400, "MARKS_OUT_OF_RANGE", "Invalid marks", $"Marks must be between 0 and {subject.MaxMarks}.");
            }
            var existing = await db.ExamMarks.FirstOrDefaultAsync(x => x.ExamSubjectId == examSubjectId && x.StudentId == m.StudentId, ct);
            if (existing is null)
            {
                db.ExamMarks.Add(new ExamMark
                {
                    TenantId = tenantId, ExamId = examId, ExamSubjectId = examSubjectId, StudentId = m.StudentId,
                    MarksObtained = m.IsAbsent ? null : decimal.Round(m.MarksObtained!.Value, 4),
                    IsAbsent = m.IsAbsent, Source = "Manual", Remarks = m.Remarks?.Trim(),
                    EnteredByUserId = session.UserId, UpdatedAtUtc = now
                });
            }
            else
            {
                existing.MarksObtained = m.IsAbsent ? null : decimal.Round(m.MarksObtained!.Value, 4);
                existing.IsAbsent = m.IsAbsent;
                existing.Remarks = m.Remarks?.Trim();
                existing.EnteredByUserId = session.UserId;
                existing.UpdatedAtUtc = now;
            }
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(new { saved = req.Marks.Count });
    }



    public async Task<ServiceOutcome> ImportMarksCsvAsync(Guid examId, Guid examSubjectId, ImportMarksCsvRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.ExamsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var exam = await db.Exams.AsNoTracking().FirstOrDefaultAsync(e => e.Id == examId, ct);
        var subject = await db.ExamSubjects.AsNoTracking().FirstOrDefaultAsync(s => s.Id == examSubjectId && s.ExamId == examId, ct);
        if (exam is null || subject is null) { return ServiceOutcome.Fail( 404, "EXAM_SUBJECT_NOT_FOUND", "Not found", "Exam subject not found."); }
        if (exam.Status == ExamStatus.Published) { return ServiceOutcome.Fail( 409, "EXAM_PUBLISHED", "Immutable", "Cannot CSV-import marks into a published exam."); }

        IReadOnlyList<CsvMarkRow> rows;
        try { rows = OfflineMarksCsvParser.Parse(req.CsvContent, subject.MaxMarks); }
        catch (DomainException ex) { return ServiceOutcome.Fail( 400, ex.ErrorCode, "Invalid CSV", ex.Message); }

        foreach (var r in rows)
        {
            var existing = await db.ExamMarks.FirstOrDefaultAsync(x => x.ExamSubjectId == examSubjectId && x.StudentId == r.StudentId, ct);
            if (existing is null)
            {
                db.ExamMarks.Add(new ExamMark
                {
                    TenantId = tenantId, ExamId = examId, ExamSubjectId = examSubjectId, StudentId = r.StudentId,
                    MarksObtained = r.IsAbsent ? null : r.MarksObtained, IsAbsent = r.IsAbsent, Source = "CsvImport",
                    EnteredByUserId = session.UserId, UpdatedAtUtc = now
                });
            }
            else
            {
                existing.MarksObtained = r.IsAbsent ? null : r.MarksObtained;
                existing.IsAbsent = r.IsAbsent;
                existing.Source = "CsvImport";
                existing.EnteredByUserId = session.UserId;
                existing.UpdatedAtUtc = now;
            }
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(new { imported = rows.Count });
    }



    public async Task<ServiceOutcome> ProcessOmrSheetAsync(Guid examId, Guid examSubjectId, ProcessOmrSheetRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.ExamsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        await using (var checkTx = await db.Database.BeginTransactionAsync(ct))
        {
            var exam = await db.Exams.AsNoTracking().FirstOrDefaultAsync(e => e.Id == examId, ct);
            var subject = await db.ExamSubjects.AsNoTracking().FirstOrDefaultAsync(s => s.Id == examSubjectId && s.ExamId == examId, ct);
            if (exam is null || subject is null) { return ServiceOutcome.Fail( 404, "EXAM_SUBJECT_NOT_FOUND", "Not found", "Exam subject not found."); }
            if (exam.Status == ExamStatus.Published) { return ServiceOutcome.Fail( 409, "EXAM_PUBLISHED", "Immutable", "Cannot post OMR marks into a published exam."); }
        }
        var result = await omr.ProcessSheetAsync(examId, req.StudentId, req.SheetObjectKey, req.AnswerKeyJson, ct);

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var mark = new ExamMark
        {
            TenantId = tenantId, ExamId = examId, ExamSubjectId = examSubjectId, StudentId = req.StudentId,
            MarksObtained = result.RawScore, IsAbsent = false, Source = "Omr",
            Remarks = $"OMR:{result.ProviderReference}", EnteredByUserId = session.UserId, UpdatedAtUtc = clock.UtcNow
        };
        db.ExamMarks.Add(mark);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(new { omr = result, markId = mark.Id });
    }



    public async Task<ServiceOutcome> SubmitExamForReviewAsync(Guid examId, CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.ExamsMarksWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var exam = await db.Exams.FirstOrDefaultAsync(e => e.Id == examId, ct);
        if (exam is null) { return ServiceOutcome.Fail( 404, "EXAM_NOT_FOUND", "Not found", "Exam not found."); }
        if (exam.Status != ExamStatus.Draft) { return ServiceOutcome.Fail( 409, "INVALID_TRANSITION", "Invalid state", "Only draft exams can be submitted for review."); }
        exam.Status = ExamStatus.InReview;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(exam);
    }



    public async Task<ServiceOutcome> ApproveExamAsync(Guid examId, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.ExamsPublish, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var exam = await db.Exams.FirstOrDefaultAsync(e => e.Id == examId, ct);
        if (exam is null) { return ServiceOutcome.Fail( 404, "EXAM_NOT_FOUND", "Not found", "Exam not found."); }
        if (exam.Status != ExamStatus.InReview) { return ServiceOutcome.Fail( 409, "INVALID_TRANSITION", "Invalid state", "Only exams in review can be approved."); }
        if (exam.CreatedByUserId == session.UserId) { return ServiceOutcome.Fail( 403, "SELF_APPROVAL_DENIED", "Independent review required", "Exam creator cannot self-approve exam results (FR-EXM-004)."); }
        exam.Status = ExamStatus.Approved;
        exam.ApprovedByUserId = session.UserId;
        exam.ApprovedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await audit.RecordAsync(session.ActiveTenantId, exam.BranchId, session.UserId, "user", "exam.results_approved", "exam", examId.ToString("D"), "succeeded", exam.Code, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(exam);
    }



    public async Task<ServiceOutcome> PublishExamAsync(Guid examId, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.ExamsPublish, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var exam = await db.Exams.FirstOrDefaultAsync(e => e.Id == examId, ct);
        if (exam is null) { return ServiceOutcome.Fail( 404, "EXAM_NOT_FOUND", "Not found", "Exam not found."); }
        if (exam.Status != ExamStatus.Approved) { return ServiceOutcome.Fail( 409, "EXAM_NOT_APPROVED", "Approval required", "Results must be independently approved before publication (FR-EXM-004)."); }
        exam.Status = ExamStatus.Published;
        exam.PublishedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await audit.RecordAsync(session.ActiveTenantId, exam.BranchId, session.UserId, "user", "exam.results_published", "exam", examId.ToString("D"), "succeeded", exam.Code, correlationId, null,
            outboxEventType: "learning.exam.published",
            outboxPayloadJson: JsonSerializer.Serialize(new { tenantId = session.ActiveTenantId, examId, exam.Code, exam.Title }),
            cancellationToken: ct);
        return ServiceOutcome.Ok(exam);
    }



    public async Task<ServiceOutcome> GetExamRankingsAsync(Guid examId, CancellationToken ct)

    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);

        if (authErr is not null || session is null || !session.ActiveTenantId.HasValue) { return authErr ?? ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }
        Guid tenantId = session.ActiveTenantId.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var exam = await db.Exams.AsNoTracking().FirstOrDefaultAsync(e => e.Id == examId, ct);
        if (exam is null) { return ServiceOutcome.Fail( 404, "EXAM_NOT_FOUND", "Not found", "Exam not found."); }
        bool isStaffManager = authz.HasPermission(PermissionCodes.ExamsManage) || authz.HasPermission(PermissionCodes.ExamsMarksWrite);
        if (exam.Status != ExamStatus.Published && !isStaffManager)
        {
            return ServiceOutcome.Fail( 403, "RESULTS_NOT_PUBLISHED", "Not published", "Rankings are only visible once results are published.");
        }

        var totals = await db.ExamMarks.AsNoTracking()
            .Where(m => m.ExamId == examId)
            .GroupBy(m => m.StudentId)
            .Select(g => new { StudentId = g.Key, TotalScore = g.Sum(x => x.MarksObtained ?? 0m) })
            .ToListAsync(ct);
        var rankings = RankPercentileCalculator.Compute(totals.Select(t => (t.StudentId, t.TotalScore)).ToList());
        if (isStaffManager)
        {
            return ServiceOutcome.Ok(new { examId, exam.Title, rankings });
        }

        var allowedIds = new HashSet<Guid>();
        Guid? selfStudentId = await studentPort.FindLinkedStudentIdAsync(tenantId, session.UserId, ct);
        if (selfStudentId.HasValue) { allowedIds.Add(selfStudentId.Value); }
        foreach (Guid childId in await studentPort.ListLinkedChildIdsAsync(tenantId, session.UserId, ct))
        {
            if (await studentPort.CanUserAccessStudentAspectAsync(tenantId, session.UserId, childId, "results", ct))
            {
                allowedIds.Add(childId);
            }
        }

        if (allowedIds.Count == 0)
        {
            return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "You are not authorized to view rankings for this exam.");
        }

        return ServiceOutcome.Ok(new { examId, exam.Title, rankings = rankings.Where(r => allowedIds.Contains(r.StudentId)).ToList() });
    }



    public async Task<ServiceOutcome> GetReportCardAsync(Guid examId, Guid studentId, CancellationToken ct)

    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);

        if (authErr is not null || session is null || !session.ActiveTenantId.HasValue) { return authErr ?? ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }
        Guid tenantId = session.ActiveTenantId.Value;

        bool isStaffReader = authz.HasPermission(PermissionCodes.ExamsManage)
            || authz.HasPermission(PermissionCodes.ExamsMarksWrite)
            || authz.HasPermission(PermissionCodes.StudentsRead);
        if (!isStaffReader)
        {
            Guid? selfStudentId = await studentPort.FindLinkedStudentIdAsync(tenantId, session.UserId, ct);
            bool isSelf = selfStudentId == studentId;
            bool isLinkedGuardian = !isSelf && await studentPort.CanUserAccessStudentAspectAsync(tenantId, session.UserId, studentId, "results", ct);
            if (!isSelf && !isLinkedGuardian)
            {
                return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "You may only view your own or linked child's published report card.");
            }
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var exam = await db.Exams.AsNoTracking().Include(e => e.Subjects).FirstOrDefaultAsync(e => e.Id == examId, ct);
        if (exam is null) { return ServiceOutcome.Fail( 404, "EXAM_NOT_FOUND", "Not found", "Exam not found."); }
        if (exam.BranchId != Guid.Empty && isStaffReader && !authz.HasBranchAccess(exam.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch's exam records.");
        }
        if (exam.Status != ExamStatus.Published && !authz.HasPermission(PermissionCodes.ExamsManage))
        {
            return ServiceOutcome.Fail( 403, "RESULTS_NOT_PUBLISHED", "Not published", "Report card is not published yet.");
        }

        var bands = exam.GradingScaleId.HasValue
            ? await db.GradeBands.AsNoTracking().Where(b => b.GradingScaleId == exam.GradingScaleId.Value).ToListAsync(ct)
            : [];
        var marks = await db.ExamMarks.AsNoTracking().Where(m => m.ExamId == examId && m.StudentId == studentId).ToListAsync(ct);

        decimal totalObtained = 0m;
        decimal totalMax = 0m;
        var subjectRows = exam.Subjects.Select(s =>
        {
            var mark = marks.FirstOrDefault(m => m.ExamSubjectId == s.Id);
            decimal obtained = mark?.MarksObtained ?? 0m;
            totalObtained += obtained;
            totalMax += s.MaxMarks;
            var grade = GradingEngine.Evaluate(obtained, s.MaxMarks, bands);
            return new { s.SubjectName, s.MaxMarks, s.PassMarks, obtained, isAbsent = mark?.IsAbsent ?? false, grade };
        }).ToList();

        var overall = totalMax > 0m ? GradingEngine.Evaluate(totalObtained, totalMax, bands) : new GradeResult(0m, "N/A", 0m, false);
        return ServiceOutcome.Ok(new { examId, exam.Title, studentId, status = exam.Status.ToString(), totalObtained, totalMax, overall, subjects = subjectRows });
    }

    public async Task<ServiceOutcome> GetExamAsync(Guid examId, CancellationToken ct)
    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null || session is null || !session.ActiveTenantId.HasValue) { return authErr ?? ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var exam = await db.Exams.AsNoTracking().Include(e => e.Subjects).FirstOrDefaultAsync(e => e.Id == examId, ct);
        if (exam is null) { return ServiceOutcome.Fail(404, "EXAM_NOT_FOUND", "Not found", "Exam not found."); }
        bool isStaff = authz.HasPermission(PermissionCodes.ExamsManage) || authz.HasPermission(PermissionCodes.ExamsMarksWrite);
        if (exam.Status != ExamStatus.Published && !isStaff)
        {
            return ServiceOutcome.Fail(403, "RESULTS_NOT_PUBLISHED", "Not published", "Draft exams are only visible to exam staff.");
        }
        return ServiceOutcome.Ok(exam);
    }

    public async Task<ServiceOutcome> GetReportCardPdfAsync(Guid studentId, Guid examId, CancellationToken ct)
    {
        var outcome = await GetReportCardAsync(examId, studentId, ct);
        if (outcome.ErrorCode is not null) { return outcome; }
        var json = JsonSerializer.SerializeToElement(outcome.Body);
        var lines = new List<string>
        {
            $"Exam: {json.GetProperty("title").GetString()}",
            $"Student ID: {studentId:D}",
            $"Status: {json.GetProperty("status").GetString()}",
            $"Total Score: {json.GetProperty("totalObtained").GetDecimal():F2} / {json.GetProperty("totalMax").GetDecimal():F2}",
            "------------------------------------------------------------"
        };
        foreach (var s in json.GetProperty("subjects").EnumerateArray())
        {
            lines.Add($"{s.GetProperty("subjectName").GetString()}: {s.GetProperty("obtained").GetDecimal():F2}/{s.GetProperty("maxMarks").GetDecimal():F2} ({s.GetProperty("grade").GetProperty("letterGrade").GetString()})");
        }
        byte[] pdf = SimplePdfBuilder.BuildSinglePageTextPdf("EduCore Official Report Card", lines);
        return ServiceOutcome.File(pdf, "application/pdf", $"report-card-{studentId:N}-{examId:N}.pdf");
    }



    public async Task<ServiceOutcome> RequestReevaluationAsync(RequestReevaluationRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);

        if (authErr is not null || session is null) { return authErr!; }
        if (!session.ActiveTenantId.HasValue) { return ServiceOutcome.Fail( 403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }
        Guid tenantId = session.ActiveTenantId.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var mark = await db.ExamMarks.AsNoTracking().FirstOrDefaultAsync(m => m.Id == req.ExamMarkId, ct);
        if (mark is null) { return ServiceOutcome.Fail( 404, "MARK_NOT_FOUND", "Not found", "Exam mark not found."); }

        bool isStaff = authz.HasPermission(PermissionCodes.ExamsManage) || authz.HasPermission(PermissionCodes.ExamsMarksWrite);
        if (!isStaff)
        {
            Guid? selfStudentId = await studentPort.FindLinkedStudentIdAsync(tenantId, session.UserId, ct);
            bool allowed = selfStudentId == mark.StudentId
                || await studentPort.CanUserAccessStudentAspectAsync(tenantId, session.UserId, mark.StudentId, "results", ct);
            if (!allowed)
            {
                return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "You may only request re-evaluation for your own or linked child's mark.");
            }
        }

        var r = new ResultReevaluationRequest
        {
            TenantId = tenantId, ExamMarkId = mark.Id, StudentId = mark.StudentId,
            PreviousMarks = mark.MarksObtained ?? 0m, Reason = req.Reason.Trim(),
            Status = ReevaluationStatus.Pending, RequestedByUserId = session.UserId, RequestedAtUtc = clock.UtcNow
        };
        db.ResultReevaluationRequests.Add(r);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/exams/reevaluations", r);
    }



    public async Task<ServiceOutcome> DecideReevaluationAsync(Guid requestId, DecideReevaluationRequest req, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.ExamsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var reeval = await db.ResultReevaluationRequests.FirstOrDefaultAsync(r => r.Id == requestId, ct);
        if (reeval is null) { return ServiceOutcome.Fail( 404, "REEVAL_NOT_FOUND", "Not found", "Re-evaluation request not found."); }
        if (reeval.Status != ReevaluationStatus.Pending) { return ServiceOutcome.Fail( 409, "ALREADY_DECIDED", "Already decided", "Request was already reviewed."); }
        if (reeval.RequestedByUserId == session.UserId) { return ServiceOutcome.Fail( 403, "SELF_APPROVAL_DENIED", "Denied", "Requestor cannot approve their own re-evaluation."); }
        reeval.Status = req.Approve ? ReevaluationStatus.Approved : ReevaluationStatus.Rejected;
        reeval.ReviewedByUserId = session.UserId;
        reeval.DecidedAtUtc = clock.UtcNow;
        if (req.Approve && req.RevisedMarks.HasValue)
        {
            reeval.RevisedMarks = decimal.Round(req.RevisedMarks.Value, 4);
            var mark = await db.ExamMarks.FirstAsync(m => m.Id == reeval.ExamMarkId, ct);
            mark.MarksObtained = reeval.RevisedMarks;
            mark.Remarks = $"Re-evaluated ({reeval.PreviousMarks} -> {reeval.RevisedMarks})";
            mark.UpdatedAtUtc = clock.UtcNow;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await audit.RecordAsync(session.ActiveTenantId, null, session.UserId, "user", "exam.reevaluation_decided", "reevaluation", requestId.ToString("D"), "succeeded", reeval.Status.ToString(), correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(reeval);
    }



    public async Task<ServiceOutcome> ListQuestionsAsync(string? subjectCode, CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.ExamsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.QuestionBankItems.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(subjectCode))
        {
            string normalizedSubject = subjectCode.Trim().ToUpperInvariant();
            q = q.Where(x => x.SubjectCode == normalizedSubject);
        }
        var items = await q.OrderByDescending(x => x.CreatedAtUtc).Take(100)
            .Select(x => new { x.Id, x.SubjectCode, x.Topic, x.TagsCsv, x.Difficulty, x.QuestionType, x.Prompt, x.OptionsJson, x.DefaultMarks, x.NegativeMarks })
            .ToListAsync(ct);
        return ServiceOutcome.Ok(items);
    }



    public async Task<ServiceOutcome> CreateQuestionAsync(CreateQuestionRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.ExamsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(req.CorrectAnswer.Trim().ToUpperInvariant())));
        var q = new QuestionBankItem
        {
            TenantId = session.ActiveTenantId!.Value, SubjectCode = req.SubjectCode.Trim().ToUpperInvariant(),
            Topic = req.Topic.Trim(), TagsCsv = req.TagsCsv.Trim(), Difficulty = req.Difficulty,
            QuestionType = req.QuestionType.Trim(), Prompt = req.Prompt.Trim(), OptionsJson = req.OptionsJson,
            CorrectAnswerHash = hash, DefaultMarks = req.DefaultMarks, NegativeMarks = req.NegativeMarks,
            CreatedByUserId = session.UserId, CreatedAtUtc = clock.UtcNow
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.QuestionBankItems.Add(q);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/exams/questions/{q.Id}", new { q.Id, q.SubjectCode, q.Topic, q.Difficulty });
    }



    public async Task<ServiceOutcome> ListBlueprintsAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.ExamsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.TestBlueprints.AsNoTracking().OrderBy(b => b.Name).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateBlueprintAsync(CreateBlueprintRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.ExamsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        var bp = new TestBlueprint { TenantId = session.ActiveTenantId!.Value, Name = req.Name.Trim(), SubjectCode = req.SubjectCode.Trim().ToUpperInvariant(), TotalQuestions = req.TotalQuestions, TotalMarks = req.TotalMarks, RulesJson = req.RulesJson };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.TestBlueprints.Add(bp);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/exams/blueprints/{bp.Id}", bp);
    }



    public async Task<ServiceOutcome> StartOnlineAttemptAsync(Guid examId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.PortalSelfRead, requireTenantScope: true);

        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        Guid? studentId = await studentPort.FindLinkedStudentIdAsync(tenantId, session.UserId, ct);
        if (!studentId.HasValue)
        {
            return ServiceOutcome.Fail(404, "STUDENT_PROFILE_NOT_LINKED", "Not linked", "No student profile is linked to your account in this institution.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var exam = await db.Exams.AsNoTracking().FirstOrDefaultAsync(e => e.Id == examId, ct);
        if (exam is null) { return ServiceOutcome.Fail(404, "EXAM_NOT_FOUND", "Not found", "Exam not found."); }
        if (exam.Status != ExamStatus.Published)
        {
            return ServiceOutcome.Fail(403, "EXAM_NOT_OPEN", "Not open", "Online attempts are only permitted for published exams.");
        }

        var attempt = new OnlineTestAttempt { TenantId = tenantId, ExamId = examId, StudentId = studentId.Value, Status = "InProgress", StartedAtUtc = clock.UtcNow };
        db.OnlineTestAttempts.Add(attempt);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/exams/online-attempts/{attempt.Id}", attempt);
    }



    public async Task<ServiceOutcome> SubmitOnlineAttemptAsync(Guid attemptId, SubmitOnlineAttemptRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.PortalSelfRead, requireTenantScope: true);

        if (authErr is not null || session is null) { return authErr!; }
        Guid? studentId = await studentPort.FindLinkedStudentIdAsync(session.ActiveTenantId!.Value, session.UserId, ct);
        if (!studentId.HasValue)
        {
            return ServiceOutcome.Fail(404, "STUDENT_PROFILE_NOT_LINKED", "Not linked", "No student profile is linked to your account.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var attempt = await db.OnlineTestAttempts.FirstOrDefaultAsync(a => a.Id == attemptId && a.StudentId == studentId.Value, ct);
        if (attempt is null) { return ServiceOutcome.Fail( 404, "ATTEMPT_NOT_FOUND", "Not found", "Online attempt not found."); }
        if (attempt.Status != "InProgress") { return ServiceOutcome.Fail( 409, "ALREADY_SUBMITTED", "Already submitted", "Attempt was already submitted."); }
        attempt.AnswersJson = req.AnswersJson;
        attempt.Status = "Submitted";
        attempt.SubmittedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(attempt);
    }



}

