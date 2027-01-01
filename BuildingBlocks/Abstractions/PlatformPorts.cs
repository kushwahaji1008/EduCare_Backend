namespace EduCare.BuildingBlocks.Abstractions.Ports;

public sealed record TeacherDirectoryPortItem(
    Guid EmployeeId,
    Guid? LinkedUserId,
    string EmployeeCode,
    string FullName,
    string? Specializations);

public sealed record TenantBranchPortDto(
    Guid Id,
    Guid TenantId,
    string Code,
    string Name,
    bool IsPrimary,
    bool IsActive,
    string TimezoneId);

public sealed record TenantSummaryPortDto(
    Guid Id,
    string Slug,
    string Name,
    int InstitutionType,
    int Status,
    string DefaultTimezone,
    string DefaultCurrency,
    IReadOnlyList<TenantBranchPortDto> Branches);

public sealed record RegisteredTenantPortResult(
    Guid TenantId,
    string Slug,
    string Name,
    Guid PrimaryBranchId,
    string PrimaryBranchName,
    string DefaultTimezone,
    string PlanCode,
    DateTimeOffset? TrialEndsAtUtc = null);

public sealed record InvitationAcceptancePortInfo(
    Guid InvitationId,
    Guid TenantId,
    Guid? BranchId,
    string Email,
    string RoleCode);

public sealed record EnrollApplicantPortRequest(
    Guid TenantId,
    Guid BranchId,
    Guid AdmissionId,
    string AdmissionNumber,
    string FirstName,
    string LastName,
    DateOnly? DateOfBirth,
    string? Gender,
    string? StudentEmail,
    string? StudentPhone,
    string AcademicSessionName,
    string? ClassName,
    string? SectionName,
    string? CourseName,
    string? BatchName,
    string PrimaryGuardianName,
    int PrimaryGuardianRelationship,
    string PrimaryGuardianPhone,
    string? PrimaryGuardianEmail,
    Guid? PrimaryGuardianLinkedUserId,
    Guid ActorUserId);

public sealed record EnrolledStudentPortResult(
    Guid StudentId,
    string AdmissionNumber,
    Guid GuardianId,
    Guid EnrollmentId);

/// <summary>Cross-module port exposing Platform provisioning/lookup without module-to-module references.</summary>
public interface IPlatformTenantPort
{
    Task<RegisteredTenantPortResult> ProvisionTenantAsync(
        string institutionName,
        string slug,
        int institutionType,
        string contactEmail,
        string primaryBranchName,
        string timezoneId,
        string currency,
        string planCode,
        Guid ownerUserId,
        int? trialDaysOverride = null,
        bool activateImmediately = false,
        CancellationToken ct = default);

    Task<TenantSummaryPortDto?> ResolveTenantBySlugAsync(string slug, CancellationToken ct = default);
    Task<IReadOnlyDictionary<Guid, TenantSummaryPortDto>> GetTenantSummariesAsync(IReadOnlyCollection<Guid> tenantIds, CancellationToken ct = default);
    Task<bool> BranchBelongsToTenantAsync(Guid tenantId, Guid branchId, CancellationToken ct = default);
    Task<InvitationAcceptancePortInfo?> ValidateInvitationTokenAsync(string rawToken, CancellationToken ct = default);
    Task MarkInvitationAcceptedAsync(Guid invitationId, Guid tenantId, CancellationToken ct = default);
    Task MarkTenantEmailVerifiedAsync(Guid tenantId, CancellationToken ct = default);
    Task<string> AllocateAdmissionNumberAsync(Guid tenantId, CancellationToken ct = default);
}

/// <summary>Cross-module port exposing HR teacher availability &amp; leave status.</summary>
public interface IEmployeeAvailabilityPort
{
    Task<IReadOnlyList<TeacherDirectoryPortItem>> ListActiveTeachersAsync(Guid tenantId, Guid? branchId, CancellationToken ct = default);
    Task<IReadOnlySet<Guid>> GetEmployeeIdsOnApprovedLeaveAsync(Guid tenantId, DateOnly date, CancellationToken ct = default);
    Task<bool> EmployeeBelongsToTenantAsync(Guid tenantId, Guid employeeId, CancellationToken ct = default);
    Task<Guid?> FindLinkedEmployeeIdAsync(Guid tenantId, Guid userId, CancellationToken ct = default);
}

