using EduCare.BuildingBlocks.Abstractions.Ports;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.Modules.Academics.Contracts;
using EduCare.Modules.Academics.Persistence;
using EduCare.Modules.Attendance.Persistence;
using EduCare.Modules.Communications.Domain;
using EduCare.Modules.Communications.Persistence;
using EduCare.Modules.Exam.Contracts;
using EduCare.Modules.Exam.Persistence;
using EduCare.Modules.Finance.Domain;
using EduCare.Modules.Finance.Persistence;
using EduCare.Modules.Hr.Contracts;
using EduCare.Modules.Hr.Persistence;
using EduCare.Modules.Identity.Persistence;
using EduCare.Modules.Learning.Contracts;
using EduCare.Modules.Learning.Persistence;
using EduCare.Modules.Notification.Contracts;
using EduCare.Modules.Platform.Contracts;
using EduCare.Modules.Students.Contracts;
using EduCare.Modules.Students.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduCare.HostComposition.Adapters;

public sealed class PlatformTenantPortAdapter(ITenantProvisioningService platformService) : IPlatformTenantPort
{
    public async Task<RegisteredTenantPortResult> ProvisionTenantAsync(
        string institutionName, string slug, int institutionType, string contactEmail,
        string primaryBranchName, string timezoneId, string currency, string planCode,
        Guid ownerUserId, int? trialDaysOverride = null, bool activateImmediately = false, CancellationToken ct = default)
    {
        var r = await platformService.ProvisionTenantAsync(
            institutionName, slug, (InstitutionType)institutionType, contactEmail,
            primaryBranchName, timezoneId, currency, planCode, ownerUserId, trialDaysOverride, activateImmediately, ct);
        return new RegisteredTenantPortResult(r.TenantId, r.Slug, r.Name, r.PrimaryBranchId, r.PrimaryBranchName, r.DefaultTimezone, r.PlanCode, r.TrialEndsAtUtc);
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

public sealed class EmployeeDirectoryPortAdapter(HrDbContext hrDb) : IEmployeeDirectoryPort
{
    public async Task<IReadOnlyList<EmployeeDirectoryPortDto>> ListActiveEmployeesAsync(
        Guid tenantId, Guid? branchId, bool teachersOnly = false, CancellationToken ct = default)
    {
        await using var tx = await hrDb.Database.BeginTransactionAsync(ct);
        var q = hrDb.Employees.AsNoTracking()
            .Include(e => e.Department)
            .Include(e => e.Designation)
            .Where(e => e.TenantId == tenantId && e.Status != EmployeeStatus.Separated);
        if (branchId.HasValue) { q = q.Where(e => e.BranchId == branchId.Value); }
        if (teachersOnly) { q = q.Where(e => e.IsTeacher); }

        var list = await q.OrderBy(e => e.FullName).ToListAsync(ct);
        return list.Select(e => new EmployeeDirectoryPortDto(
            e.Id, e.LinkedUserId, e.BranchId, e.EmployeeCode, e.FullName, e.Email,
            e.IsTeacher, e.Status.ToString(), e.Department?.Name, e.Designation?.Name, null, null)).ToList();
    }

    public async Task<EmployeeDirectoryPortDto?> GetEmployeeByIdAsync(Guid tenantId, Guid employeeId, CancellationToken ct = default)
    {
        await using var tx = await hrDb.Database.BeginTransactionAsync(ct);
        var e = await hrDb.Employees.AsNoTracking()
            .Include(x => x.Department)
            .Include(x => x.Designation)
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == employeeId, ct);
        if (e is null) { return null; }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var activeShift = await (
            from a in hrDb.EmployeeShiftAssignments.AsNoTracking()
            join s in hrDb.EmployeeShifts.AsNoTracking() on a.ShiftId equals s.Id
            where a.TenantId == tenantId && a.EmployeeId == employeeId && a.EffectiveFrom <= today && (a.EffectiveTo == null || a.EffectiveTo >= today)
            orderby a.EffectiveFrom descending
            select new { s.Id, s.Name }
        ).FirstOrDefaultAsync(ct);

        return new EmployeeDirectoryPortDto(
            e.Id, e.LinkedUserId, e.BranchId, e.EmployeeCode, e.FullName, e.Email,
            e.IsTeacher, e.Status.ToString(), e.Department?.Name, e.Designation?.Name,
            activeShift?.Id, activeShift?.Name);
    }
}

public sealed class ApprovedLeavePortAdapter(HrDbContext hrDb) : IApprovedLeavePort
{
    public async Task<IReadOnlyList<ApprovedLeavePortDto>> ListApprovedLeavesAsync(
        Guid tenantId, DateOnly fromDate, DateOnly toDate, Guid? employeeId = null, CancellationToken ct = default)
    {
        await using var tx = await hrDb.Database.BeginTransactionAsync(ct);
        var q = hrDb.EmployeeLeaves.AsNoTracking()
            .Include(l => l.LeaveType)
            .Where(l => l.TenantId == tenantId && l.Status == LeaveStatus.Approved
                && l.StartDate <= toDate && l.EndDate >= fromDate);
        if (employeeId.HasValue) { q = q.Where(l => l.EmployeeId == employeeId.Value); }

        return await q.OrderBy(l => l.StartDate)
            .Select(l => new ApprovedLeavePortDto(
                l.Id, l.EmployeeId, l.LeaveTypeId, l.LeaveType != null ? l.LeaveType.Code : string.Empty,
                l.StartDate, l.EndDate, l.TotalDays, l.IsHalfDay))
            .ToListAsync(ct);
    }

