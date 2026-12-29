using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.BuildingBlocks.Infrastructure.Context;
using EduCore.Modules.Students.Contracts;
using EduCore.Modules.Students.Domain;
using EduCore.Modules.Students.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Modules.Students.Services;

public sealed class StudentEnrollmentService(
    StudentsDbContext db,
    ScopedTenantContext tenantContext,
    IClock clock) : IStudentEnrollmentService, IGuardianAccessChecker
{
    public async Task<EnrolledStudentResult> EnrollFromAdmissionAsync(
        EnrollApprovedApplicantRequest request,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = clock.UtcNow;
        tenantContext.SetVerifiedTenant(request.TenantId, request.BranchId);

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        var student = new Student
        {
            TenantId = request.TenantId,
            BranchId = request.BranchId,
            AdmissionId = request.AdmissionId,
            AdmissionNumber = request.AdmissionNumber,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Email = request.StudentEmail?.Trim().ToLowerInvariant(),
            Phone = request.StudentPhone?.Trim(),
            Status = StudentStatus.Active,
            EnrolledAtUtc = now,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.Students.Add(student);

        db.StudentProfiles.Add(new StudentProfile
        {
            TenantId = request.TenantId,
            StudentId = student.Id,
            DateOfBirth = request.DateOfBirth,
            Gender = request.Gender,
            EmergencyContactName = request.PrimaryGuardianName.Trim(),
            EmergencyContactPhone = request.PrimaryGuardianPhone.Trim(),
            UpdatedAtUtc = now
        });

        var guardian = await db.Guardians
            .FirstOrDefaultAsync(g => g.TenantId == request.TenantId && g.Phone == request.PrimaryGuardianPhone.Trim(), cancellationToken);

        if (guardian is null)
        {
            guardian = new Guardian
            {
                TenantId = request.TenantId,
                LinkedUserId = request.PrimaryGuardianLinkedUserId,
                FullName = request.PrimaryGuardianName.Trim(),
                Phone = request.PrimaryGuardianPhone.Trim(),
                Email = request.PrimaryGuardianEmail?.Trim().ToLowerInvariant(),
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            db.Guardians.Add(guardian);
        }

        db.StudentGuardians.Add(new StudentGuardian
        {
            TenantId = request.TenantId,
            StudentId = student.Id,
            GuardianId = guardian.Id,
            RelationshipType = request.PrimaryGuardianRelationship,
            IsPrimary = true,
            IsActive = true,
            CanViewAttendance = true,
            CanViewFees = true,
            CanViewResults = true,
            CanReceiveNotifications = true,
            IsAuthorizedPickup = true,
            LinkedAtUtc = now
        });

        var enrollment = new Enrollment
        {
            TenantId = request.TenantId,
            BranchId = request.BranchId,
            StudentId = student.Id,
            AcademicSessionName = request.AcademicSessionName.Trim(),
            ClassName = request.ClassName?.Trim(),
            SectionName = request.SectionName?.Trim(),
            CourseName = request.CourseName?.Trim(),
            BatchName = request.BatchName?.Trim(),
            IsCurrent = true,
            StartDateUtc = now
        };
        db.Enrollments.Add(enrollment);

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return new EnrolledStudentResult(student.Id, student.AdmissionNumber, guardian.Id, enrollment.Id);
    }

    /// <summary>
    /// Enforces ACC-003 / SEC-CHILD-001: a guardian user can access ONLY students linked
    /// via an active student_guardians row within the active tenant boundary.
    /// </summary>
    public async Task<bool> CanUserAccessStudentAsync(
        Guid tenantId,
        Guid userId,
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        tenantContext.SetVerifiedTenant(tenantId);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        return await db.StudentGuardians
            .AsNoTracking()
            .AnyAsync(sg =>
                sg.TenantId == tenantId
                && sg.StudentId == studentId
                && sg.IsActive
                && sg.Guardian != null
                && sg.Guardian.LinkedUserId == userId,
                cancellationToken);
    }
}