/// <summary>Cross-module port verifying teacher-class/batch assignments (ACC-004).</summary>
public interface ITeacherAssignmentPort
{
    Task<bool> IsTeacherAssignedToGroupAsync(Guid tenantId, Guid teacherEmployeeId, Guid? sectionId, Guid? batchId, Guid? subjectId, CancellationToken ct = default);
    Task<bool> IsUserAssignedAsTeacherAsync(Guid tenantId, Guid userId, Guid? sectionId, Guid? batchId, CancellationToken ct = default);
}

public sealed record CounsellorDirectoryPortItem(
    Guid UserId,
    string FullName,
    string Email,
    bool IsAllBranches,
    IReadOnlyList<Guid> AllowedBranchIds);

public sealed record AdmissionNotificationPortRequest(
    Guid TenantId,
    Guid? BranchId,
    Guid? RecipientUserId,
    string? RecipientEmail,
    string? RecipientPhone,
    string EventKey,
    string Title,
    string Body,
    string Channel = "in_app");

/// <summary>Cross-module read-only port listing active tenant counsellors authorized for admissions.</summary>
public interface ICounsellorDirectoryPort
{
    Task<IReadOnlyList<CounsellorDirectoryPortItem>> ListEligibleCounsellorsAsync(Guid tenantId, Guid? branchId, CancellationToken ct = default);
    Task<bool> IsEligibleCounsellorAsync(Guid tenantId, Guid userId, Guid? branchId, CancellationToken ct = default);
}

/// <summary>Cross-module port delivering in-app/SignalR/email admission lifecycle alerts via NotificationService.</summary>
public interface IAdmissionNotificationPort
{
    Task NotifyAsync(AdmissionNotificationPortRequest request, CancellationToken ct = default);
}

public sealed record StudentEnrollmentContextPortDto(
    Guid StudentId,
    Guid BranchId,
    string AcademicSessionName,
    string? ClassName,
    string? SectionName,
    string? CourseName,
    string? BatchName);

