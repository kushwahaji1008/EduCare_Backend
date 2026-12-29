using EduCore.Modules.Analytics.Contracts;
using EduCore.Modules.Campus.Persistence;
using EduCore.Modules.Exam.Persistence;
using EduCore.Modules.Finance.Persistence;
using EduCore.Modules.Students.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduCore.HostComposition.Adapters;

public sealed class AnalyticsSourcePortAdapter(
    StudentsDbContext studentsDb,
    FinanceDbContext financeDb,
    ExamDbContext examDb,
    CampusDbContext campusDb) : IAnalyticsSourcePort
{
    public async Task<DashboardCountsDto> GetRoleScopedDashboardAsync(
        Guid tenantId, bool canReadStudents, bool canReadFinance, bool canReadExams, bool canReadCampus, CancellationToken ct = default)
    {
        int? totalStudents = null;
        if (canReadStudents)
        {
            await using var stx = await studentsDb.Database.BeginTransactionAsync(ct);
            totalStudents = await studentsDb.Students.AsNoTracking().CountAsync(ct);
        }

        decimal? totalCollections = null;
        if (canReadFinance)
        {
            await using var ftx = await financeDb.Database.BeginTransactionAsync(ct);
            totalCollections = await financeDb.Payments.AsNoTracking().SumAsync(p => p.Amount, ct);
        }

        int? totalExams = null;
        if (canReadExams)
        {
            await using var ltx = await examDb.Database.BeginTransactionAsync(ct);
            totalExams = await examDb.Exams.AsNoTracking().CountAsync(ct);
        }

        int? openMaintenance = null;
        if (canReadCampus)
        {
            await using var ctx = await campusDb.Database.BeginTransactionAsync(ct);
            openMaintenance = await campusDb.MaintenanceTickets.AsNoTracking().CountAsync(t => t.Status != "Resolved", ct);
        }

        return new DashboardCountsDto(tenantId, totalStudents, totalCollections, totalExams, openMaintenance);
    }

    public async Task<IReadOnlyList<StudentExportRowDto>> GetStudentExportRowsAsync(int limit = 100, CancellationToken ct = default)
    {
        await using var stx = await studentsDb.Database.BeginTransactionAsync(ct);
        return await studentsDb.Students.AsNoTracking()
            .OrderBy(s => s.AdmissionNumber)
            .Take(limit)
            .Select(s => new StudentExportRowDto(s.AdmissionNumber, s.FirstName, s.LastName, s.Status.ToString()))
            .ToListAsync(ct);
    }

    public async Task<int> GetStudentCountAsync(CancellationToken ct = default)
    {
        await using var tx = await studentsDb.Database.BeginTransactionAsync(ct);
        return await studentsDb.Students.AsNoTracking().CountAsync(ct);
    }

    public async Task<decimal> GetFinanceCollectionsTotalAsync(CancellationToken ct = default)
    {
        await using var tx = await financeDb.Database.BeginTransactionAsync(ct);
        return await financeDb.Payments.AsNoTracking().SumAsync(p => p.Amount, ct);
    }
}
