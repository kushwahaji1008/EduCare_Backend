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

public sealed class SyllabusAppService(
    IAuthorizationPolicyContext authz,
    AcademicsDbContext db,
    IEmployeeAvailabilityPort hrService,
    IAuditEventRecorder audit,
    IClock clock)
{
    private static readonly CreateSyllabusUnitValidator UnitValidator = new();

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException?.GetType().GetProperty("SqlState")?.GetValue(ex.InnerException) as string == "23505";

    public async Task<ServiceOutcome> ListUnitsAsync(
        Guid subjectId,
        AcademicScopeType? scopeType,
        Guid? scopeId,
        CancellationToken ct)
    {
        var (_, err) = AcademicAuthHelper.CheckReadAccess(authz);
        if (err is not null) { return err; }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.SyllabusUnits.AsNoTracking().Where(u => u.SubjectId == subjectId);
        if (scopeType.HasValue) { q = q.Where(u => u.ScopeType == scopeType.Value); }
        if (scopeId.HasValue) { q = q.Where(u => u.ScopeId == scopeId.Value); }

        var units = await q.OrderBy(u => u.UnitNumber).ToListAsync(ct);
        var (total, completed, overallPct) = AcademicDomainRules.ComputeSyllabusStats(units);

        return ServiceOutcome.Ok(new
        {
            subjectId,
            scopeType,
            scopeId,
            stats = new
            {
                totalUnits = total,
                completedUnits = completed,
                pendingUnits = Math.Max(0, total - completed),
                overallPercentage = overallPct
            },
            units
        });
    }

    public async Task<ServiceOutcome> CreateUnitAsync(CreateSyllabusUnitRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage, req.BranchId);
        if (err is not null || session is null) { return err!; }
        var validation = await UnitValidator.ValidateAsync(req, ct);
        if (!validation.IsValid) { return AcademicAuthHelper.ValidationFailed(validation); }

        Guid tenantId = session.ActiveTenantId!.Value;
        var unit = new SyllabusUnit
        {
            TenantId = tenantId,
            BranchId = req.BranchId,
            AcademicSessionId = req.AcademicSessionId,
            SubjectId = req.SubjectId,
            ScopeType = req.ScopeType,
            ScopeId = req.ScopeId,
            UnitNumber = req.UnitNumber,
            UnitTitle = req.UnitTitle.Trim(),
            Description = req.Description?.Trim(),
            CompletionPercentage = 0,
            CompletedAtUtc = null,
            UpdatedByUserId = session.UserId,
            CreatedAtUtc = clock.UtcNow,
            CreatedBy = session.UserId.ToString("D")
        };

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            bool validSubject = await db.Subjects.AsNoTracking().AnyAsync(s => s.Id == req.SubjectId, ct);
            if (!validSubject) { return ServiceOutcome.Fail(404, "SUBJECT_NOT_FOUND", "Not found", "Subject not found."); }
            bool validSession = await db.AcademicSessions.AsNoTracking().AnyAsync(s => s.Id == req.AcademicSessionId, ct);
            if (!validSession) { return ServiceOutcome.Fail(404, "SESSION_NOT_FOUND", "Not found", "Academic session not found."); }

            db.SyllabusUnits.Add(unit);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_SYLLABUS_UNIT", "Duplicate unit", $"Unit #{req.UnitNumber} already exists for this subject and scope.");
        }

        await audit.RecordAsync(tenantId, req.BranchId, session.UserId, "user", "academics.syllabus.unit_created",
            "syllabus_unit", unit.Id.ToString("D"), "success", null, string.Empty, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/syllabus/{req.SubjectId}", unit);
    }

    public async Task<ServiceOutcome> UpdateUnitAsync(Guid subjectId, Guid unitId, UpdateSyllabusUnitRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckPermission(authz, PermissionCodes.AcademicsManage);
        if (err is not null || session is null) { return err!; }
        if (req.UnitNumber < 1 || string.IsNullOrWhiteSpace(req.UnitTitle))
        {
            return ServiceOutcome.Fail(400, "VALIDATION_FAILED", "Invalid unit", "Positive unit number and title are required.");
        }

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var unit = await db.SyllabusUnits.FirstOrDefaultAsync(u => u.Id == unitId && u.SubjectId == subjectId, ct);
            if (unit is null) { return ServiceOutcome.Fail(404, "SYLLABUS_UNIT_NOT_FOUND", "Not found", "Syllabus unit not found."); }
            if (!authz.HasBranchAccess(unit.BranchId))
            {
                return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot modify syllabus units in another branch.");
            }

            unit.UnitNumber = req.UnitNumber;
            unit.UnitTitle = req.UnitTitle.Trim();
            unit.Description = req.Description?.Trim();
            unit.UpdatedByUserId = session.UserId;
            unit.UpdatedAtUtc = clock.UtcNow;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ServiceOutcome.Ok(unit);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_SYLLABUS_UNIT", "Duplicate unit", "Another unit already uses that unit number.");
        }
    }

    public async Task<ServiceOutcome> UpdateProgressAsync(
        Guid subjectId, Guid unitId, UpdateSyllabusProgressRequest req, CancellationToken ct)
    {
        var (session, err) = AcademicAuthHelper.CheckReadAccess(authz);
        if (err is not null || session is null) { return err!; }
        if (!AcademicDomainRules.IsValidSyllabusProgress(req.CompletionPercentage))
        {
            return ServiceOutcome.Fail(400, "INVALID_SYLLABUS_PROGRESS", "Invalid progress", "Completion percentage must be between 0 and 100.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        bool isManager = AcademicAuthHelper.IsManager(session);
        Guid? teacherEmpId = null;
        if (!isManager && session.Roles.Contains(RoleCodes.Teacher, StringComparer.OrdinalIgnoreCase))
        {
            teacherEmpId = await hrService.FindLinkedEmployeeIdAsync(tenantId, session.UserId, ct);
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var unit = await db.SyllabusUnits.FirstOrDefaultAsync(u => u.Id == unitId && u.SubjectId == subjectId, ct);
        if (unit is null) { return ServiceOutcome.Fail(404, "SYLLABUS_UNIT_NOT_FOUND", "Not found", "Syllabus unit not found."); }

        if (isManager)
        {
            if (!authz.HasBranchAccess(unit.BranchId))
            {
                return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You cannot update syllabus units in another branch.");
            }
        }
        else if (session.Roles.Contains(RoleCodes.Teacher, StringComparer.OrdinalIgnoreCase))
        {
            // Strictly require teacher allocation to BOTH this subject AND this section/batch scope.
            bool allocated = await db.TeacherAssignments.AsNoTracking().AnyAsync(ta =>
                ta.SubjectId == subjectId
                && ((unit.ScopeType == AcademicScopeType.Section && ta.SectionId == unit.ScopeId)
                    || (unit.ScopeType == AcademicScopeType.Batch && ta.BatchId == unit.ScopeId))
                && (ta.TeacherUserId == session.UserId || (teacherEmpId.HasValue && ta.TeacherEmployeeId == teacherEmpId.Value)), ct);

            if (!allocated)
            {
                return ServiceOutcome.Fail(403, "SYLLABUS_NOT_ALLOCATED", "Access denied",
                    "Teachers may only update syllabus progress for subjects and classes/batches allocated to them.");
            }
        }
        else
        {
            return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Only academic managers or allocated teachers may update syllabus progress.");
        }

        int previous = unit.CompletionPercentage;
        unit.CompletionPercentage = req.CompletionPercentage;
        unit.CompletedAtUtc = AcademicDomainRules.ResolveSyllabusCompletedAtUtc(req.CompletionPercentage, unit.CompletedAtUtc, clock.UtcNow);
        unit.UpdatedByUserId = session.UserId;
        unit.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, unit.BranchId, session.UserId, "user", "academics.syllabus.progress_updated",
            "syllabus_unit", unit.Id.ToString("D"), "success", null, string.Empty, null,
            metadataJson: $"{{\"from\":{previous},\"to\":{req.CompletionPercentage}}}", cancellationToken: ct);
        return ServiceOutcome.Ok(unit);
    }
}