/// <summary>Cross-module port enrolling admitted students &amp; verifying guardian relationships (ACC-003, ACC-005).</summary>
public interface IStudentEnrollmentPort
{
    Task<EnrolledStudentPortResult> EnrollFromAdmissionAsync(EnrollApplicantPortRequest request, CancellationToken ct = default);
    Task<bool> CanUserAccessStudentAsync(Guid tenantId, Guid userId, Guid studentId, CancellationToken ct = default);
    Task<bool> CanUserAccessStudentAspectAsync(Guid tenantId, Guid userId, Guid studentId, string aspect, CancellationToken ct = default);
    Task<Guid?> FindLinkedStudentIdAsync(Guid tenantId, Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<Guid>> ListLinkedChildIdsAsync(Guid tenantId, Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<StudentEnrollmentContextPortDto>> ListCurrentEnrollmentsForUserAsync(Guid tenantId, Guid userId, bool asGuardian, CancellationToken ct = default);
}

public sealed record AcademicScopePortDto(
    string ScopeType,
    Guid ScopeId,
    Guid TenantId,
    Guid BranchId,
    Guid AcademicSessionId,
    string ParentName,
    string ScopeName,
    int Capacity,
    bool IsActive);

public sealed record TeacherAllocationPortDto(
    Guid AllocationId,
    Guid TeacherEmployeeId,
    Guid? TeacherUserId,
    Guid? BranchId,
    Guid? AcademicSessionId,
    Guid? SectionId,
    Guid? BatchId,
    Guid SubjectId,
    int WeeklyPeriods,
    bool IsClassTeacher);

/// <summary>Cross-module port exposing teacher allocation &amp; timetable availability checks without DB coupling.</summary>
public interface ITeacherAllocationPort
{
    Task<bool> IsTeacherAllocatedAsync(Guid tenantId, Guid teacherEmployeeId, Guid? sectionId, Guid? batchId, Guid? subjectId, CancellationToken ct = default);
    Task<bool> IsTeacherEligibleForSubjectAsync(Guid tenantId, Guid teacherEmployeeId, Guid? sectionId, Guid? batchId, Guid subjectId, CancellationToken ct = default);
    Task<IReadOnlyList<TeacherAllocationPortDto>> GetAllocatedTeachersAsync(Guid tenantId, Guid? sectionId, Guid? batchId, Guid? subjectId, CancellationToken ct = default);
    Task<bool> IsTeacherAvailableAtAsync(Guid tenantId, Guid teacherEmployeeId, DateOnly date, TimeOnly startTime, TimeOnly endTime, CancellationToken ct = default);
}

/// <summary>Cross-module port exposing academic structure validation &amp; atomic batch seat reservation.</summary>
public interface IAcademicStructurePort
{
    Task<bool> IsValidSessionAsync(Guid tenantId, Guid sessionId, CancellationToken ct = default);
    Task<AcademicScopePortDto?> GetScopeDescriptorAsync(Guid tenantId, string scopeType, Guid scopeId, CancellationToken ct = default);
    Task<bool> ValidateEnrollmentContextAsync(Guid tenantId, Guid branchId, Guid? sessionId, Guid? sectionId, Guid? batchId, CancellationToken ct = default);
    Task<(bool Reserved, string? ErrorCode, string? Message)> TryReserveBatchSeatAsync(Guid tenantId, Guid batchId, CancellationToken ct = default);
    Task ReleaseBatchSeatAsync(Guid tenantId, Guid batchId, CancellationToken ct = default);
}

public sealed record StudentRosterItemPortDto(
    Guid StudentId,
    string AdmissionNumber,
    string? RollNumber,
    string FullName,
    string? PhotoObjectKey);

/// <summary>Cross-module port returning active students enrolled in a section or batch for attendance/exams.</summary>
public interface IStudentRosterPort
{
    Task<IReadOnlyList<StudentRosterItemPortDto>> ListStudentsForScopeAsync(
        Guid tenantId,
        Guid branchId,
        string scopeType,
        Guid scopeId,
        CancellationToken ct = default);
}

public sealed record StudentFinanceStatusPortDto(
    Guid StudentId,
    decimal TotalCharges,
    decimal TotalApprovedConcessions,
    decimal TotalFines,
    decimal TotalAllocatedPayments,
    decimal TotalReversedAllocations,
    decimal OutstandingBalance,
    int OverdueInvoiceCount,
    bool HasOverdueDues,
    bool IsClearedForExams);

/// <summary>Cross-module port exposing derived student fee dues and clearance status without DB coupling.</summary>
public interface IFinanceStatusPort
{
    Task<StudentFinanceStatusPortDto> GetStudentFeeStatusAsync(
        Guid tenantId,
        Guid studentId,
        CancellationToken ct = default);
}

public sealed record EmployeeDirectoryPortDto(
    Guid EmployeeId,
    Guid? LinkedUserId,
    Guid BranchId,
    string EmployeeCode,
    string FullName,
    string Email,
    bool IsTeacher,
    string Status,
    string? DepartmentName,
    string? DesignationName,
    Guid? ActiveShiftId,
    string? ActiveShiftName);

/// <summary>Cross-module port exposing HR employee directory details without DB coupling.</summary>
public interface IEmployeeDirectoryPort
{
    Task<IReadOnlyList<EmployeeDirectoryPortDto>> ListActiveEmployeesAsync(Guid tenantId, Guid? branchId, bool teachersOnly = false, CancellationToken ct = default);
    Task<EmployeeDirectoryPortDto?> GetEmployeeByIdAsync(Guid tenantId, Guid employeeId, CancellationToken ct = default);
}

public sealed record ApprovedLeavePortDto(
    Guid LeaveRequestId,
    Guid EmployeeId,
    Guid LeaveTypeId,
    string LeaveTypeCode,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal TotalDays,
    bool IsHalfDay);

/// <summary>Cross-module port exposing approved employee leaves for Attendance, Academics, and Payroll.</summary>
public interface IApprovedLeavePort
{
    Task<IReadOnlyList<ApprovedLeavePortDto>> ListApprovedLeavesAsync(Guid tenantId, DateOnly fromDate, DateOnly toDate, Guid? employeeId = null, CancellationToken ct = default);
    Task<bool> IsEmployeeOnApprovedLeaveAsync(Guid tenantId, Guid employeeId, DateOnly date, CancellationToken ct = default);
}

public sealed record EmployeeAttendanceSummaryPortDto(
    Guid EmployeeId,
    int TotalCalendarDays,
    decimal PresentDays,
    decimal PaidLeaveDays,
    decimal UnpaidLeaveDays,
    decimal LopDays,
    decimal ApprovedOvertimeHours,
    decimal PayableDays);

/// <summary>Cross-module port returning authoritative monthly employee attendance summaries for Payroll.</summary>
public interface IEmployeeAttendanceSummaryPort
{
    Task<EmployeeAttendanceSummaryPortDto> GetMonthlySummaryAsync(
        Guid tenantId,
        Guid employeeId,
        int year,
        int month,
        CancellationToken ct = default);
}

public sealed record EmployeeBankExportPortDto(
    Guid EmployeeId,
    string EmployeeCode,
    string FullName,
    string? BankName,
    string? AccountHolderName,
    string? BankAccountNumber,
    string? BankAccountLast4,
    string? IfscCode);

/// <summary>Restricted cross-module port used strictly by step-up verified Payroll bank exports and execution snapshots.</summary>
public interface IEmployeeBankExportPort
{
    Task<IReadOnlyDictionary<Guid, EmployeeBankExportPortDto>> GetBankDetailsForEmployeesAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> employeeIds,
        bool includeDecryptedNumbers,
        CancellationToken ct = default);
}

public sealed record StudentDirectoryPortDto(
    Guid StudentId,
    Guid BranchId,
    string AdmissionNumber,
    string FullName,
    string Status);

/// <summary>Cross-module port exposing student validation &amp; summary info without DB coupling.</summary>
public interface IStudentDirectoryPort
{
    Task<StudentDirectoryPortDto?> GetStudentByIdAsync(Guid tenantId, Guid studentId, CancellationToken ct = default);
}

public sealed record RecipientContactPortDto(
    Guid UserId,
    string FullName,
    string? Email,
    string? Phone,
    string PreferredLocale);

/// <summary>Cross-module ABAC recipient resolver used by NotificationService without DB coupling.</summary>
public interface IRecipientDirectoryPort
{
    Task<IReadOnlyList<RecipientContactPortDto>> ResolveAudienceAsync(
        Guid tenantId,
        Guid? branchId,
        string scopeType,
        IReadOnlyCollection<string> scopeIds,
        CancellationToken ct = default);