    public async Task<bool> IsEmployeeOnApprovedLeaveAsync(Guid tenantId, Guid employeeId, DateOnly date, CancellationToken ct = default)
    {
        await using var tx = await hrDb.Database.BeginTransactionAsync(ct);
        return await hrDb.EmployeeLeaves.AsNoTracking().AnyAsync(
            l => l.TenantId == tenantId && l.EmployeeId == employeeId && l.Status == LeaveStatus.Approved
                && l.StartDate <= date && l.EndDate >= date, ct);
    }
}

public sealed class EmployeeAttendanceSummaryPortAdapter(
    AttendanceDbContext attendanceDb,
    IApprovedLeavePort approvedLeavePort) : IEmployeeAttendanceSummaryPort
{
    public async Task<EmployeeAttendanceSummaryPortDto> GetMonthlySummaryAsync(
        Guid tenantId, Guid employeeId, int year, int month, CancellationToken ct = default)
    {
        int totalDays = DateTime.DaysInMonth(year, month);
        var fromDate = new DateOnly(year, month, 1);
        var toDate = new DateOnly(year, month, totalDays);

        await using var tx = await attendanceDb.Database.BeginTransactionAsync(ct);
        var rows = await attendanceDb.EmployeeAttendances.AsNoTracking()
            .Where(a => a.TenantId == tenantId && a.EmployeeId == employeeId && a.WorkDate >= fromDate && a.WorkDate <= toDate)
            .ToListAsync(ct);

        decimal present = rows.Count(r => r.Status is EduCare.Modules.Attendance.Contracts.AttendanceStatus.Present or EduCare.Modules.Attendance.Contracts.AttendanceStatus.Late);
        decimal absentDays = rows.Count(r => r.Status == EduCare.Modules.Attendance.Contracts.AttendanceStatus.Absent);
        decimal halfDays = rows.Count(r => r.Status == EduCare.Modules.Attendance.Contracts.AttendanceStatus.HalfDay) * 0.5m;

        var approvedLeaves = await approvedLeavePort.ListApprovedLeavesAsync(tenantId, fromDate, toDate, employeeId, ct);
        decimal paidLeaveDays = approvedLeaves.Where(l => !string.Equals(l.LeaveTypeCode, "LWP", StringComparison.OrdinalIgnoreCase)).Sum(l => l.TotalDays);
        decimal unpaidLeaveDays = approvedLeaves.Where(l => string.Equals(l.LeaveTypeCode, "LWP", StringComparison.OrdinalIgnoreCase)).Sum(l => l.TotalDays);
        decimal lopDays = Math.Min(totalDays, unpaidLeaveDays + absentDays + halfDays);
        decimal payableDays = Math.Max(0m, totalDays - lopDays);

        return new EmployeeAttendanceSummaryPortDto(
            employeeId, totalDays, present + halfDays, paidLeaveDays, unpaidLeaveDays, lopDays, 0m, payableDays);
    }
}

public sealed class EmployeeBankExportPortAdapter(
    HrDbContext hrDb,
    EduCare.BuildingBlocks.Application.Security.ISecretProtector protector) : IEmployeeBankExportPort
{
    public async Task<IReadOnlyDictionary<Guid, EmployeeBankExportPortDto>> GetBankDetailsForEmployeesAsync(
        Guid tenantId, IReadOnlyCollection<Guid> employeeIds, bool includeDecryptedNumbers, CancellationToken ct = default)
    {
        if (employeeIds.Count == 0) { return new Dictionary<Guid, EmployeeBankExportPortDto>(); }
        await using var tx = await hrDb.Database.BeginTransactionAsync(ct);
        var emps = await hrDb.Employees.AsNoTracking()
            .Include(e => e.Compensation)
            .Where(e => e.TenantId == tenantId && employeeIds.Contains(e.Id))
            .ToListAsync(ct);

        return emps.ToDictionary(e => e.Id, e =>
        {
            var c = e.Compensation;
            string? acct = includeDecryptedNumbers && c?.EncryptedBankAccountNumber is not null ? protector.Unprotect(c.EncryptedBankAccountNumber) : null;
            string? ifsc = includeDecryptedNumbers && c?.EncryptedIfscCode is not null ? protector.Unprotect(c.EncryptedIfscCode) : null;
            return new EmployeeBankExportPortDto(e.Id, e.EmployeeCode, e.FullName, c?.BankName, c?.AccountHolderName, acct, c?.BankAccountLast4, ifsc);
        });
    }
}

public sealed class TeacherAssignmentPortAdapter(ITeacherAssignmentChecker checker) : ITeacherAssignmentPort
{
    public Task<bool> IsTeacherAssignedToGroupAsync(Guid tenantId, Guid teacherEmployeeId, Guid? sectionId, Guid? batchId, Guid? subjectId, CancellationToken ct = default)
        => checker.IsTeacherAssignedToGroupAsync(tenantId, teacherEmployeeId, sectionId, batchId, subjectId, ct);

