using EduCore.BuildingBlocks.Abstractions.Ports;
using EduCore.BuildingBlocks.Abstractions.Security;
using EduCore.Modules.Academics.Contracts;
using EduCore.Modules.Academics.Persistence;
using EduCore.Modules.Attendance.Persistence;
using EduCore.Modules.Exam.Contracts;
using EduCore.Modules.Exam.Persistence;
using EduCore.Modules.Finance.Domain;
using EduCore.Modules.Finance.Persistence;
using EduCore.Modules.Hr.Contracts;
using EduCore.Modules.Hr.Persistence;
using EduCore.Modules.Learning.Contracts;
using EduCore.Modules.Learning.Persistence;
using EduCore.Modules.Notification.Contracts;
using EduCore.Modules.Platform.Contracts;
using EduCore.Modules.Students.Contracts;
using EduCore.Modules.Students.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduCore.HostComposition.Adapters;

public sealed class PlatformTenantPortAdapter(ITenantProvisioningService platformService) : IPlatformTenantPort
{
    public async Task<RegisteredTenantPortResult> ProvisionTenantAsync(
        string institutionName, string slug, int institutionType, string contactEmail,
        string primaryBranchName, string timezoneId, string currency, string planCode,
        Guid ownerUserId, CancellationToken ct = default)
    {
        var r = await platformService.ProvisionTenantAsync(
            institutionName, slug, (InstitutionType)institutionType, contactEmail,
            primaryBranchName, timezoneId, currency, planCode, ownerUserId, ct);
        return new RegisteredTenantPortResult(r.TenantId, r.Slug, r.Name, r.PrimaryBranchId, r.PrimaryBranchName, r.DefaultTimezone, r.PlanCode);
    }

    public async Task<TenantSummaryPortDto?> ResolveTenantBySlugAsync(string slug, CancellationToken ct = default)
    {
        var t = await platformService.ResolveTenantBySlugAsync(slug, ct);
        return t is null ? null : Map(t);
    }

    public async Task<IReadOnlyDictionary<Guid, TenantSummaryPortDto>> GetTenantSummariesAsync(IReadOnlyCollection<Guid> tenantIds, CancellationToken ct = default)
    {
        var dict = await platformService.GetTenantSummariesAsync(tenantIds, ct);
        return dict.ToDictionary(kv => kv.Key, kv => Map(kv.Value));
    }

    public Task<bool> BranchBelongsToTenantAsync(Guid tenantId, Guid branchId, CancellationToken ct = default)
        => platformService.BranchBelongsToTenantAsync(tenantId, branchId, ct);

    public async Task<InvitationAcceptancePortInfo?> ValidateInvitationTokenAsync(string rawToken, CancellationToken ct = default)
    {
        var inv = await platformService.ValidateInvitationTokenAsync(rawToken, ct);
        return inv is null ? null : new InvitationAcceptancePortInfo(inv.InvitationId, inv.TenantId, inv.BranchId, inv.Email, inv.RoleCode);
    }

    public Task MarkInvitationAcceptedAsync(Guid invitationId, Guid tenantId, CancellationToken ct = default)
        => platformService.MarkInvitationAcceptedAsync(invitationId, tenantId, ct);

    public Task MarkTenantEmailVerifiedAsync(Guid tenantId, CancellationToken ct = default)
        => platformService.MarkTenantEmailVerifiedAsync(tenantId, ct);

    public Task<string> AllocateAdmissionNumberAsync(Guid tenantId, CancellationToken ct = default)
        => platformService.AllocateAdmissionNumberAsync(tenantId, ct);

    private static TenantSummaryPortDto Map(TenantSummaryDto t) => new(
        t.Id, t.Slug, t.Name, (int)t.InstitutionType, (int)t.Status, t.DefaultTimezone, t.DefaultCurrency,
        [.. t.Branches.Select(b => new TenantBranchPortDto(b.Id, b.TenantId, b.Code, b.Name, b.IsPrimary, b.IsActive, b.TimezoneId))]);
}

