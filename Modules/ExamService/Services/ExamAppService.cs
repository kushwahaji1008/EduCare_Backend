using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Ports;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Application.Storage;
using EduCare.BuildingBlocks.Common.Pdf;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Domain.Exceptions;
using EduCare.Modules.Exam.Contracts;
using EduCare.Modules.Exam.Domain;
using EduCare.Modules.Exam.Models;
using EduCare.Modules.Exam.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Exam.Services;

public sealed class ExamAppService(
    IAuthorizationPolicyContext authz,
    ExamDbContext db,
    IClock clock,
    IOmrSheetProcessor omr,
    IOmrImportAdapter omrImporter,
    IAuditEventRecorder audit,
    IStudentEnrollmentPort studentPort,
    ExamCacheHelper cache,
    IServiceProvider serviceProvider)
{
    private static readonly CreateExamValidator ExamValidator = new();
    private static readonly CreateQuestionValidator QuestionValidator = new();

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

    private bool IsStaffManager() =>
        authz.HasPermission(PermissionCodes.ExamsManage) || authz.HasPermission(PermissionCodes.ExamsPublish);

    private bool IsStaffReader() =>
        IsStaffManager() || authz.HasPermission(PermissionCodes.ExamsMarksWrite) || authz.HasPermission(PermissionCodes.StudentsRead);

    // ─── Question Bank ────────────────────────────────────────────────────────

    public async Task<ServiceOutcome> ListQuestionsAsync(
        string? subjectCode,
        string? topic,
        QuestionDifficulty? difficulty,
        string? questionType,
        string? search,
        int page,
        int pageSize,
        CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.ExamsManage);
        if (err is not null) { return err; }

        int safePage = Math.Max(1, page);
        int safeSize = Math.Clamp(pageSize, 1, 100);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.QuestionBankItems.AsNoTracking().Where(x => x.IsActive);
        if (!string.IsNullOrWhiteSpace(subjectCode))
        {
            string norm = subjectCode.Trim().ToUpperInvariant();
            q = q.Where(x => x.SubjectCode == norm);
        }
        if (!string.IsNullOrWhiteSpace(topic))
        {
            string pattern = $"%{topic.Trim()}%";
            q = q.Where(x => EF.Functions.ILike(x.Topic, pattern));
        }
        if (difficulty.HasValue) { q = q.Where(x => x.Difficulty == difficulty.Value); }
        if (!string.IsNullOrWhiteSpace(questionType))
        {
            string qt = questionType.Trim();
            q = q.Where(x => EF.Functions.ILike(x.QuestionType, qt));
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            string pat = $"%{search.Trim()}%";
            q = q.Where(x => EF.Functions.ILike(x.Prompt, pat) || EF.Functions.ILike(x.TagsCsv, pat));
        }

        int total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.CreatedAtUtc)
            .Skip((safePage - 1) * safeSize).Take(safeSize)
            .Select(x => new
            {
                x.Id, x.SubjectId, x.SubjectCode, x.Topic, x.TagsCsv, difficulty = x.Difficulty.ToString(),
                x.QuestionType, x.Prompt, x.OptionsJson, x.CorrectAnswerJson, x.AttachmentObjectKey,
                x.DefaultMarks, x.NegativeMarks, x.IsActive, x.CreatedAtUtc
            })
            .ToListAsync(ct);

        return ServiceOutcome.Ok(new { totalCount = total, page = safePage, pageSize = safeSize, items });
    }

    public async Task<ServiceOutcome> CreateQuestionAsync(CreateQuestionRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.ExamsManage);
        if (err is not null || session is null) { return err!; }
        var validation = await QuestionValidator.ValidateAsync(req, ct);
        if (!validation.IsValid)
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Validation failed", string.Join(" ", validation.Errors.Select(e => e.ErrorMessage)));
        }
        if (!ExamDomainRules.IsValidQuestionType(req.QuestionType))
        {
            return ServiceOutcome.Fail(400, "INVALID_QUESTION_TYPE", "Invalid question type", "Allowed types: mcq_single, mcq_multi, numeric, subjective.");
        }

        string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(req.CorrectAnswer.Trim().ToUpperInvariant())));
        var q = new QuestionBankItem
        {
            TenantId = session.ActiveTenantId!.Value,
            SubjectId = req.SubjectId,
            SubjectCode = req.SubjectCode.Trim().ToUpperInvariant(),
            Topic = req.Topic.Trim(),
            TagsCsv = req.TagsCsv.Trim(),
            Difficulty = req.Difficulty,
            QuestionType = req.QuestionType.Trim().ToLowerInvariant(),
            Prompt = req.Prompt.Trim(),
            OptionsJson = req.OptionsJson,
            CorrectAnswerJson = JsonSerializer.Serialize(new { answer = req.CorrectAnswer.Trim() }),
            CorrectAnswerHash = hash,
            AttachmentObjectKey = req.AttachmentObjectKey,
            DefaultMarks = req.DefaultMarks,
            NegativeMarks = req.NegativeMarks,
            IsActive = true,
            CreatedByUserId = session.UserId,
            CreatedAtUtc = clock.UtcNow,
            CreatedBy = session.UserId.ToString("D")
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.QuestionBankItems.Add(q);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/questions/{q.Id}", new { q.Id, q.SubjectCode, q.Topic, difficulty = q.Difficulty.ToString(), q.QuestionType });
    }

    public async Task<ServiceOutcome> UpdateQuestionAsync(Guid questionId, UpdateQuestionRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.ExamsManage);
        if (err is not null || session is null) { return err!; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = await db.QuestionBankItems.FirstOrDefaultAsync(x => x.Id == questionId, ct);
        if (q is null) { return ServiceOutcome.Fail(404, "QUESTION_NOT_FOUND", "Not found", "Question not found."); }

        q.Topic = req.Topic.Trim();
        q.TagsCsv = req.TagsCsv.Trim();
        q.Difficulty = req.Difficulty;
        q.Prompt = req.Prompt.Trim();
        q.OptionsJson = req.OptionsJson;
        if (!string.IsNullOrWhiteSpace(req.CorrectAnswer))
        {
            q.CorrectAnswerJson = JsonSerializer.Serialize(new { answer = req.CorrectAnswer.Trim() });
            q.CorrectAnswerHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(req.CorrectAnswer.Trim().ToUpperInvariant())));
        }
        q.DefaultMarks = Math.Max(0.25m, req.DefaultMarks);
        q.NegativeMarks = Math.Max(0m, req.NegativeMarks);
        q.AttachmentObjectKey = req.AttachmentObjectKey;
        q.IsActive = req.IsActive;
        q.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(new { q.Id, q.SubjectCode, q.Topic, q.IsActive });
    }

    public async Task<ServiceOutcome> ArchiveQuestionAsync(Guid questionId, CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.ExamsManage);
        if (err is not null) { return err; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = await db.QuestionBankItems.FirstOrDefaultAsync(x => x.Id == questionId, ct);
        if (q is null) { return ServiceOutcome.Fail(404, "QUESTION_NOT_FOUND", "Not found", "Question not found."); }
        q.IsActive = false;
        q.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(new { archived = true, id = questionId });
    }

    public async Task<ServiceOutcome> BulkImportQuestionsAsync(BulkImportQuestionsRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.ExamsManage);
        if (err is not null || session is null) { return err!; }
        if (string.IsNullOrWhiteSpace(req.SubjectCode) || string.IsNullOrWhiteSpace(req.CsvContent))
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Invalid import", "Subject code and CSV content are required.");
        }

        string[] lines = req.CsvContent.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length < 2)
        {
            return ServiceOutcome.Fail(400, "EMPTY_CSV", "Empty CSV", "CSV requires a header row and at least one question row.");
        }

        // Expected columns: topic,questionType,difficulty,prompt,correctAnswer,defaultMarks,negativeMarks,tags
        var validItems = new List<QuestionBankItem>();
        var errors = new List<object>();
        var seenPrompts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int duplicates = 0;

        for (int i = 1; i < lines.Length; i++)
        {
            string[] cols = lines[i].Split(',');
            if (cols.Length < 6)
            {
                errors.Add(new { row = i + 1, message = "Expected at least 6 comma-separated columns." });
                continue;
            }
            string topic = cols[0].Trim();
            string qType = cols[1].Trim().ToLowerInvariant();
            string diffStr = cols[2].Trim();
            string prompt = cols[3].Trim();
            string correct = cols[4].Trim();
            if (!ExamDomainRules.IsValidQuestionType(qType))
            {
                errors.Add(new { row = i + 1, message = $"Invalid question type '{qType}'." });
                continue;
            }
            if (!Enum.TryParse<QuestionDifficulty>(diffStr, ignoreCase: true, out var diff))
            {
                diff = QuestionDifficulty.Medium;
            }
            if (string.IsNullOrWhiteSpace(prompt) || string.IsNullOrWhiteSpace(correct))
            {
                errors.Add(new { row = i + 1, message = "Prompt and correct answer are required." });
                continue;
            }
            if (!seenPrompts.Add(prompt))
            {
                duplicates++;
                continue;
            }
            decimal marks = decimal.TryParse(cols[5].Trim(), out decimal m) && m > 0 ? m : 1m;
            decimal neg = cols.Length > 6 && decimal.TryParse(cols[6].Trim(), out decimal n) && n >= 0 ? n : 0m;
            string tags = cols.Length > 7 ? cols[7].Trim() : string.Empty;

            validItems.Add(new QuestionBankItem
            {
                TenantId = session.ActiveTenantId!.Value,
                SubjectCode = req.SubjectCode.Trim().ToUpperInvariant(),
                Topic = topic,
                QuestionType = qType,
                Difficulty = diff,
                Prompt = prompt,
                CorrectAnswerJson = JsonSerializer.Serialize(new { answer = correct }),
                CorrectAnswerHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(correct.ToUpperInvariant()))),
                DefaultMarks = marks,
                NegativeMarks = neg,
                TagsCsv = tags,
                IsActive = true,
                CreatedByUserId = session.UserId,
                CreatedAtUtc = clock.UtcNow,
                CreatedBy = session.UserId.ToString("D")
            });
        }

        if (!req.PreviewOnly && validItems.Count > 0)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            db.QuestionBankItems.AddRange(validItems);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        return ServiceOutcome.Ok(new
        {
            previewOnly = req.PreviewOnly,
            totalRows = lines.Length - 1,
            validRows = validItems.Count,
            invalidRows = errors.Count,
            duplicateRows = duplicates,
            importedRows = req.PreviewOnly ? 0 : validItems.Count,
            errors
        });
    }

    // ─── Grading Scales & Test Series ─────────────────────────────────────────

    public async Task<ServiceOutcome> ListGradingScalesAsync(CancellationToken ct)
    {
        var (_, err) = CheckAuthenticated(authz);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.GradingScales.AsNoTracking().Include(s => s.Bands).OrderByDescending(s => s.IsDefault).ThenBy(s => s.Code).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateGradingScaleAsync(CreateGradingScaleRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.ExamsManage);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        var scale = new GradingScale
        {
            TenantId = tenantId,
            Code = req.Code.Trim().ToUpperInvariant(),
            Name = req.Name.Trim(),
            IsDefault = req.IsDefault,
            IsActive = true,
            CreatedAtUtc = clock.UtcNow,
            CreatedBy = session.UserId.ToString("D")
        };
        foreach (var b in req.Bands)
        {
            scale.Bands.Add(new GradeBand
            {
                TenantId = tenantId,
                GradingScaleId = scale.Id,
                GradeLetter = b.GradeLetter.Trim().ToUpperInvariant(),
                MinPercentage = b.MinPercentage,
                MaxPercentage = b.MaxPercentage,
                GradePoint = b.GradePoint,
                IsPass = b.IsPass
            });
        }
        try { GradingEngine.ValidateScale(scale.Bands.ToList()); }
        catch (DomainException ex) { return ServiceOutcome.Fail(400, "INVALID_GRADING_SCALE", "Invalid grading scale", ex.Message); }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (req.IsDefault)
        {
            await db.GradingScales.Where(s => s.TenantId == tenantId && s.IsDefault)
                .ExecuteUpdateAsync(u => u.SetProperty(s => s.IsDefault, false), ct);
        }
        db.GradingScales.Add(scale);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/grading-scales/{scale.Id}", scale);
    }

    public async Task<ServiceOutcome> UpdateGradingScaleAsync(Guid scaleId, UpdateGradingScaleRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.ExamsManage);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        var newBands = req.Bands.Select(b => new GradeBand
        {
            TenantId = tenantId,
            GradingScaleId = scaleId,
            GradeLetter = b.GradeLetter.Trim().ToUpperInvariant(),
            MinPercentage = b.MinPercentage,
            MaxPercentage = b.MaxPercentage,
            GradePoint = b.GradePoint,
            IsPass = b.IsPass
        }).ToList();

        try { GradingEngine.ValidateScale(newBands); }
        catch (DomainException ex) { return ServiceOutcome.Fail(400, "INVALID_GRADING_SCALE", "Invalid grading scale", ex.Message); }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var scale = await db.GradingScales.Include(s => s.Bands).FirstOrDefaultAsync(s => s.Id == scaleId, ct);
        if (scale is null) { return ServiceOutcome.Fail(404, "GRADING_SCALE_NOT_FOUND", "Not found", "Grading scale not found."); }
        if (req.IsDefault && !scale.IsDefault)
        {
            await db.GradingScales.Where(s => s.TenantId == tenantId && s.IsDefault && s.Id != scaleId)
                .ExecuteUpdateAsync(u => u.SetProperty(s => s.IsDefault, false), ct);
        }

        scale.Name = req.Name.Trim();
        scale.IsDefault = req.IsDefault;
        scale.IsActive = req.IsActive;
        scale.UpdatedAtUtc = clock.UtcNow;
        db.GradeBands.RemoveRange(scale.Bands);
        db.GradeBands.AddRange(newBands);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(scale);
    }

    public async Task<ServiceOutcome> ListTestSeriesAsync(CancellationToken ct)
    {
        var (_, err) = CheckAuthenticated(authz);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.TestSeries.AsNoTracking().OrderBy(s => s.Code).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateTestSeriesAsync(CreateTestSeriesRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.ExamsManage);
        if (err is not null || session is null) { return err!; }
        var series = new TestSeries { TenantId = session.ActiveTenantId!.Value, Code = req.Code.Trim().ToUpperInvariant(), Name = req.Name.Trim(), TargetCourseOrBatchId = req.TargetCourseOrBatchId };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.TestSeries.Add(series);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/exams/test-series/{series.Id}", series);
    }

    // ─── Exams CRUD & Lifecycle ───────────────────────────────────────────────

    public async Task<ServiceOutcome> ListExamsAsync(CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        bool canManage = IsStaffManager() || authz.HasPermission(PermissionCodes.ExamsMarksWrite);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.Exams.AsNoTracking().Include(e => e.Subjects).AsQueryable();
        if (!canManage) { q = q.Where(e => e.Status == ExamStatus.Published); }
        else if (!session.AllBranchesAllowed) { q = q.Where(e => session.AllowedBranchIds.Contains(e.BranchId)); }

        var list = await q.OrderByDescending(e => e.CreatedAtUtc).Take(100).ToListAsync(ct);
        // Never leak answerKeyJson to non-manager callers!
        var projected = list.Select(e => ProjectExam(e, includeAnswerKeys: IsStaffManager())).ToList();
        return ServiceOutcome.Ok(projected);
    }

    public async Task<ServiceOutcome> GetExamAsync(Guid examId, CancellationToken ct)
    {
        var (_, err) = CheckAuthenticated(authz);
        if (err is not null) { return err; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var exam = await db.Exams.AsNoTracking().Include(e => e.Subjects).Include(e => e.Roster).FirstOrDefaultAsync(e => e.Id == examId, ct);
        if (exam is null) { return ServiceOutcome.Fail(404, "EXAM_NOT_FOUND", "Not found", "Exam not found."); }
        if (exam.Status != ExamStatus.Published && !IsStaffReader())
        {
            return ServiceOutcome.Fail(403, "RESULTS_NOT_PUBLISHED", "Not published", "Unpublished exams are only visible to exam staff.");
        }
        return ServiceOutcome.Ok(ProjectExam(exam, includeAnswerKeys: IsStaffManager()));
    }

    public async Task<ServiceOutcome> CreateExamAsync(CreateExamRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.ExamsManage);
        if (err is not null || session is null) { return err!; }
        if (!authz.HasBranchAccess(req.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot create exams in another branch.");
        }
        var validation = await ExamValidator.ValidateAsync(req, ct);
        if (!validation.IsValid || req.Subjects.Any(s => s.MaxMarks <= 0m || s.PassMarks < 0m || s.PassMarks > s.MaxMarks))
        {
            return ServiceOutcome.Fail(400, "INVALID_EXAM_SUBJECTS", "Invalid subjects", "Exams require valid code, title, and papers with maxMarks > 0 and passMarks <= maxMarks.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        var now = clock.UtcNow;
        var exam = new EduCare.Modules.Exam.Domain.Exam
        {
            TenantId = tenantId,
            BranchId = req.BranchId,
            AcademicSessionId = req.AcademicSessionId,
            ScopeType = req.ScopeType?.Trim().ToLowerInvariant(),
            ScopeId = req.ScopeId,
            TestSeriesId = req.TestSeriesId,
            GradingScaleId = req.GradingScaleId,
            Code = req.Code.Trim().ToUpperInvariant(),
            Title = req.Title.Trim(),
            ExamType = req.ExamType.Trim(),
            Mode = req.Mode,
            AcademicSessionName = req.AcademicSessionName.Trim(),
            Status = ExamStatus.Draft,
            CreatedByUserId = session.UserId,
            CreatedAtUtc = now,
            CreatedBy = session.UserId.ToString("D")
        };

        foreach (var s in req.Subjects)
        {
            exam.Subjects.Add(new ExamSubject
            {
                TenantId = tenantId,
                ExamId = exam.Id,
                SubjectId = s.SubjectId,
                SubjectName = s.SubjectName.Trim(),
                MaxMarks = decimal.Round(s.MaxMarks, 4),
                PassMarks = decimal.Round(s.PassMarks, 4),
                PositiveMarksPerCorrect = Math.Max(0m, s.PositiveMarksPerCorrect),
                NegativeMarksPerWrong = Math.Max(0m, s.NegativeMarksPerWrong),
                ScheduledStartUtc = s.ScheduledStartUtc,
                DurationMinutes = Math.Clamp(s.DurationMinutes, 10, 480),
                AnswerKeyJson = s.AnswerKeyJson,
                CreatedAtUtc = now,
                CreatedBy = session.UserId.ToString("D")
            });
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Exams.Add(exam);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/exams/{exam.Id}", ProjectExam(exam, includeAnswerKeys: true));
    }

    public async Task<ServiceOutcome> UpdateExamAsync(Guid examId, UpdateExamRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.ExamsManage);
        if (err is not null || session is null) { return err!; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var exam = await db.Exams.Include(e => e.Subjects).FirstOrDefaultAsync(e => e.Id == examId, ct);
        if (exam is null) { return ServiceOutcome.Fail(404, "EXAM_NOT_FOUND", "Not found", "Exam not found."); }
        if (!ExamDomainRules.CanEditMarksDirectly(exam.Status))
        {
            return ServiceOutcome.Fail(409, "EXAM_NOT_EDITABLE", "Exam locked", "Approved or published exams cannot be edited directly.");
        }

        exam.Title = req.Title.Trim();
        exam.ExamType = req.ExamType.Trim();
        exam.Mode = req.Mode;
        exam.GradingScaleId = req.GradingScaleId;
        exam.ScopeType = req.ScopeType?.Trim().ToLowerInvariant();
        exam.ScopeId = req.ScopeId;
        exam.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(ProjectExam(exam, includeAnswerKeys: true));
    }

    public async Task<ServiceOutcome> TransitionExamStatusAsync(Guid examId, ExamStatus targetStatus, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.ExamsManage);
        if (err is not null || session is null) { return err!; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var exam = await db.Exams.FirstOrDefaultAsync(e => e.Id == examId, ct);
        if (exam is null) { return ServiceOutcome.Fail(404, "EXAM_NOT_FOUND", "Not found", "Exam not found."); }
        if (!ExamDomainRules.CanTransition(exam.Status, targetStatus))
        {
            return ServiceOutcome.Fail(409, "INVALID_EXAM_TRANSITION", "Invalid transition", $"Cannot transition exam from '{exam.Status}' to '{targetStatus}'.");
        }

        var prev = exam.Status;
        exam.Status = targetStatus;
        exam.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(session.ActiveTenantId, exam.BranchId, session.UserId, "user",
            "exam.lifecycle_transition", "exam", examId.ToString("D"), "succeeded",
            $"{prev} -> {targetStatus}", correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(new { exam.Id, previousStatus = prev.ToString(), status = exam.Status.ToString() });
    }

    public async Task<ServiceOutcome> AddExamRosterAsync(Guid examId, AddExamRosterRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.ExamsManage);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        bool exists = await db.Exams.AsNoTracking().AnyAsync(e => e.Id == examId, ct);
        if (!exists) { return ServiceOutcome.Fail(404, "EXAM_NOT_FOUND", "Not found", "Exam not found."); }
        foreach (var entry in req.Entries)
        {
            db.ExamRosterEntries.Add(new ExamRosterEntry { TenantId = tenantId, ExamId = examId, StudentId = entry.StudentId, RollNumber = entry.RollNumber.Trim() });
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(new { added = req.Entries.Count });
    }

    // ─── Marks Entry & OMR Batch Evaluation ───────────────────────────────────

    public async Task<ServiceOutcome> RecordExamMarksAsync(Guid examId, Guid examSubjectId, RecordExamMarksRequest req, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        if (!authz.HasPermission(PermissionCodes.ExamsMarksWrite) && !authz.HasPermission(PermissionCodes.ExamsManage))
        {
            return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Missing required permission 'exams.marks.write'.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var exam = await db.Exams.AsNoTracking().FirstOrDefaultAsync(e => e.Id == examId, ct);
        var subject = await db.ExamSubjects.AsNoTracking().FirstOrDefaultAsync(s => s.Id == examSubjectId && s.ExamId == examId, ct);
        if (exam is null || subject is null) { return ServiceOutcome.Fail(404, "EXAM_SUBJECT_NOT_FOUND", "Not found", "Exam paper not found."); }
        if (!ExamDomainRules.CanEditMarksDirectly(exam.Status))
        {
            return ServiceOutcome.Fail(409, "EXAM_NOT_EDITABLE", "Immutable", "Marks cannot be edited directly after approval or publication; submit a re-evaluation request.");
        }

        foreach (var m in req.Marks)
        {
            if (!ExamDomainRules.IsMarkWithinRange(m.MarksObtained, m.IsAbsent, subject.MaxMarks))
            {
                return ServiceOutcome.Fail(409, "MARKS_EXCEED_MAX", "Marks exceed maximum", $"Marks must be between 0 and {subject.MaxMarks}.");
            }
            var existing = await db.ExamMarks.FirstOrDefaultAsync(x => x.ExamSubjectId == examSubjectId && x.StudentId == m.StudentId, ct);
            if (existing is null)
            {
                db.ExamMarks.Add(new ExamMark
                {
                    TenantId = tenantId,
                    ExamId = examId,
                    ExamSubjectId = examSubjectId,
                    StudentId = m.StudentId,
                    MarksObtained = m.IsAbsent ? null : decimal.Round(m.MarksObtained!.Value, 4),
                    IsAbsent = m.IsAbsent,
                    Source = "manual",
                    Remarks = m.Remarks?.Trim(),
                    EnteredByUserId = session.UserId,
                    UpdatedAtUtc = now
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
        var (session, err) = CheckPermission(authz, PermissionCodes.ExamsManage);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var exam = await db.Exams.AsNoTracking().FirstOrDefaultAsync(e => e.Id == examId, ct);
        var subject = await db.ExamSubjects.AsNoTracking().FirstOrDefaultAsync(s => s.Id == examSubjectId && s.ExamId == examId, ct);
        if (exam is null || subject is null) { return ServiceOutcome.Fail(404, "EXAM_SUBJECT_NOT_FOUND", "Not found", "Exam paper not found."); }
        if (!ExamDomainRules.CanEditMarksDirectly(exam.Status))
        {
            return ServiceOutcome.Fail(409, "EXAM_NOT_EDITABLE", "Immutable", "Cannot CSV-import marks into an approved or published exam.");
        }

        IReadOnlyList<CsvMarkRow> rows;
        try { rows = OfflineMarksCsvParser.Parse(req.CsvContent, subject.MaxMarks); }
        catch (DomainException ex) { return ServiceOutcome.Fail(400, ex.ErrorCode, "Invalid CSV", ex.Message); }

        foreach (var r in rows)
        {
            var existing = await db.ExamMarks.FirstOrDefaultAsync(x => x.ExamSubjectId == examSubjectId && x.StudentId == r.StudentId, ct);
            if (existing is null)
            {
                db.ExamMarks.Add(new ExamMark
                {
                    TenantId = tenantId, ExamId = examId, ExamSubjectId = examSubjectId, StudentId = r.StudentId,
                    MarksObtained = r.IsAbsent ? null : r.MarksObtained, IsAbsent = r.IsAbsent, Source = "csv_import",
                    EnteredByUserId = session.UserId, UpdatedAtUtc = now
                });
            }
            else
            {
                existing.MarksObtained = r.IsAbsent ? null : r.MarksObtained;
                existing.IsAbsent = r.IsAbsent;
                existing.Source = "csv_import";
                existing.EnteredByUserId = session.UserId;
                existing.UpdatedAtUtc = now;
            }
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(new { imported = rows.Count });
    }

    public async Task<ServiceOutcome> ImportOmrBatchAsync(Guid examId, ImportOmrBatchRequest req, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.ExamsManage);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var exam = await db.Exams.AsNoTracking().FirstOrDefaultAsync(e => e.Id == examId, ct);
        var subject = await db.ExamSubjects.AsNoTracking().FirstOrDefaultAsync(s => s.Id == req.ExamSubjectId && s.ExamId == examId, ct);
        if (exam is null || subject is null) { return ServiceOutcome.Fail(404, "EXAM_SUBJECT_NOT_FOUND", "Not found", "Exam paper not found."); }
        if (!ExamDomainRules.CanEditMarksDirectly(exam.Status))
        {
            return ServiceOutcome.Fail(409, "EXAM_NOT_EDITABLE", "Immutable", "Cannot import OMR marks into an approved or published exam.");
        }

        string? keyJson = !string.IsNullOrWhiteSpace(req.AnswerKeyJson) ? req.AnswerKeyJson : subject.AnswerKeyJson;
        if (string.IsNullOrWhiteSpace(keyJson))
        {
            return ServiceOutcome.Fail(400, "OMR_IMPORT_INVALID", "Answer key required", "Provide answerKeyJson on the request or configure it on the exam paper.");
        }

        IReadOnlyList<OmrEvaluationRow> evaluated;
        try
        {
            evaluated = omrImporter.EvaluateStructuredPayload(
                req.PayloadContent, req.Format, keyJson,
                subject.PositiveMarksPerCorrect, subject.NegativeMarksPerWrong, subject.MaxMarks);
        }
        catch (Exception ex) when (ex is InvalidOperationException or JsonException)
        {
            return ServiceOutcome.Fail(400, "OMR_IMPORT_INVALID", "Invalid OMR file", ex.Message);
        }

        var rosterByRoll = await db.ExamRosterEntries.AsNoTracking()
            .Where(r => r.ExamId == examId)
            .ToDictionaryAsync(r => r.RollNumber, r => r.StudentId, StringComparer.OrdinalIgnoreCase, ct);
        var existingMarks = await db.ExamMarks
            .Where(m => m.ExamSubjectId == req.ExamSubjectId)
            .ToDictionaryAsync(m => m.StudentId, ct);

        var unmatched = new List<string>();
        var conflicts = new List<string>();
        var matched = new List<(Guid StudentId, OmrEvaluationRow Eval)>();

        foreach (var ev in evaluated)
        {
            if (!rosterByRoll.TryGetValue(ev.RollNumber, out Guid studentId))
            {
                unmatched.Add(ev.RollNumber);
                continue;
            }
            if (existingMarks.TryGetValue(studentId, out var prev) && !string.Equals(prev.Source, "omr", StringComparison.OrdinalIgnoreCase))
            {
                conflicts.Add(ev.RollNumber);
            }
            matched.Add((studentId, ev));
        }

        if (!req.PreviewOnly && conflicts.Count > 0 && !req.OverwriteExisting)
        {
            return new ServiceOutcome(409, Body: new
            {
                status = 409,
                code = "OMR_MARKS_CONFLICT",
                errorCode = "OMR_MARKS_CONFLICT",
                title = "Existing manual marks detected",
                detail = $"{conflicts.Count} sheet(s) conflict with existing manual marks. Confirm overwriteExisting=true to replace them.",
                conflictingRollNumbers = conflicts
            });
        }

        var now = clock.UtcNow;
        var batch = new OmrImportBatch
        {
            TenantId = tenantId,
            ExamId = examId,
            ExamSubjectId = req.ExamSubjectId,
            FileName = req.FileName.Trim(),
            Status = req.PreviewOnly ? OmrBatchStatus.Previewed : OmrBatchStatus.Completed,
            TotalSheets = evaluated.Count,
            ValidSheets = matched.Count,
            UnmatchedCount = unmatched.Count,
            ConflictCount = conflicts.Count,
            ErrorSummaryJson = unmatched.Count > 0 || conflicts.Count > 0
                ? JsonSerializer.Serialize(new { unmatchedRollNumbers = unmatched, conflictingRollNumbers = conflicts })
                : null,
            ImportedByUserId = session.UserId,
            CreatedAtUtc = now,
            CreatedBy = session.UserId.ToString("D")
        };
        db.OmrImportBatches.Add(batch);

        if (!req.PreviewOnly)
        {
            foreach (var (studentId, ev) in matched)
            {
                if (existingMarks.TryGetValue(studentId, out var existing))
                {
                    if (!string.Equals(existing.Source, "omr", StringComparison.OrdinalIgnoreCase) && !req.OverwriteExisting)
                    {
                        continue;
                    }
                    existing.MarksObtained = ev.FinalScore;
                    existing.IsAbsent = false;
                    existing.Source = "omr";
                    existing.Remarks = $"OMR C:{ev.CorrectCount} I:{ev.IncorrectCount} U:{ev.UnansweredCount} (+{ev.PositiveScore}/-{ev.NegativeDeduction})";
                    existing.EnteredByUserId = session.UserId;
                    existing.UpdatedAtUtc = now;
                }
                else
                {
                    db.ExamMarks.Add(new ExamMark
                    {
                        TenantId = tenantId, ExamId = examId, ExamSubjectId = req.ExamSubjectId, StudentId = studentId,
                        MarksObtained = ev.FinalScore, IsAbsent = false, Source = "omr",
                        Remarks = $"OMR C:{ev.CorrectCount} I:{ev.IncorrectCount} U:{ev.UnansweredCount} (+{ev.PositiveScore}/-{ev.NegativeDeduction})",
                        EnteredByUserId = session.UserId, UpdatedAtUtc = now
                    });
                }
            }
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        if (!req.PreviewOnly)
        {
            await audit.RecordAsync(tenantId, exam.BranchId, session.UserId, "user", "exam.omr_batch_imported",
                "omr_import_batch", batch.Id.ToString("D"), "succeeded",
                $"valid={matched.Count}, unmatched={unmatched.Count}, conflicts={conflicts.Count}", correlationId, null, cancellationToken: ct);
        }

        return ServiceOutcome.Ok(new
        {
            batchId = batch.Id,
            previewOnly = req.PreviewOnly,
            totalSheets = evaluated.Count,
            validSheets = matched.Count,
            unmatchedRollNumbers = unmatched,
            conflictingRollNumbers = conflicts,
            evaluations = evaluated
        });
    }

    public async Task<ServiceOutcome> ProcessOmrSheetAsync(Guid examId, Guid examSubjectId, ProcessOmrSheetRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.ExamsManage);
        if (err is not null || session is null) { return err!; }
        await using (var checkTx = await db.Database.BeginTransactionAsync(ct))
        {
            var exam = await db.Exams.AsNoTracking().FirstOrDefaultAsync(e => e.Id == examId, ct);
            var subject = await db.ExamSubjects.AsNoTracking().FirstOrDefaultAsync(s => s.Id == examSubjectId && s.ExamId == examId, ct);
            if (exam is null || subject is null) { return ServiceOutcome.Fail(404, "EXAM_SUBJECT_NOT_FOUND", "Not found", "Exam paper not found."); }
            if (!ExamDomainRules.CanEditMarksDirectly(exam.Status)) { return ServiceOutcome.Fail(409, "EXAM_NOT_EDITABLE", "Immutable", "Cannot post OMR marks into an approved or published exam."); }
        }

        var result = await omr.ProcessSheetAsync(examId, req.StudentId, req.SheetObjectKey, req.AnswerKeyJson, ct);
        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var mark = new ExamMark
        {
            TenantId = tenantId, ExamId = examId, ExamSubjectId = examSubjectId, StudentId = req.StudentId,
            MarksObtained = result.RawScore, IsAbsent = false, Source = "omr",
            Remarks = $"OMR:{result.ProviderReference}", EnteredByUserId = session.UserId, UpdatedAtUtc = clock.UtcNow
        };
        db.ExamMarks.Add(mark);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(new { omr = result, markId = mark.Id });
    }

    // ─── Approval & Publication Pipeline ──────────────────────────────────────

    public async Task<ServiceOutcome> SubmitExamForReviewAsync(Guid examId, CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.ExamsMarksWrite);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var exam = await db.Exams.FirstOrDefaultAsync(e => e.Id == examId, ct);
        if (exam is null) { return ServiceOutcome.Fail(404, "EXAM_NOT_FOUND", "Not found", "Exam not found."); }
        if (exam.Status is not (ExamStatus.Draft or ExamStatus.MarksEntry))
        {
            return ServiceOutcome.Fail(409, "INVALID_EXAM_TRANSITION", "Invalid state", "Only draft or marks-entry exams can be submitted for review.");
        }
        exam.Status = ExamStatus.InReview;
        exam.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(ProjectExam(exam, includeAnswerKeys: false));
    }

    public async Task<ServiceOutcome> ApproveExamAsync(Guid examId, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.ExamsPublish);
        if (err is not null || session is null) { return err!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var exam = await db.Exams.FirstOrDefaultAsync(e => e.Id == examId, ct);
        if (exam is null) { return ServiceOutcome.Fail(404, "EXAM_NOT_FOUND", "Not found", "Exam not found."); }
        if (exam.Status != ExamStatus.InReview)
        {
            return ServiceOutcome.Fail(409, "INVALID_EXAM_TRANSITION", "Invalid state", "Only exams in review can be approved.");
        }
        if (exam.CreatedByUserId == session.UserId)
        {
            return ServiceOutcome.Fail(403, "SELF_APPROVAL_DENIED", "Independent review required", "Exam creator cannot self-approve exam results.");
        }
        exam.Status = ExamStatus.Approved;
        exam.ApprovedByUserId = session.UserId;
        exam.ApprovedAtUtc = clock.UtcNow;
        exam.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await audit.RecordAsync(session.ActiveTenantId, exam.BranchId, session.UserId, "user", "exam.results_approved", "exam", examId.ToString("D"), "succeeded", exam.Code, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(ProjectExam(exam, includeAnswerKeys: true));
    }

    public async Task<ServiceOutcome> PublishExamAsync(Guid examId, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.ExamsPublish);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        List<Guid> affectedStudentIds;
        EduCare.Modules.Exam.Domain.Exam? exam;
        int pdfStoredCount = 0;

        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            exam = await db.Exams.Include(e => e.Subjects).FirstOrDefaultAsync(e => e.Id == examId, ct);
            if (exam is null) { return ServiceOutcome.Fail(404, "EXAM_NOT_FOUND", "Not found", "Exam not found."); }
            if (exam.Status == ExamStatus.Published)
            {
                return ServiceOutcome.Fail(409, "RESULT_ALREADY_PUBLISHED", "Already published", "Results for this examination have already been published.");
            }
            if (exam.Status != ExamStatus.Approved)
            {
                return ServiceOutcome.Fail(409, "APPROVAL_REQUIRED", "Approval required", "Results must be independently approved before publication.");
            }

            affectedStudentIds = await RecalculateResultSummariesAsync(tenantId, exam, session.UserId, ct);
            exam.Status = ExamStatus.Published;
            exam.PublishedAtUtc = clock.UtcNow;
            exam.UpdatedAtUtc = clock.UtcNow;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        // Best-effort StorageService PDF archival when configured (never blocks publication in dev without S3)
        var objectStorage = serviceProvider.GetService<IObjectStorageService>();
        if (objectStorage is not null && affectedStudentIds.Count <= 200)
        {
            foreach (Guid sid in affectedStudentIds)
            {
                try
                {
                    var pdfOutcome = await GetReportCardPdfAsync(sid, examId, ct);
                    if (pdfOutcome.FileBytes is { Length: > 0 })
                    {
                        using var ms = new MemoryStream(pdfOutcome.FileBytes);
                        var stored = await objectStorage.PutPrivateObjectAsync(tenantId, "report-cards", ".pdf", ms, "application/pdf", ct);
                        await using var ptx = await db.Database.BeginTransactionAsync(ct);
                        await db.ExamResultSummaries
                            .Where(s => s.ExamId == examId && s.StudentId == sid)
                            .ExecuteUpdateAsync(u => u.SetProperty(s => s.ReportCardObjectKey, stored.ObjectKey), ct);
                        await ptx.CommitAsync(ct);
                        pdfStoredCount++;
                    }
                }
                catch
                {
                    // StorageService may be unconfigured in local environments; PDF remains generated on demand.
                    break;
                }
            }
        }

        await cache.InvalidateExamAsync(tenantId, examId, affectedStudentIds, ct);

        await audit.RecordAsync(tenantId, exam.BranchId, session.UserId, "user", "exam.results_published", "exam", examId.ToString("D"), "succeeded",
            $"{affectedStudentIds.Count} summaries, {pdfStoredCount} PDFs archived", correlationId, null,
            outboxEventType: "ExamResultsPublished",
            outboxPayloadJson: JsonSerializer.Serialize(new { tenantId, examId, exam.Code, exam.Title, studentCount = affectedStudentIds.Count }),
            cancellationToken: ct);

        if (pdfStoredCount > 0)
        {
            await audit.RecordAsync(tenantId, exam.BranchId, session.UserId, "user", "exam.report_cards_generated", "exam", examId.ToString("D"), "succeeded",
                $"{pdfStoredCount} report card PDFs", correlationId, null,
                outboxEventType: "ReportCardGenerated",
                outboxPayloadJson: JsonSerializer.Serialize(new { tenantId, examId, count = pdfStoredCount }),
                cancellationToken: ct);
        }

        return ServiceOutcome.Ok(new { examId, status = exam.Status.ToString(), studentCount = affectedStudentIds.Count, reportCardsStored = pdfStoredCount });
    }

    // ─── Results, Rankings, Analytics & PDF Report Cards (Redis Cached) ───────

    public async Task<ServiceOutcome> GetResultsAsync(Guid examId, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var exam = await db.Exams.AsNoTracking().FirstOrDefaultAsync(e => e.Id == examId, ct);
        if (exam is null) { return ServiceOutcome.Fail(404, "EXAM_NOT_FOUND", "Not found", "Exam not found."); }
        if (exam.Status != ExamStatus.Published && !IsStaffReader())
        {
            return ServiceOutcome.Fail(403, "RESULTS_NOT_PUBLISHED", "Not published", "Results are not published yet.");
        }

        var summaries = await db.ExamResultSummaries.AsNoTracking()
            .Where(s => s.ExamId == examId)
            .OrderBy(s => s.Rank)
            .ToListAsync(ct);

        if (IsStaffReader())
        {
            return ServiceOutcome.Ok(new { examId, exam.Title, status = exam.Status.ToString(), results = summaries });
        }

        var allowed = await GetPermittedStudentIdsAsync(tenantId, session.UserId, ct);
        return ServiceOutcome.Ok(new { examId, exam.Title, status = exam.Status.ToString(), results = summaries.Where(s => allowed.Contains(s.StudentId)).ToList() });
    }

    public async Task<ServiceOutcome> GetExamAnalyticsAsync(Guid examId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.ExamsRead);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        string key = ExamDomainRules.BuildAnalyticsCacheKey(tenantId, examId);
        var cached = await cache.TryGetAsync<object>(key, ct);
        if (cached is not null) { return ServiceOutcome.Ok(cached); }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var exam = await db.Exams.AsNoTracking().Include(e => e.Subjects).FirstOrDefaultAsync(e => e.Id == examId, ct);
        if (exam is null) { return ServiceOutcome.Fail(404, "EXAM_NOT_FOUND", "Not found", "Exam not found."); }
        if (exam.Status != ExamStatus.Published && !IsStaffReader())
        {
            return ServiceOutcome.Fail(403, "RESULTS_NOT_PUBLISHED", "Not published", "Analytics are only visible after publication.");
        }

        var summaries = await db.ExamResultSummaries.AsNoTracking().Where(s => s.ExamId == examId).OrderBy(s => s.Rank).ToListAsync(ct);
        var marks = await db.ExamMarks.AsNoTracking().Where(m => m.ExamId == examId).ToListAsync(ct);

        var subjectAverages = exam.Subjects.Select(s =>
        {
            var subMarks = marks.Where(m => m.ExamSubjectId == s.Id && !m.IsAbsent && m.MarksObtained.HasValue).Select(m => m.MarksObtained!.Value).ToList();
            return new
            {
                s.Id,
                s.SubjectName,
                s.MaxMarks,
                enteredCount = subMarks.Count,
                absentCount = marks.Count(m => m.ExamSubjectId == s.Id && m.IsAbsent),
                averageScore = subMarks.Count > 0 ? decimal.Round(subMarks.Average(), 2) : 0m,
                highestScore = subMarks.Count > 0 ? subMarks.Max() : 0m
            };
        }).ToList();

        var analytics = new
        {
            examId,
            exam.Title,
            status = exam.Status.ToString(),
            totalStudents = summaries.Count,
            marksEntered = marks.Count,
            absentCount = marks.Count(m => m.IsAbsent),
            passCount = summaries.Count(s => s.IsPass),
            failCount = summaries.Count(s => !s.IsPass && !s.IsAbsent),
            passPercentage = summaries.Count > 0 ? decimal.Round(summaries.Count(s => s.IsPass) * 100m / summaries.Count, 2) : 0m,
            highestScore = summaries.Count > 0 ? summaries.Max(s => s.TotalObtained) : 0m,
            lowestScore = summaries.Count > 0 ? summaries.Min(s => s.TotalObtained) : 0m,
            averageScore = summaries.Count > 0 ? decimal.Round(summaries.Average(s => s.TotalObtained), 2) : 0m,
            toppers = summaries.Take(10).Select(s => new { s.StudentId, s.TotalObtained, s.TotalMax, s.Percentage, s.Rank, s.Percentile }),
            subjectAverages
        };

        if (exam.Status == ExamStatus.Published)
        {
            await cache.TrySetAsync(key, analytics, ExamCacheHelper.AnalyticsTtl, ct);
        }
        return ServiceOutcome.Ok(analytics);
    }

    public async Task<ServiceOutcome> GetExamRankingsAsync(Guid examId, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var exam = await db.Exams.AsNoTracking().FirstOrDefaultAsync(e => e.Id == examId, ct);
        if (exam is null) { return ServiceOutcome.Fail(404, "EXAM_NOT_FOUND", "Not found", "Exam not found."); }
        if (exam.Status != ExamStatus.Published && !IsStaffReader())
        {
            return ServiceOutcome.Fail(403, "RESULTS_NOT_PUBLISHED", "Not published", "Rankings are only visible once results are published.");
        }

        var totals = await db.ExamMarks.AsNoTracking()
            .Where(m => m.ExamId == examId)
            .GroupBy(m => m.StudentId)
            .Select(g => new { StudentId = g.Key, TotalScore = g.Sum(x => x.MarksObtained ?? 0m) })
            .ToListAsync(ct);
        var rankings = RankPercentileCalculator.Compute(totals.Select(t => (t.StudentId, t.TotalScore)).ToList());
        if (IsStaffReader())
        {
            return ServiceOutcome.Ok(new { examId, exam.Title, rankings });
        }

        var allowed = await GetPermittedStudentIdsAsync(tenantId, session.UserId, ct);
        if (allowed.Count == 0) { return ServiceOutcome.Fail(403, "INVALID_STUDENT_ACCESS", "Access denied", "You are not authorized to view rankings for this exam."); }
        return ServiceOutcome.Ok(new { examId, exam.Title, rankings = rankings.Where(r => allowed.Contains(r.StudentId)).ToList() });
    }

    public async Task<ServiceOutcome> GetReportCardAsync(Guid examId, Guid studentId, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        if (!IsStaffReader())
        {
            var allowed = await GetPermittedStudentIdsAsync(tenantId, session.UserId, ct);
            if (!allowed.Contains(studentId))
            {
                return ServiceOutcome.Fail(403, "INVALID_STUDENT_ACCESS", "Access denied", "You may only view your own or linked child's published report card.");
            }
        }

        string cacheKey = ExamDomainRules.BuildResultCacheKey(tenantId, examId, studentId);
        var cached = await cache.TryGetAsync<object>(cacheKey, ct);
        if (cached is not null) { return ServiceOutcome.Ok(cached); }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var exam = await db.Exams.AsNoTracking().Include(e => e.Subjects).FirstOrDefaultAsync(e => e.Id == examId, ct);
        if (exam is null) { return ServiceOutcome.Fail(404, "EXAM_NOT_FOUND", "Not found", "Exam not found."); }
        if (exam.BranchId != Guid.Empty && IsStaffReader() && !authz.HasBranchAccess(exam.BranchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch's exam records.");
        }
        if (exam.Status != ExamStatus.Published && !IsStaffManager())
        {
            return ServiceOutcome.Fail(403, "RESULTS_NOT_PUBLISHED", "Not published", "Report card is not published yet.");
        }

        var bands = exam.GradingScaleId.HasValue
            ? await db.GradeBands.AsNoTracking().Where(b => b.GradingScaleId == exam.GradingScaleId.Value).ToListAsync(ct)
            : [];
        var marks = await db.ExamMarks.AsNoTracking().Where(m => m.ExamId == examId && m.StudentId == studentId).ToListAsync(ct);
        var summary = await db.ExamResultSummaries.AsNoTracking().FirstOrDefaultAsync(s => s.ExamId == examId && s.StudentId == studentId, ct);

        decimal totalObtained = 0m, totalMax = 0m;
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
        var payload = new
        {
            examId,
            exam.Title,
            exam.AcademicSessionName,
            studentId,
            status = exam.Status.ToString(),
            totalObtained,
            totalMax,
            overall,
            rank = summary?.Rank,
            percentile = summary?.Percentile,
            reportCardObjectKey = summary?.ReportCardObjectKey,
            subjects = subjectRows
        };

        if (exam.Status == ExamStatus.Published)
        {
            await cache.TrySetAsync(cacheKey, payload, ExamCacheHelper.ResultTtl, ct);
        }

        return ServiceOutcome.Ok(payload);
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
            var g = s.GetProperty("grade");
            string gradeLetter = g.TryGetProperty("gradeLetter", out var gl) ? gl.GetString() ?? "N/A" : "N/A";
            lines.Add($"{s.GetProperty("subjectName").GetString()}: {s.GetProperty("obtained").GetDecimal():F2}/{s.GetProperty("maxMarks").GetDecimal():F2} ({gradeLetter})");
        }
        byte[] pdf = SimplePdfBuilder.BuildSinglePageTextPdf("EduCare Official Report Card", lines);
        return ServiceOutcome.File(pdf, "application/pdf", $"report-card-{studentId:N}-{examId:N}.pdf");
    }

    // ─── Re-evaluations ───────────────────────────────────────────────────────

    public async Task<ServiceOutcome> ListReevaluationsAsync(Guid? examId, ReevaluationStatus? status, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.ResultReevaluationRequests.AsNoTracking().AsQueryable();
        if (examId.HasValue) { q = q.Where(r => r.ExamId == examId.Value); }
        if (status.HasValue) { q = q.Where(r => r.Status == status.Value); }
        if (!IsStaffReader())
        {
            var allowed = await GetPermittedStudentIdsAsync(tenantId, session.UserId, ct);
            q = q.Where(r => allowed.Contains(r.StudentId));
        }

        return ServiceOutcome.Ok(await q.OrderByDescending(r => r.RequestedAtUtc).Take(100).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> RequestReevaluationAsync(RequestReevaluationRequest req, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        if (string.IsNullOrWhiteSpace(req.Reason))
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Reason required", "A mandatory reason is required for re-evaluation.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var mark = await db.ExamMarks.AsNoTracking().FirstOrDefaultAsync(m => m.Id == req.ExamMarkId, ct);
        if (mark is null) { return ServiceOutcome.Fail(404, "MARK_NOT_FOUND", "Not found", "Exam mark not found."); }
        var exam = await db.Exams.AsNoTracking().FirstOrDefaultAsync(e => e.Id == mark.ExamId, ct);
        if (exam is null || exam.Status != ExamStatus.Published)
        {
            return ServiceOutcome.Fail(403, "RESULTS_NOT_PUBLISHED", "Not published", "Re-evaluation requests are permitted only for published exams.");
        }

        if (!IsStaffReader())
        {
            var allowed = await GetPermittedStudentIdsAsync(tenantId, session.UserId, ct);
            if (!allowed.Contains(mark.StudentId))
            {
                return ServiceOutcome.Fail(403, "INVALID_STUDENT_ACCESS", "Access denied", "You may only request re-evaluation for your own or linked child's mark.");
            }
        }

        var r = new ResultReevaluationRequest
        {
            TenantId = tenantId,
            ExamId = mark.ExamId,
            ExamMarkId = mark.Id,
            StudentId = mark.StudentId,
            PreviousMarks = mark.MarksObtained ?? 0m,
            Reason = req.Reason.Trim(),
            Status = ReevaluationStatus.Pending,
            RequestedByUserId = session.UserId,
            RequestedAtUtc = clock.UtcNow
        };
        db.ResultReevaluationRequests.Add(r);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/exams/reevaluations", r);
    }

    public async Task<ServiceOutcome> DecideReevaluationAsync(Guid requestId, DecideReevaluationRequest req, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.ExamsManage);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        List<Guid> recalcStudents = [];
        Guid? affectedExamId = null;

        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            var reeval = await db.ResultReevaluationRequests.FirstOrDefaultAsync(r => r.Id == requestId, ct);
            if (reeval is null) { return ServiceOutcome.Fail(404, "REEVAL_NOT_FOUND", "Not found", "Re-evaluation request not found."); }
            if (reeval.Status is not (ReevaluationStatus.Pending or ReevaluationStatus.UnderReview))
            {
                return ServiceOutcome.Fail(409, "REEVALUATION_ALREADY_DECIDED", "Already decided", "Request was already reviewed.");
            }
            if (reeval.RequestedByUserId == session.UserId)
            {
                return ServiceOutcome.Fail(403, "SELF_APPROVAL_DENIED", "Denied", "Requestor cannot approve their own re-evaluation.");
            }

            var mark = await db.ExamMarks.FirstAsync(m => m.Id == reeval.ExamMarkId, ct);
            var paper = await db.ExamSubjects.AsNoTracking().FirstAsync(s => s.Id == mark.ExamSubjectId, ct);
            if (req.Approve && req.RevisedMarks.HasValue && (req.RevisedMarks.Value < 0m || req.RevisedMarks.Value > paper.MaxMarks))
            {
                return ServiceOutcome.Fail(409, "MARKS_EXCEED_MAX", "Marks exceed maximum", $"Revised marks must be between 0 and {paper.MaxMarks}.");
            }

            reeval.Status = req.Approve ? ReevaluationStatus.Approved : ReevaluationStatus.Rejected;
            reeval.ReviewedByUserId = session.UserId;
            reeval.DecisionNotes = req.DecisionNotes?.Trim();
            reeval.DecidedAtUtc = clock.UtcNow;
            reeval.UpdatedAtUtc = clock.UtcNow;
            affectedExamId = mark.ExamId;

            if (req.Approve && req.RevisedMarks.HasValue)
            {
                reeval.RevisedMarks = decimal.Round(req.RevisedMarks.Value, 4);
                mark.MarksObtained = reeval.RevisedMarks;
                mark.Source = "reevaluation";
                mark.Remarks = $"Re-evaluated ({reeval.PreviousMarks} -> {reeval.RevisedMarks})";
                mark.UpdatedAtUtc = clock.UtcNow;
                await db.SaveChangesAsync(ct);

                var exam = await db.Exams.Include(e => e.Subjects).FirstAsync(e => e.Id == mark.ExamId, ct);
                recalcStudents = await RecalculateResultSummariesAsync(tenantId, exam, session.UserId, ct);
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        if (affectedExamId.HasValue)
        {
            await cache.InvalidateExamAsync(tenantId, affectedExamId.Value, recalcStudents, ct);
        }

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "exam.reevaluation_decided", "reevaluation",
            requestId.ToString("D"), "succeeded", req.Approve ? "Approved" : "Rejected", correlationId, null,
            JsonSerializer.Serialize(new { req.Approve, req.RevisedMarks, req.DecisionNotes }), cancellationToken: ct);
        return ServiceOutcome.Ok(new { id = requestId, approved = req.Approve, revisedMarks = req.RevisedMarks });
    }

    // ─── Blueprints & Online Attempts ─────────────────────────────────────────

    public async Task<ServiceOutcome> ListBlueprintsAsync(CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.ExamsManage);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.TestBlueprints.AsNoTracking().OrderBy(b => b.Name).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateBlueprintAsync(CreateBlueprintRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.ExamsManage);
        if (err is not null || session is null) { return err!; }
        var bp = new TestBlueprint { TenantId = session.ActiveTenantId!.Value, Name = req.Name.Trim(), SubjectCode = req.SubjectCode.Trim().ToUpperInvariant(), TotalQuestions = req.TotalQuestions, TotalMarks = req.TotalMarks, RulesJson = req.RulesJson };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.TestBlueprints.Add(bp);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/exams/blueprints/{bp.Id}", bp);
    }

    public async Task<ServiceOutcome> StartOnlineAttemptAsync(Guid examId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.PortalSelfRead);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        Guid? studentId = await studentPort.FindLinkedStudentIdAsync(tenantId, session.UserId, ct);
        if (!studentId.HasValue) { return ServiceOutcome.Fail(404, "STUDENT_PROFILE_NOT_LINKED", "Not linked", "No student profile is linked to your account."); }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var exam = await db.Exams.AsNoTracking().FirstOrDefaultAsync(e => e.Id == examId, ct);
        if (exam is null) { return ServiceOutcome.Fail(404, "EXAM_NOT_FOUND", "Not found", "Exam not found."); }
        if (exam.Status is not (ExamStatus.InProgress or ExamStatus.Published)) { return ServiceOutcome.Fail(403, "EXAM_NOT_OPEN", "Not open", "Online attempts are only permitted when the exam is open."); }

        var attempt = new OnlineTestAttempt { TenantId = tenantId, ExamId = examId, StudentId = studentId.Value, Status = "InProgress", StartedAtUtc = clock.UtcNow };
        db.OnlineTestAttempts.Add(attempt);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/exams/online-attempts/{attempt.Id}", attempt);
    }

    public async Task<ServiceOutcome> SubmitOnlineAttemptAsync(Guid attemptId, SubmitOnlineAttemptRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.PortalSelfRead);
        if (err is not null || session is null) { return err!; }
        Guid? studentId = await studentPort.FindLinkedStudentIdAsync(session.ActiveTenantId!.Value, session.UserId, ct);
        if (!studentId.HasValue) { return ServiceOutcome.Fail(404, "STUDENT_PROFILE_NOT_LINKED", "Not linked", "No student profile is linked to your account."); }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var attempt = await db.OnlineTestAttempts.FirstOrDefaultAsync(a => a.Id == attemptId && a.StudentId == studentId.Value, ct);
        if (attempt is null) { return ServiceOutcome.Fail(404, "ATTEMPT_NOT_FOUND", "Not found", "Online attempt not found."); }
        if (attempt.Status != "InProgress") { return ServiceOutcome.Fail(409, "ALREADY_SUBMITTED", "Already submitted", "Attempt was already submitted."); }
        attempt.AnswersJson = req.AnswersJson;
        attempt.Status = "Submitted";
        attempt.SubmittedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(attempt);
    }

    // ─── Helpers ──────────────────────────────────────────────────────────────

    private async Task<HashSet<Guid>> GetPermittedStudentIdsAsync(Guid tenantId, Guid userId, CancellationToken ct)
    {
        var allowed = new HashSet<Guid>();
        Guid? selfStudentId = await studentPort.FindLinkedStudentIdAsync(tenantId, userId, ct);
        if (selfStudentId.HasValue) { allowed.Add(selfStudentId.Value); }
        foreach (Guid childId in await studentPort.ListLinkedChildIdsAsync(tenantId, userId, ct))
        {
            if (await studentPort.CanUserAccessStudentAspectAsync(tenantId, userId, childId, "results", ct))
            {
                allowed.Add(childId);
            }
        }
        return allowed;
    }

    private async Task<List<Guid>> RecalculateResultSummariesAsync(
        Guid tenantId, EduCare.Modules.Exam.Domain.Exam exam, Guid actorUserId, CancellationToken ct)
    {
        var bands = exam.GradingScaleId.HasValue
            ? await db.GradeBands.AsNoTracking().Where(b => b.GradingScaleId == exam.GradingScaleId.Value).ToListAsync(ct)
            : [];
        var marks = await db.ExamMarks.AsNoTracking().Where(m => m.ExamId == exam.Id).ToListAsync(ct);
        decimal totalMax = exam.Subjects.Sum(s => s.MaxMarks);

        var studentTotals = marks.GroupBy(m => m.StudentId)
            .Select(g => (StudentId: g.Key, Total: g.Sum(x => x.MarksObtained ?? 0m), AllAbsent: g.All(x => x.IsAbsent)))
            .ToList();

        var ranked = RankPercentileCalculator.Compute(studentTotals.Select(s => (s.StudentId, s.Total)).ToList())
            .ToDictionary(r => r.StudentId);

        var existing = await db.ExamResultSummaries
            .Where(s => s.ExamId == exam.Id)
            .ToDictionaryAsync(s => s.StudentId, ct);

        var now = clock.UtcNow;
        foreach (var st in studentTotals)
        {
            var grade = totalMax > 0m ? GradingEngine.Evaluate(st.Total, totalMax, bands) : new GradeResult(0m, "N/A", 0m, false);
            var rk = ranked[st.StudentId];
            if (existing.TryGetValue(st.StudentId, out var row))
            {
                row.TotalObtained = st.Total;
                row.TotalMax = totalMax;
                row.Percentage = grade.Percentage;
                row.OverallGrade = grade.GradeLetter;
                row.GradePoint = grade.GradePoint;
                row.IsPass = !st.AllAbsent && grade.IsPass;
                row.IsAbsent = st.AllAbsent;
                row.Rank = rk.Rank;
                row.Percentile = rk.Percentile;
                row.ComputedAtUtc = now;
                row.UpdatedAtUtc = now;
            }
            else
            {
                db.ExamResultSummaries.Add(new ExamResultSummary
                {
                    TenantId = tenantId,
                    ExamId = exam.Id,
                    StudentId = st.StudentId,
                    TotalObtained = st.Total,
                    TotalMax = totalMax,
                    Percentage = grade.Percentage,
                    OverallGrade = grade.GradeLetter,
                    GradePoint = grade.GradePoint,
                    IsPass = !st.AllAbsent && grade.IsPass,
                    IsAbsent = st.AllAbsent,
                    Rank = rk.Rank,
                    Percentile = rk.Percentile,
                    ComputedAtUtc = now,
                    CreatedAtUtc = now,
                    CreatedBy = actorUserId.ToString("D")
                });
            }
        }

        return studentTotals.Select(s => s.StudentId).ToList();
    }

    private static object ProjectExam(EduCare.Modules.Exam.Domain.Exam e, bool includeAnswerKeys) => new
    {
        e.Id,
        e.BranchId,
        e.AcademicSessionId,
        e.ScopeType,
        e.ScopeId,
        e.TestSeriesId,
        e.GradingScaleId,
        e.Code,
        e.Title,
        e.ExamType,
        mode = e.Mode.ToString(),
        e.AcademicSessionName,
        status = e.Status.ToString(),
        e.CreatedByUserId,
        e.ApprovedByUserId,
        e.CreatedAtUtc,
        e.ApprovedAtUtc,
        e.PublishedAtUtc,
        subjects = e.Subjects.Select(s => new
        {
            s.Id,
            s.SubjectId,
            s.SubjectName,
            s.MaxMarks,
            s.PassMarks,
            s.PositiveMarksPerCorrect,
            s.NegativeMarksPerWrong,
            s.ScheduledStartUtc,
            s.DurationMinutes,
            answerKeyJson = includeAnswerKeys ? s.AnswerKeyJson : null
        }).ToList()
    };
}