    public Task<bool> IsUserAssignedAsTeacherAsync(Guid tenantId, Guid userId, Guid? sectionId, Guid? batchId, CancellationToken ct = default)
        => checker.IsUserAssignedAsTeacherAsync(tenantId, userId, sectionId, batchId, ct);
}

public sealed class TeacherAllocationPortAdapter(ITeacherAssignmentChecker checker) : ITeacherAllocationPort
{
    public Task<bool> IsTeacherAllocatedAsync(Guid tenantId, Guid teacherEmployeeId, Guid? sectionId, Guid? batchId, Guid? subjectId, CancellationToken ct = default)
        => checker.IsTeacherAssignedToGroupAsync(tenantId, teacherEmployeeId, sectionId, batchId, subjectId, ct);

    public Task<bool> IsTeacherEligibleForSubjectAsync(Guid tenantId, Guid teacherEmployeeId, Guid? sectionId, Guid? batchId, Guid subjectId, CancellationToken ct = default)
        => checker.IsTeacherEligibleForSubjectAsync(tenantId, teacherEmployeeId, sectionId, batchId, subjectId, ct);

    public async Task<IReadOnlyList<TeacherAllocationPortDto>> GetAllocatedTeachersAsync(Guid tenantId, Guid? sectionId, Guid? batchId, Guid? subjectId, CancellationToken ct = default)
    {
        var list = await checker.GetAllocatedTeachersAsync(tenantId, sectionId, batchId, subjectId, ct);
        return [.. list.Select(a => new TeacherAllocationPortDto(
            a.AllocationId, a.TeacherEmployeeId, a.TeacherUserId, a.BranchId, a.AcademicSessionId,
            a.SectionId, a.BatchId, a.SubjectId, a.WeeklyPeriods, a.IsClassTeacher))];
    }

