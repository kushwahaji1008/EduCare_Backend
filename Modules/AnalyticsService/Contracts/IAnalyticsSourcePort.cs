namespace EduCare.Modules.Analytics.Contracts;

public sealed record DashboardCountsDto(
    Guid TenantId,
    int? TotalStudents,
    decimal? TotalCollections,
    int? TotalExams,
    int? OpenMaintenance);

public sealed record StudentExportRowDto(
    string AdmissionNumber,
    string FirstName,
    string LastName,
    string Status);

/// <summary>
/// Port fulfilled by HostComposition/Adapters/AnalyticsSourcePortAdapter.cs so AnalyticsService
/// never references Students, Finance, Exam, or Campus modules directly.
/// </summary>
public interface IAnalyticsSourcePort
{
    Task<DashboardCountsDto> GetRoleScopedDashboardAsync(
        Guid tenantId,
        bool canReadStudents,
        bool canReadFinance,
        bool canReadExams,
        bool canReadCampus,
        CancellationToken ct = default);

    Task<IReadOnlyList<StudentExportRowDto>> GetStudentExportRowsAsync(int limit = 100, CancellationToken ct = default);
    Task<int> GetStudentCountAsync(CancellationToken ct = default);
    Task<decimal> GetFinanceCollectionsTotalAsync(CancellationToken ct = default);
}