public sealed class EmployeeAvailabilityPortAdapter(IEmployeeAvailabilityService hrService, HrDbContext hrDb) : IEmployeeAvailabilityPort
{
    public async Task<IReadOnlyList<TeacherDirectoryPortItem>> ListActiveTeachersAsync(Guid tenantId, Guid? branchId, CancellationToken ct = default)
    {
        var list = await hrService.ListActiveTeachersAsync(tenantId, branchId, ct);
        return [.. list.Select(t => new TeacherDirectoryPortItem(t.EmployeeId, t.LinkedUserId, t.EmployeeCode, t.FullName, t.Specializations))];
    }

    public Task<IReadOnlySet<Guid>> GetEmployeeIdsOnApprovedLeaveAsync(Guid tenantId, DateOnly date, CancellationToken ct = default)
        => hrService.GetEmployeeIdsOnApprovedLeaveAsync(tenantId, date, ct);

    public Task<bool> EmployeeBelongsToTenantAsync(Guid tenantId, Guid employeeId, CancellationToken ct = default)
        => hrService.EmployeeBelongsToTenantAsync(tenantId, employeeId, ct);

    public async Task<Guid?> FindLinkedEmployeeIdAsync(Guid tenantId, Guid userId, CancellationToken ct = default)
    {
        await using var tx = await hrDb.Database.BeginTransactionAsync(ct);
        return await hrDb.Employees.AsNoTracking()
            .Where(e => e.TenantId == tenantId && e.LinkedUserId == userId)
            .Select(e => (Guid?)e.Id)
            .FirstOrDefaultAsync(ct);
    }
}

public sealed class TeacherAssignmentPortAdapter(ITeacherAssignmentChecker checker) : ITeacherAssignmentPort
{
    public Task<bool> IsTeacherAssignedToGroupAsync(Guid tenantId, Guid teacherEmployeeId, Guid? sectionId, Guid? batchId, Guid? subjectId, CancellationToken ct = default)
        => checker.IsTeacherAssignedToGroupAsync(tenantId, teacherEmployeeId, sectionId, batchId, subjectId, ct);

    public Task<bool> IsUserAssignedAsTeacherAsync(Guid tenantId, Guid userId, Guid? sectionId, Guid? batchId, CancellationToken ct = default)
        => checker.IsUserAssignedAsTeacherAsync(tenantId, userId, sectionId, batchId, ct);
}