    public Task<bool> IsTeacherAvailableAtAsync(Guid tenantId, Guid teacherEmployeeId, DateOnly date, TimeOnly startTime, TimeOnly endTime, CancellationToken ct = default)
        => checker.IsTeacherAvailableAtAsync(tenantId, teacherEmployeeId, date, startTime, endTime, ct);
}

public sealed class AcademicStructurePortAdapter(IAcademicStructureLookup lookup) : IAcademicStructurePort
{
    public Task<bool> IsValidSessionAsync(Guid tenantId, Guid sessionId, CancellationToken ct = default)
        => lookup.IsValidSessionAsync(tenantId, sessionId, ct);

    public async Task<AcademicScopePortDto?> GetScopeDescriptorAsync(Guid tenantId, string scopeType, Guid scopeId, CancellationToken ct = default)
    {
        if (!Enum.TryParse<AcademicScopeType>(scopeType, ignoreCase: true, out var parsed))
        {
            return null;
        }
        var d = await lookup.GetScopeDescriptorAsync(tenantId, parsed, scopeId, ct);
        return d is null ? null : new AcademicScopePortDto(
            d.ScopeType.ToString(), d.ScopeId, d.TenantId, d.BranchId, d.AcademicSessionId,
            d.ParentName, d.ScopeName, d.Capacity, d.IsActive);
    }

    public Task<bool> ValidateEnrollmentContextAsync(Guid tenantId, Guid branchId, Guid? sessionId, Guid? sectionId, Guid? batchId, CancellationToken ct = default)
        => lookup.ValidateEnrollmentContextAsync(tenantId, branchId, sessionId, sectionId, batchId, ct);

    public Task<(bool Reserved, string? ErrorCode, string? Message)> TryReserveBatchSeatAsync(Guid tenantId, Guid batchId, CancellationToken ct = default)
        => lookup.TryReserveBatchSeatAsync(tenantId, batchId, ct);

