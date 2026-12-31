using EduCare.BuildingBlocks.Abstractions.MultiTenancy;
using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.Modules.Academics.Contracts;
using EduCare.Modules.Academics.Domain;
using EduCare.Modules.Academics.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Academics.Services;

public sealed class AcademicsIntegrationService(
    AcademicsDbContext db,
    ScopedTenantContext tenantContext) : ITeacherAssignmentChecker, IAcademicStructureLookup
{
    public async Task<bool> IsTeacherAssignedToGroupAsync(
        Guid tenantId, Guid teacherEmployeeId, Guid? sectionId, Guid? batchId, Guid? subjectId, CancellationToken ct = default)
    {
        tenantContext.SetVerifiedTenant(tenantId);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return await db.TeacherAssignments.AsNoTracking().AnyAsync(ta =>
            ta.TenantId == tenantId
            && ta.TeacherEmployeeId == teacherEmployeeId
            && (sectionId == null || ta.SectionId == sectionId)
            && (batchId == null || ta.BatchId == batchId)
            && (subjectId == null || ta.SubjectId == subjectId), ct);
    }

    public async Task<bool> IsUserAssignedAsTeacherAsync(
        Guid tenantId, Guid userId, Guid? sectionId, Guid? batchId, CancellationToken ct = default)
    {
        tenantContext.SetVerifiedTenant(tenantId);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return await db.TeacherAssignments.AsNoTracking().AnyAsync(ta =>
            ta.TenantId == tenantId
            && ta.TeacherUserId == userId
            && (sectionId == null || ta.SectionId == sectionId)
            && (batchId == null || ta.BatchId == batchId), ct);
    }

    public async Task<bool> IsTeacherEligibleForSubjectAsync(
        Guid tenantId, Guid teacherEmployeeId, Guid? sectionId, Guid? batchId, Guid subjectId, CancellationToken ct = default)
    {
        tenantContext.SetVerifiedTenant(tenantId);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return await db.TeacherAssignments.AsNoTracking().AnyAsync(ta =>
            ta.TenantId == tenantId
            && ta.TeacherEmployeeId == teacherEmployeeId
            && ta.SubjectId == subjectId
            && (sectionId == null || ta.SectionId == sectionId)
            && (batchId == null || ta.BatchId == batchId), ct);
    }

    public async Task<IReadOnlyList<TeacherAllocationDescriptor>> GetAllocatedTeachersAsync(
        Guid tenantId, Guid? sectionId, Guid? batchId, Guid? subjectId, CancellationToken ct = default)
    {
        tenantContext.SetVerifiedTenant(tenantId);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return await db.TeacherAssignments.AsNoTracking()
            .Where(ta => ta.TenantId == tenantId
                && (sectionId == null || ta.SectionId == sectionId)
                && (batchId == null || ta.BatchId == batchId)
                && (subjectId == null || ta.SubjectId == subjectId))
            .Select(ta => new TeacherAllocationDescriptor(
                ta.Id, ta.TeacherEmployeeId, ta.TeacherUserId, ta.BranchId, ta.AcademicSessionId,
                ta.SectionId, ta.BatchId, ta.SubjectId, ta.WeeklyPeriods, ta.IsClassTeacher))
            .ToListAsync(ct);
    }

    public async Task<bool> IsTeacherAvailableAtAsync(
        Guid tenantId, Guid teacherEmployeeId, DateOnly date, TimeOnly startTime, TimeOnly endTime, CancellationToken ct = default)
    {
        tenantContext.SetVerifiedTenant(tenantId);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var published = await db.TimetableEntries.AsNoTracking()
            .Where(e => e.TenantId == tenantId && e.TeacherEmployeeId == teacherEmployeeId && e.Status == "Published")
            .ToListAsync(ct);

        var subs = await db.SubstituteAssignments.AsNoTracking()
            .Where(s => s.TenantId == tenantId
                && s.SubstitutionDate == date
                && s.SubstituteTeacherEmployeeId == teacherEmployeeId
                && s.Status == SubstituteAssignmentStatus.Assigned)
            .ToListAsync(ct);

        var probe = new TimetableEntry
        {
            Id = Guid.Empty,
            TenantId = tenantId,
            TeacherEmployeeId = teacherEmployeeId,
            IsOneTime = true,
            SpecificDate = date,
            StartTime = startTime,
            EndTime = endTime
        };

        return DetailedConflictDetector.FindConflicts(probe, published, subs).Count == 0;
    }

    public async Task<bool> IsValidSessionAsync(Guid tenantId, Guid sessionId, CancellationToken ct = default)
    {
        tenantContext.SetVerifiedTenant(tenantId);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return await db.AcademicSessions.AsNoTracking()
            .AnyAsync(s => s.TenantId == tenantId && s.Id == sessionId && s.IsActive && s.Status != AcademicSessionStatus.Closed, ct);
    }

    public async Task<AcademicScopeDescriptor?> GetScopeDescriptorAsync(
        Guid tenantId, AcademicScopeType scopeType, Guid scopeId, CancellationToken ct = default)
    {
        tenantContext.SetVerifiedTenant(tenantId);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        if (scopeType == AcademicScopeType.Section)
        {
            var sec = await db.Sections.AsNoTracking().Include(s => s.Class)
                .FirstOrDefaultAsync(s => s.TenantId == tenantId && s.Id == scopeId, ct);
            if (sec?.Class is null) { return null; }
            return new AcademicScopeDescriptor(
                AcademicScopeType.Section, sec.Id, tenantId, sec.Class.BranchId, sec.Class.AcademicSessionId,
                sec.Class.Name, sec.Name, sec.Capacity, sec.IsActive && sec.Class.IsActive);
        }

        var batch = await db.Batches.AsNoTracking().Include(b => b.Course)
            .FirstOrDefaultAsync(b => b.TenantId == tenantId && b.Id == scopeId, ct);
        if (batch?.Course is null) { return null; }
        return new AcademicScopeDescriptor(
            AcademicScopeType.Batch, batch.Id, tenantId, batch.Course.BranchId, batch.Course.AcademicSessionId,
            batch.Course.Name, batch.Name, batch.Capacity, batch.IsActive && batch.Course.IsActive);
    }

    public async Task<bool> ValidateEnrollmentContextAsync(
        Guid tenantId, Guid branchId, Guid? sessionId, Guid? sectionId, Guid? batchId, CancellationToken ct = default)
    {
        tenantContext.SetVerifiedTenant(tenantId);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        if (sessionId.HasValue && !await db.AcademicSessions.AsNoTracking().AnyAsync(s => s.TenantId == tenantId && s.Id == sessionId.Value, ct))
        {
            return false;
        }

        if (sectionId.HasValue)
        {
            bool validSection = await db.Sections.AsNoTracking().Include(s => s.Class)
                .AnyAsync(s => s.TenantId == tenantId && s.Id == sectionId.Value && s.IsActive
                    && s.Class != null && s.Class.BranchId == branchId
                    && (!sessionId.HasValue || s.Class.AcademicSessionId == sessionId.Value), ct);
            if (!validSection) { return false; }
        }

        if (batchId.HasValue)
        {
            bool validBatch = await db.Batches.AsNoTracking().Include(b => b.Course)
                .AnyAsync(b => b.TenantId == tenantId && b.Id == batchId.Value && b.IsActive
                    && b.Course != null && b.Course.BranchId == branchId
                    && (!sessionId.HasValue || b.Course.AcademicSessionId == sessionId.Value), ct);
            if (!validBatch) { return false; }
        }

        return true;
    }

    public async Task<(bool Reserved, string? ErrorCode, string? Message)> TryReserveBatchSeatAsync(
        Guid tenantId, Guid batchId, CancellationToken ct = default)
    {
        tenantContext.SetVerifiedTenant(tenantId);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        int updated = await db.Batches
            .Where(b => b.TenantId == tenantId && b.Id == batchId && b.IsActive && b.EnrolledCount < b.Capacity)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.EnrolledCount, b => b.EnrolledCount + 1), ct);

        if (updated == 1)
        {
            await tx.CommitAsync(ct);
            return (true, null, null);
        }

        var exists = await db.Batches.AsNoTracking().FirstOrDefaultAsync(b => b.TenantId == tenantId && b.Id == batchId, ct);
        if (exists is null)
        {
            return (false, "BATCH_NOT_FOUND", "Batch not found in this tenant.");
        }

        if (!exists.IsActive)
        {
            return (false, "BATCH_INACTIVE", "Batch is inactive and cannot accept new enrollments.");
        }

        return (false, "BATCH_CAPACITY_EXCEEDED", $"Batch '{exists.Name}' is full ({exists.EnrolledCount}/{exists.Capacity}).");
    }

    public async Task ReleaseBatchSeatAsync(Guid tenantId, Guid batchId, CancellationToken ct = default)
    {
        tenantContext.SetVerifiedTenant(tenantId);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        await db.Batches
            .Where(b => b.TenantId == tenantId && b.Id == batchId && b.EnrolledCount > 0)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.EnrolledCount, b => b.EnrolledCount - 1), ct);

        await tx.CommitAsync(ct);
    }
}