public sealed class StudentEnrollmentPortAdapter(
    IStudentEnrollmentService enrollmentService,
    IGuardianAccessChecker guardianChecker,
    StudentsDbContext studentsDb) : IStudentEnrollmentPort
{
    public async Task<EnrolledStudentPortResult> EnrollFromAdmissionAsync(EnrollApplicantPortRequest request, CancellationToken ct = default)
    {
        var res = await enrollmentService.EnrollFromAdmissionAsync(new EnrollApprovedApplicantRequest(
            request.TenantId, request.BranchId, request.AdmissionId, request.AdmissionNumber, request.FirstName, request.LastName,
            request.DateOfBirth, request.Gender, request.StudentEmail, request.StudentPhone, request.AcademicSessionName,
            request.ClassName, request.SectionName, request.CourseName, request.BatchName, request.PrimaryGuardianName,
            (GuardianRelationshipType)request.PrimaryGuardianRelationship, request.PrimaryGuardianPhone,
            request.PrimaryGuardianEmail, request.PrimaryGuardianLinkedUserId, request.ActorUserId), ct);
        return new EnrolledStudentPortResult(res.StudentId, res.AdmissionNumber, res.GuardianId, res.EnrollmentId);
    }

    public Task<bool> CanUserAccessStudentAsync(Guid tenantId, Guid userId, Guid studentId, CancellationToken ct = default)
        => guardianChecker.CanUserAccessStudentAsync(tenantId, userId, studentId, ct);

    public async Task<bool> CanUserAccessStudentAspectAsync(Guid tenantId, Guid userId, Guid studentId, string aspect, CancellationToken ct = default)
    {
        await using var tx = await studentsDb.Database.BeginTransactionAsync(ct);
        var link = await studentsDb.StudentGuardians.AsNoTracking()
            .Include(g => g.Guardian)
            .FirstOrDefaultAsync(g => g.TenantId == tenantId && g.StudentId == studentId && g.IsActive && g.Guardian != null && g.Guardian.LinkedUserId == userId, ct);
        if (link is null)
        {
            return false;
        }

        return aspect.ToLowerInvariant() switch
        {
            "attendance" => link.CanViewAttendance,
            "fees" => link.CanViewFees,
            "results" => link.CanViewResults,
            _ => true
        };
    }

    public async Task<Guid?> FindLinkedStudentIdAsync(Guid tenantId, Guid userId, CancellationToken ct = default)
    {
        await using var tx = await studentsDb.Database.BeginTransactionAsync(ct);
        return await studentsDb.Students.AsNoTracking()
            .Where(s => s.TenantId == tenantId && s.LinkedUserId == userId)
            .Select(s => (Guid?)s.Id)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<Guid>> ListLinkedChildIdsAsync(Guid tenantId, Guid userId, CancellationToken ct = default)
    {
        await using var tx = await studentsDb.Database.BeginTransactionAsync(ct);
        return await studentsDb.StudentGuardians.AsNoTracking()
            .Where(g => g.TenantId == tenantId && g.IsActive && g.Guardian != null && g.Guardian.LinkedUserId == userId)
            .Select(g => g.StudentId)
            .Distinct()
            .ToListAsync(ct);
    }
}

public sealed class PortalDataPortAdapter(
    StudentsDbContext studentsDb,
    AttendanceDbContext attendanceDb,
    FinanceDbContext financeDb,
    ExamDbContext examDb,
    LearningDbContext learningDb,
    HrDbContext hrDb,
    AcademicsDbContext academicsDb,
    IAuditEventRecorder audit) : IPortalDataPort
{
    public async Task<PortalReadOutcome> GetParentChildSummaryAsync(
        Guid tenantId, Guid? activeBranchId, Guid userId, Guid studentId, string correlationId, CancellationToken ct = default)
    {
        await using var stx = await studentsDb.Database.BeginTransactionAsync(ct);
        var link = await studentsDb.StudentGuardians.AsNoTracking()
            .Include(g => g.Guardian)
            .Include(g => g.Student!).ThenInclude(s => s.Enrollments)
            .FirstOrDefaultAsync(g => g.StudentId == studentId && g.IsActive && g.Guardian != null && g.Guardian.LinkedUserId == userId, ct);

        if (link is null || link.Student is null)
        {
            await audit.RecordAsync(tenantId, activeBranchId, userId, "user", "portal.parent_child_access_denied",
                "student", studentId.ToString("D"), "denied", "Unlinked or inactive guardian relationship", correlationId, null, cancellationToken: ct);
            return new PortalReadOutcome(403, "CHILD_ACCESS_DENIED", "Access denied",
                "You may only view linked children permitted by an active guardian relationship.", null);
        }

        object? attendanceSummary = null;
        if (link.CanViewAttendance)
        {
            await using var atx = await attendanceDb.Database.BeginTransactionAsync(ct);
            int total = await attendanceDb.StudentAttendances.AsNoTracking().CountAsync(r => r.StudentId == studentId, ct);
            attendanceSummary = new { totalSessionsRecorded = total };
        }

        object? invoices = null;
        if (link.CanViewFees)
        {
            await using var ftx = await financeDb.Database.BeginTransactionAsync(ct);
            var list = await financeDb.FeeInvoices.AsNoTracking()
                .Include(i => i.Items).Include(i => i.Allocations).Include(i => i.Concessions)
                .Where(i => i.StudentId == studentId)
                .OrderByDescending(i => i.CreatedAtUtc).Take(20).ToListAsync(ct);
            invoices = list.Select(inv => new { inv.Id, inv.InvoiceNumber, inv.Currency, inv.DueDate, balance = InvoiceBalanceCalculator.Derive(inv) }).ToList();
        }

        object? publishedResults = null;
        if (link.CanViewResults)
        {
            await using var ltx = await examDb.Database.BeginTransactionAsync(ct);
            publishedResults = await (
                from m in examDb.ExamMarks.AsNoTracking()
                join e in examDb.Exams.AsNoTracking() on m.ExamId equals e.Id
                where m.StudentId == studentId && e.Status == ExamStatus.Published
                select new { e.Code, e.Title, m.MarksObtained, m.IsAbsent }
            ).ToListAsync(ct);
        }

        return new PortalReadOutcome(200, null, null, null, new
        {
            student = new { link.Student.Id, link.Student.AdmissionNumber, link.Student.FirstName, link.Student.LastName, link.Student.Enrollments },
            permissions = new { link.CanViewAttendance, link.CanViewFees, link.CanViewResults },
            attendance = attendanceSummary,
            invoices,
            publishedResults
        });
    }

    public async Task<PortalReadOutcome> GetStudentSelfPortalAsync(Guid userId, object noticesPayload, CancellationToken ct = default)
    {
        await using var stx = await studentsDb.Database.BeginTransactionAsync(ct);
        var student = await studentsDb.Students.AsNoTracking()
            .Include(s => s.Enrollments)
            .FirstOrDefaultAsync(s => s.LinkedUserId == userId, ct);
        if (student is null)
        {
            return new PortalReadOutcome(404, "STUDENT_PROFILE_NOT_LINKED", "Not linked",
                "No student profile is linked to your account in this institution.", null);
        }

        await using var ftx = await financeDb.Database.BeginTransactionAsync(ct);
        var invList = await financeDb.FeeInvoices.AsNoTracking()
            .Include(i => i.Items).Include(i => i.Allocations).Include(i => i.Concessions)
            .Where(i => i.StudentId == student.Id).OrderByDescending(i => i.CreatedAtUtc).Take(20).ToListAsync(ct);

        await using var etx = await examDb.Database.BeginTransactionAsync(ct);
        var results = await (
            from m in examDb.ExamMarks.AsNoTracking()
            join e in examDb.Exams.AsNoTracking() on m.ExamId equals e.Id
            where m.StudentId == student.Id && e.Status == ExamStatus.Published
            select new { e.Code, e.Title, m.MarksObtained, m.IsAbsent }
        ).ToListAsync(ct);

        await using var ltx = await learningDb.Database.BeginTransactionAsync(ct);
        var assignments = await learningDb.Assignments.AsNoTracking().OrderByDescending(a => a.DueAtUtc).Take(10)
            .Select(a => new { a.Id, a.Title, a.DueAtUtc, a.MaxMarks }).ToListAsync(ct);

        return new PortalReadOutcome(200, null, null, null, new
        {
            student = new { student.Id, student.AdmissionNumber, student.FirstName, student.LastName, student.Enrollments },
            invoices = invList.Select(inv => new { inv.Id, inv.InvoiceNumber, inv.Currency, inv.DueDate, balance = InvoiceBalanceCalculator.Derive(inv) }),
            publishedResults = results,
            assignments,
            notices = noticesPayload
        });
    }

    public async Task<PortalReadOutcome> GetTeacherSelfPortalAsync(Guid userId, CancellationToken ct = default)
    {
        await using var htx = await hrDb.Database.BeginTransactionAsync(ct);
        var employee = await hrDb.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.LinkedUserId == userId, ct);
        if (employee is null)
        {
            return new PortalReadOutcome(404, "TEACHER_PROFILE_NOT_LINKED", "Not linked",
                "No employee/teacher profile is linked to your account in this institution.", null);
        }

        await using var atx = await academicsDb.Database.BeginTransactionAsync(ct);
        var assignments = await academicsDb.TeacherAssignments.AsNoTracking()
            .Where(a => a.TeacherEmployeeId == employee.Id).ToListAsync(ct);
        var schedule = await academicsDb.TimetableEntries.AsNoTracking()
            .Where(t => t.TeacherEmployeeId == employee.Id && t.Status == "Published")
            .OrderBy(t => t.DayOfWeek).ThenBy(t => t.StartTime).Take(50).ToListAsync(ct);

        await using var etx = await examDb.Database.BeginTransactionAsync(ct);
        var exams = await examDb.Exams.AsNoTracking()
            .Where(e => e.CreatedByUserId == userId || e.Status == ExamStatus.Published)
            .OrderByDescending(e => e.CreatedAtUtc).Take(20)
            .Select(e => new { e.Id, e.Code, e.Title, e.Status }).ToListAsync(ct);

        await using var ltx = await learningDb.Database.BeginTransactionAsync(ct);
        var openDoubts = await learningDb.DoubtTickets.AsNoTracking()
            .Where(d => d.Status == DoubtStatus.Open)
            .OrderBy(d => d.CreatedAtUtc).Take(20).ToListAsync(ct);

        return new PortalReadOutcome(200, null, null, null, new
        {
            teacher = new { employee.Id, employee.EmployeeCode, employee.FullName, employee.IsTeacher },
            assignments,
            schedule,
            exams,
            openDoubts
        });
    }
}