    public Task ReleaseBatchSeatAsync(Guid tenantId, Guid batchId, CancellationToken ct = default)
        => lookup.ReleaseBatchSeatAsync(tenantId, batchId, ct);
}

public sealed class StudentRosterPortAdapter(
    StudentsDbContext studentsDb,
    IAcademicStructurePort academicPort) : IStudentRosterPort
{
    public async Task<IReadOnlyList<StudentRosterItemPortDto>> ListStudentsForScopeAsync(
        Guid tenantId, Guid branchId, string scopeType, Guid scopeId, CancellationToken ct = default)
    {
        var scope = await academicPort.GetScopeDescriptorAsync(tenantId, scopeType, scopeId, ct);
        if (scope is null)
        {
            return [];
        }

        await using var tx = await studentsDb.Database.BeginTransactionAsync(ct);
        var q = studentsDb.Enrollments.AsNoTracking()
            .Include(e => e.Student)
            .Where(e => e.TenantId == tenantId && e.BranchId == branchId && e.IsCurrent && e.Student != null);

        if (string.Equals(scopeType, "section", StringComparison.OrdinalIgnoreCase))
        {
            q = q.Where(e => e.ClassName == scope.ParentName && e.SectionName == scope.ScopeName);
        }
        else if (string.Equals(scopeType, "batch", StringComparison.OrdinalIgnoreCase))
        {
            q = q.Where(e => e.CourseName == scope.ParentName && e.BatchName == scope.ScopeName);
        }
        else
        {
            return [];
        }

        return await q
            .OrderBy(e => e.RollNumber)
            .ThenBy(e => e.Student!.FirstName)
            .Select(e => new StudentRosterItemPortDto(
                e.StudentId,
                e.Student!.AdmissionNumber,
                e.RollNumber ?? e.Student.RollNumber,
                (e.Student.FirstName + " " + e.Student.LastName).Trim(),
                e.Student.PhotoObjectKey))
            .ToListAsync(ct);
    }
}

public sealed class StudentDirectoryPortAdapter(StudentsDbContext studentsDb) : IStudentDirectoryPort
{
    public async Task<StudentDirectoryPortDto?> GetStudentByIdAsync(Guid tenantId, Guid studentId, CancellationToken ct = default)
    {
        await using var tx = await studentsDb.Database.BeginTransactionAsync(ct);
        var s = await studentsDb.Students.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == studentId, ct);
        return s is null
            ? null
            : new StudentDirectoryPortDto(s.Id, s.BranchId, s.AdmissionNumber, $"{s.FirstName} {s.LastName}".Trim(), s.Status.ToString());
    }
}

public sealed class FinanceStatusPortAdapter(FinanceDbContext financeDb) : IFinanceStatusPort
{
    public async Task<StudentFinanceStatusPortDto> GetStudentFeeStatusAsync(Guid tenantId, Guid studentId, CancellationToken ct = default)
    {
        await using var tx = await financeDb.Database.BeginTransactionAsync(ct);
        var invoices = await financeDb.FeeInvoices.AsNoTracking()
            .Include(i => i.Items)
            .Include(i => i.Concessions)
            .Include(i => i.Allocations)
            .Include(i => i.Fines)
            .Where(i => i.TenantId == tenantId && i.StudentId == studentId && !i.IsVoided)
            .ToListAsync(ct);

        decimal charges = 0m;
        decimal concessions = 0m;
        decimal fines = 0m;
        decimal paid = 0m;
        decimal reversed = 0m;
        decimal outstanding = 0m;
        int overdueCount = 0;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        foreach (var inv in invoices)
        {
            var bal = InvoiceBalanceCalculator.Derive(inv);
            charges += bal.GrossTotal;
            concessions += bal.ApprovedConcessions;
            fines += bal.TotalFines;
            paid += bal.ActiveAllocations;
            reversed += bal.ReversedAllocations;
            if (bal.OutstandingBalance > 0m)
            {
                outstanding += bal.OutstandingBalance;
                if (inv.DueDate < today) { overdueCount++; }
            }
        }

        return new StudentFinanceStatusPortDto(
            studentId,
            charges,
            concessions,
            fines,
            paid,
            reversed,
            decimal.Round(outstanding, 4),
            overdueCount,
            overdueCount > 0,
            outstanding <= 0m);
    }
}

public sealed class CounsellorDirectoryPortAdapter(IdentityDbContext identityDb) : ICounsellorDirectoryPort
{
    private static readonly string[] EligibleRoleCodes =
        [RoleCodes.TenantOwner, RoleCodes.TenantAdmin, RoleCodes.Principal, RoleCodes.BranchManager, RoleCodes.Receptionist];