    Task<IReadOnlyList<RecipientContactPortDto>> ResolveContactsByUserIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> userIds,
        CancellationToken ct = default);

    Task<IReadOnlyList<RecipientContactPortDto>> ResolveStudentAndGuardiansAsync(
        Guid tenantId,
        Guid studentId,
        CancellationToken ct = default);

    Task<RecipientContactPortDto?> ResolveEmployeeUserAsync(
        Guid tenantId,
        Guid employeeId,
        CancellationToken ct = default);

    Task<bool> UserHasBranchAccessAsync(
        Guid tenantId,
        Guid userId,
        Guid branchId,
        CancellationToken ct = default);
}

public sealed record AnalyticsTrendPointPortDto(string Label, decimal Value, decimal? SecondaryValue = null);

public sealed record ExecutiveDashboardPortDto(
    Guid TenantId,
    Guid? BranchId,
    int? TotalActiveStudents,
    int? TotalEmployees,
    decimal? FeeCollectionMtd,
    decimal? OutstandingFees,
    decimal? TodayAttendancePercent,
    int? PendingAdmissions,
    decimal? AdmissionConversionRate,
    decimal? ExamAveragePercent,
    int? ActiveAssignments,
    int? OpenStudentDoubts,
    int? OpenMaintenanceTickets,
    decimal? LatestPayrollNetPay,
    IReadOnlyList<AnalyticsTrendPointPortDto> MonthlyRevenueTrend,
    IReadOnlyList<AnalyticsTrendPointPortDto> AttendanceTrend,
    IReadOnlyList<AnalyticsTrendPointPortDto> AdmissionsFunnel,
    IReadOnlyList<AnalyticsTrendPointPortDto> EnrollmentGrowth,
    DateTimeOffset GeneratedAtUtc);

public sealed record AnalyticsReportPermissionsPortDto(
    bool CanReadStudents,
    bool CanReadAdmissions,
    bool CanReadAttendance,
    bool CanReadAcademics,
    bool CanReadExams,
    bool CanReadLms,
    bool CanReadFinance,
    bool CanReadHr,
    bool CanReadPayroll,
    bool CanReadCampus);

public sealed record AnalyticsReportResultPortDto(
    string ReportType,
    IReadOnlyList<string> Columns,
    IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows,
    int TotalRows,
    int Page,
    int PageSize);

/// <summary>Cross-module permission-scoped intelligence read port implemented inside EduCare.HostComposition.</summary>
public interface IAnalyticsReadPort
{
    Task<ExecutiveDashboardPortDto> GetExecutiveDashboardAsync(
        Guid tenantId,
        Guid? branchId,
        DateOnly? fromDate,
        DateOnly? toDate,
        AnalyticsReportPermissionsPortDto permissions,
        CancellationToken ct = default);

    Task<AnalyticsReportResultPortDto> RunReportAsync(
        Guid tenantId,
        Guid? branchId,
        string reportType,
        IReadOnlyDictionary<string, string>? filters,
        IReadOnlyList<string>? selectedColumns,
        string? search,
        string? sortBy,
        string? sortDir,
        int page,
        int pageSize,
        CancellationToken ct = default);
}