    public async Task<IReadOnlyList<CounsellorDirectoryPortItem>> ListEligibleCounsellorsAsync(Guid tenantId, Guid? branchId, CancellationToken ct = default)
    {
        await using var tx = await identityDb.Database.BeginTransactionAsync(ct);
        var memberships = await identityDb.UserTenantMemberships.AsNoTracking()
            .Include(m => m.User)
            .Include(m => m.Roles).ThenInclude(r => r.Role)
            .Include(m => m.BranchAccesses)
            .Where(m => m.TenantId == tenantId && m.IsActive && m.User != null && m.User.IsActive)
            .ToListAsync(ct);

        var result = new List<CounsellorDirectoryPortItem>();
        foreach (var m in memberships)
        {
            if (m.User is null) { continue; }
            bool hasRole = m.Roles.Any(r => r.Role is not null && EligibleRoleCodes.Contains(r.Role.Code, StringComparer.Ordinal));
            if (!hasRole) { continue; }

            bool isAllBranches = m.BranchAccesses.Any(b => b.IsAllBranches);
            var allowedBranchIds = m.BranchAccesses.Where(b => b.BranchId.HasValue).Select(b => b.BranchId!.Value).Distinct().ToList();

            if (branchId.HasValue && !isAllBranches && !allowedBranchIds.Contains(branchId.Value))
            {
                continue;
            }

            result.Add(new CounsellorDirectoryPortItem(m.UserId, m.User.FullName, m.User.Email, isAllBranches, allowedBranchIds));
        }

        return result.OrderBy(c => c.FullName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public async Task<bool> IsEligibleCounsellorAsync(Guid tenantId, Guid userId, Guid? branchId, CancellationToken ct = default)
    {
        var eligible = await ListEligibleCounsellorsAsync(tenantId, branchId, ct);
        return eligible.Any(c => c.UserId == userId);
    }
}

public sealed class AdmissionNotificationPortAdapter(
    CommunicationsDbContext commsDb,
    EduCare.BuildingBlocks.Domain.Abstractions.IClock clock) : IAdmissionNotificationPort
{
    public async Task NotifyAsync(AdmissionNotificationPortRequest request, CancellationToken ct = default)
    {
        if (!request.RecipientUserId.HasValue)
        {
            return;
        }

        await using var tx = await commsDb.Database.BeginTransactionAsync(ct);
        // Deduplicate notifications by category/title/body within a short window for idempotency.
        DateTimeOffset cutoff = clock.UtcNow.AddMinutes(-5);
        bool exists = await commsDb.InAppNotifications.AsNoTracking()
            .AnyAsync(n => n.TenantId == request.TenantId
                && n.RecipientUserId == request.RecipientUserId.Value
                && n.Category == "Admissions"
                && n.Title == request.Title
                && n.Body == request.Body
                && n.CreatedAtUtc >= cutoff, ct);
        if (exists)
        {
            return;
        }

        commsDb.InAppNotifications.Add(new InAppNotification
        {
            TenantId = request.TenantId,
            RecipientUserId = request.RecipientUserId.Value,
            Category = "Admissions",
            Title = request.Title.Length > 160 ? request.Title[..160] : request.Title,
            Body = request.Body.Length > 1000 ? request.Body[..1000] : request.Body,
            IsRead = false,
            CreatedAtUtc = clock.UtcNow
        });
        await commsDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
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

    public async Task<IReadOnlyList<StudentEnrollmentContextPortDto>> ListCurrentEnrollmentsForUserAsync(Guid tenantId, Guid userId, bool asGuardian, CancellationToken ct = default)
    {
        await using var tx = await studentsDb.Database.BeginTransactionAsync(ct);
        if (asGuardian)
        {
            return await (
                from sg in studentsDb.StudentGuardians.AsNoTracking()
                join g in studentsDb.Guardians.AsNoTracking() on sg.GuardianId equals g.Id
                join en in studentsDb.Enrollments.AsNoTracking() on sg.StudentId equals en.StudentId
                where sg.TenantId == tenantId && sg.IsActive && g.LinkedUserId == userId && en.IsCurrent
                select new StudentEnrollmentContextPortDto(
                    en.StudentId, en.BranchId, en.AcademicSessionName, en.ClassName, en.SectionName, en.CourseName, en.BatchName)
            ).ToListAsync(ct);
        }

        return await (
            from s in studentsDb.Students.AsNoTracking()
            join en in studentsDb.Enrollments.AsNoTracking() on s.Id equals en.StudentId
            where s.TenantId == tenantId && s.LinkedUserId == userId && en.IsCurrent
            select new StudentEnrollmentContextPortDto(
                en.StudentId, en.BranchId, en.AcademicSessionName, en.ClassName, en.SectionName, en.CourseName, en.BatchName)
        ).ToListAsync(ct);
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

public sealed class RecipientDirectoryPortAdapter(
    IdentityDbContext identityDb,
    StudentsDbContext studentsDb,
    HrDbContext hrDb,
    AcademicsDbContext academicsDb) : IRecipientDirectoryPort
{
    public async Task<IReadOnlyList<RecipientContactPortDto>> ResolveAudienceAsync(
        Guid tenantId, Guid? branchId, string scopeType, IReadOnlyCollection<string> scopeIds, CancellationToken ct = default)
    {
        string scope = scopeType.Trim().ToLowerInvariant();
        if (scope == "users")
        {
            var ids = scopeIds.Select(s => Guid.TryParse(s, out Guid g) ? g : Guid.Empty).Where(g => g != Guid.Empty).Distinct().ToList();
            return await ResolveContactsByUserIdsAsync(tenantId, ids, ct);
        }

        if (scope is "section" or "batch")
        {
            var names = scopeIds.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var groupIds = scopeIds.Select(s => Guid.TryParse(s, out Guid g) ? g : Guid.Empty).Where(g => g != Guid.Empty).Distinct().ToList();
            if (groupIds.Count > 0)
            {
                await using var atx = await academicsDb.Database.BeginTransactionAsync(ct);
                if (scope == "section")
                {
                    var secNames = await academicsDb.Sections.AsNoTracking().Where(s => groupIds.Contains(s.Id)).Select(s => s.Name).ToListAsync(ct);
                    foreach (string sn in secNames) { names.Add(sn); }
                }
                else
                {
                    var batchNames = await academicsDb.Batches.AsNoTracking().Where(b => groupIds.Contains(b.Id)).Select(b => b.Name).ToListAsync(ct);
                    foreach (string bn in batchNames) { names.Add(bn); }
                }
            }
            if (names.Count == 0) { return []; }
            await using var stx = await studentsDb.Database.BeginTransactionAsync(ct);
            var currentEnrollments = await studentsDb.Enrollments.AsNoTracking().Where(e => e.IsCurrent).ToListAsync(ct);
            var studentIds = currentEnrollments
                .Where(e => (scope == "section" && e.SectionName != null && names.Contains(e.SectionName)) || (scope == "batch" && e.BatchName != null && names.Contains(e.BatchName)))
                .Select(e => e.StudentId).Distinct().ToList();
            var userIds = new HashSet<Guid>();
            foreach (Guid sid in studentIds)
            {
                var found = await ResolveStudentAndGuardiansAsync(tenantId, sid, ct);
                foreach (var c in found) { userIds.Add(c.UserId); }
            }
            return await ResolveContactsByUserIdsAsync(tenantId, userIds, ct);
        }

        await using var itx = await identityDb.Database.BeginTransactionAsync(ct);
        var membershipsQuery = identityDb.UserTenantMemberships.AsNoTracking()
            .Include(m => m.User)
            .Include(m => m.Roles).ThenInclude(r => r.Role)
            .Include(m => m.BranchAccesses)
            .Where(m => m.TenantId == tenantId && m.IsActive && m.User != null && m.User.IsActive);

        if (scope == "branch" && branchId.HasValue)
        {
            membershipsQuery = membershipsQuery.Where(m => m.BranchAccesses.Any(b => b.IsAllBranches || b.BranchId == branchId.Value));
        }
        else if (scope == "role" && scopeIds.Count > 0)
        {
            var roleSet = scopeIds.Select(r => r.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var rows = await membershipsQuery.ToListAsync(ct);
            return rows
                .Where(m => m.Roles.Any(r => r.Role != null && roleSet.Contains(r.Role.Code)))
                .Where(m => !branchId.HasValue || m.BranchAccesses.Any(b => b.IsAllBranches || b.BranchId == branchId.Value))
                .Select(m => new RecipientContactPortDto(m.UserId, m.User!.FullName, m.User.Email, m.User.Phone, "en"))
                .DistinctBy(x => x.UserId)
                .ToList();
        }

        var list = await membershipsQuery.Take(1000).ToListAsync(ct);
        return list
            .Select(m => new RecipientContactPortDto(m.UserId, m.User!.FullName, m.User.Email, m.User.Phone, "en"))
            .DistinctBy(x => x.UserId)
            .ToList();
    }

    public async Task<IReadOnlyList<RecipientContactPortDto>> ResolveContactsByUserIdsAsync(
        Guid tenantId, IReadOnlyCollection<Guid> userIds, CancellationToken ct = default)
    {
        if (userIds.Count == 0) { return []; }
        await using var itx = await identityDb.Database.BeginTransactionAsync(ct);
        var rows = await identityDb.UserTenantMemberships.AsNoTracking()
            .Include(m => m.User)
            .Where(m => m.TenantId == tenantId && m.IsActive && m.User != null && m.User.IsActive && userIds.Contains(m.UserId))
            .Select(m => new RecipientContactPortDto(m.UserId, m.User!.FullName, m.User.Email, m.User.Phone, "en"))
            .ToListAsync(ct);
        return rows.DistinctBy(x => x.UserId).ToList();
    }

    public async Task<IReadOnlyList<RecipientContactPortDto>> ResolveStudentAndGuardiansAsync(
        Guid tenantId, Guid studentId, CancellationToken ct = default)
    {
        await using var stx = await studentsDb.Database.BeginTransactionAsync(ct);
        var student = await studentsDb.Students.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == studentId, ct);
        if (student is null) { return []; }

        var userIds = new HashSet<Guid>();
        if (student.LinkedUserId.HasValue) { userIds.Add(student.LinkedUserId.Value); }

        var guardianUsers = await studentsDb.StudentGuardians.AsNoTracking()
            .Include(g => g.Guardian)
            .Where(g => g.StudentId == studentId && g.IsActive && g.Guardian != null && g.Guardian.LinkedUserId.HasValue)
            .Select(g => g.Guardian!.LinkedUserId!.Value)
            .ToListAsync(ct);
        foreach (Guid gid in guardianUsers) { userIds.Add(gid); }

        return await ResolveContactsByUserIdsAsync(tenantId, userIds, ct);
    }

    public async Task<RecipientContactPortDto?> ResolveEmployeeUserAsync(Guid tenantId, Guid employeeId, CancellationToken ct = default)
    {
        await using var htx = await hrDb.Database.BeginTransactionAsync(ct);
        var emp = await hrDb.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == employeeId, ct);
        if (emp is null || !emp.LinkedUserId.HasValue) { return null; }
        var resolved = await ResolveContactsByUserIdsAsync(tenantId, [emp.LinkedUserId.Value], ct);
        return resolved.Count > 0 ? resolved[0] : null;
    }

    public async Task<bool> UserHasBranchAccessAsync(Guid tenantId, Guid userId, Guid branchId, CancellationToken ct = default)
    {
        await using var itx = await identityDb.Database.BeginTransactionAsync(ct);
        return await identityDb.UserTenantMemberships.AsNoTracking()
            .Where(m => m.TenantId == tenantId && m.UserId == userId && m.IsActive)
            .AnyAsync(m => m.BranchAccesses.Any(b => b.IsAllBranches || b.BranchId == branchId), ct);
    }
}
