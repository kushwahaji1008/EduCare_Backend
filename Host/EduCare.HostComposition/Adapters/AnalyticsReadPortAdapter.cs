using EduCare.BuildingBlocks.Abstractions.Ports;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.Modules.Academics.Persistence;
using EduCare.Modules.Attendance.Contracts;
using EduCare.Modules.Attendance.Persistence;
using EduCare.Modules.Campus.Persistence;
using EduCare.Modules.Crm.Contracts;
using EduCare.Modules.Crm.Persistence;
using EduCare.Modules.Exam.Persistence;
using EduCare.Modules.Finance.Domain;
using EduCare.Modules.Finance.Persistence;
using EduCare.Modules.Hr.Persistence;
using EduCare.Modules.Learning.Contracts;
using EduCare.Modules.Learning.Persistence;
using EduCare.Modules.Payroll.Contracts;
using EduCare.Modules.Payroll.Persistence;
using EduCare.Modules.Students.Contracts;
using EduCare.Modules.Students.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduCare.HostComposition.Adapters;

public sealed class AnalyticsReadPortAdapter(
    StudentsDbContext studentsDb,
    CrmDbContext crmDb,
    AttendanceDbContext attendanceDb,
    AcademicsDbContext academicsDb,
    ExamDbContext examDb,
    LearningDbContext learningDb,
    FinanceDbContext financeDb,
    HrDbContext hrDb,
    PayrollDbContext payrollDb,
    CampusDbContext campusDb,
    IClock clock) : IAnalyticsReadPort
{
    public async Task<ExecutiveDashboardPortDto> GetExecutiveDashboardAsync(
        Guid tenantId,
        Guid? branchId,
        DateOnly? fromDate,
        DateOnly? toDate,
        AnalyticsReportPermissionsPortDto permissions,
        CancellationToken ct = default)
    {
        DateTimeOffset now = clock.UtcNow;
        DateOnly today = DateOnly.FromDateTime(now.UtcDateTime);
        DateTimeOffset monthStart = new(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);

        int? totalStudents = null;
        var enrollmentGrowth = new List<AnalyticsTrendPointPortDto>();
        if (permissions.CanReadStudents)
        {
            await using var stx = await studentsDb.Database.BeginTransactionAsync(ct);
            var q = studentsDb.Students.AsNoTracking().Where(s => s.Status == StudentStatus.Active);
            if (branchId.HasValue) { q = q.Where(s => s.BranchId == branchId.Value); }
            totalStudents = await q.CountAsync(ct);

            var createdDates = await q.Select(s => new { s.CreatedAtUtc.Year, s.CreatedAtUtc.Month }).ToListAsync(ct);
            enrollmentGrowth = createdDates
                .GroupBy(x => new { x.Year, x.Month })
                .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
                .TakeLast(6)
                .Select(g => new AnalyticsTrendPointPortDto($"{g.Key.Year}-{g.Key.Month:D2}", g.Count()))
                .ToList();
        }

        int? totalEmployees = null;
        if (permissions.CanReadHr)
        {
            await using var htx = await hrDb.Database.BeginTransactionAsync(ct);
            var q = hrDb.Employees.AsNoTracking().AsQueryable();
            if (branchId.HasValue) { q = q.Where(e => e.BranchId == branchId.Value); }
            totalEmployees = await q.CountAsync(ct);
        }

        decimal? feeCollectionMtd = null;
        decimal? outstandingFees = null;
        var monthlyRevenue = new List<AnalyticsTrendPointPortDto>();
        if (permissions.CanReadFinance)
        {
            await using var ftx = await financeDb.Database.BeginTransactionAsync(ct);
            var pq = financeDb.Payments.AsNoTracking().AsQueryable();
            if (branchId.HasValue) { pq = pq.Where(p => p.BranchId == branchId.Value); }
            var payments = await pq.ToListAsync(ct);
            feeCollectionMtd = decimal.Round(payments.Where(p => p.ReceivedAtUtc >= monthStart).Sum(p => p.Amount), 2);
            monthlyRevenue = payments
                .GroupBy(p => new { p.ReceivedAtUtc.Year, p.ReceivedAtUtc.Month })
                .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
                .TakeLast(6)
                .Select(g => new AnalyticsTrendPointPortDto($"{g.Key.Year}-{g.Key.Month:D2}", decimal.Round(g.Sum(x => x.Amount), 2)))
                .ToList();

            var iq = financeDb.FeeInvoices.AsNoTracking().Include(i => i.Items).Include(i => i.Allocations).Include(i => i.Concessions).AsQueryable();
            if (branchId.HasValue) { iq = iq.Where(i => i.BranchId == branchId.Value); }
            var invoices = await iq.ToListAsync(ct);
            outstandingFees = decimal.Round(invoices.Sum(i => Math.Max(0m, InvoiceBalanceCalculator.Derive(i).OutstandingBalance)), 2);
        }

        decimal? todayAttPct = null;
        var attendanceTrend = new List<AnalyticsTrendPointPortDto>();
        if (permissions.CanReadAttendance)
        {
            await using var atx = await attendanceDb.Database.BeginTransactionAsync(ct);
            var sessionsQuery = attendanceDb.AttendanceSessions.AsNoTracking().AsQueryable();
            if (branchId.HasValue) { sessionsQuery = sessionsQuery.Where(s => s.BranchId == branchId.Value); }
            var recentSessions = await sessionsQuery.OrderByDescending(s => s.SessionDate).Take(30).ToListAsync(ct);
            var sids = recentSessions.Select(s => s.Id).ToList();
            var records = await attendanceDb.StudentAttendances.AsNoTracking().Where(r => sids.Contains(r.AttendanceSessionId)).ToListAsync(ct);

            var todaySessionIds = recentSessions.Where(s => s.SessionDate == today).Select(s => s.Id).ToHashSet();
            var todayRecords = records.Where(r => todaySessionIds.Contains(r.AttendanceSessionId)).ToList();
            if (todayRecords.Count > 0)
            {
                int present = todayRecords.Count(r => r.Status == AttendanceStatus.Present || r.Status == AttendanceStatus.Late);
                todayAttPct = decimal.Round(present * 100m / todayRecords.Count, 1);
            }

            attendanceTrend = recentSessions
                .GroupBy(s => s.SessionDate)
                .OrderBy(g => g.Key)
                .TakeLast(7)
                .Select(g =>
                {
                    var ids = g.Select(x => x.Id).ToHashSet();
                    var recs = records.Where(r => ids.Contains(r.AttendanceSessionId)).ToList();
                    decimal pct = recs.Count == 0 ? 0m : decimal.Round(recs.Count(r => r.Status == AttendanceStatus.Present || r.Status == AttendanceStatus.Late) * 100m / recs.Count, 1);
                    return new AnalyticsTrendPointPortDto(g.Key.ToString("MM-dd", System.Globalization.CultureInfo.InvariantCulture), pct);
                })
                .ToList();
        }

        int? pendingAdmissions = null;
        decimal? conversionRate = null;
        var funnel = new List<AnalyticsTrendPointPortDto>();
        if (permissions.CanReadAdmissions)
        {
            await using var ctx = await crmDb.Database.BeginTransactionAsync(ct);
            var leadsQ = crmDb.Leads.AsNoTracking().AsQueryable();
            var appsQ = crmDb.Admissions.AsNoTracking().AsQueryable();
            if (branchId.HasValue)
            {
                leadsQ = leadsQ.Where(l => l.BranchId == branchId.Value);
                appsQ = appsQ.Where(a => a.BranchId == branchId.Value);
            }
            int leadCount = await leadsQ.CountAsync(ct);
            var apps = await appsQ.ToListAsync(ct);
            int enrolled = apps.Count(a => a.Status == AdmissionStatus.Enrolled);
            int approved = apps.Count(a => a.Status == AdmissionStatus.Approved || a.Status == AdmissionStatus.Enrolled);
            pendingAdmissions = apps.Count(a => a.Status != AdmissionStatus.Enrolled && a.Status != AdmissionStatus.Rejected && a.Status != AdmissionStatus.Withdrawn);
            conversionRate = leadCount == 0 ? 0m : decimal.Round(enrolled * 100m / leadCount, 1);
            funnel =
            [
                new("Leads", leadCount),
                new("Applications", apps.Count),
                new("Approved", approved),
                new("Enrolled", enrolled)
            ];
        }

        decimal? examAvg = null;
        if (permissions.CanReadExams)
        {
            await using var etx = await examDb.Database.BeginTransactionAsync(ct);
            var marks = await examDb.ExamMarks.AsNoTracking().Where(m => !m.IsAbsent && m.MarksObtained != null).Select(m => m.MarksObtained!.Value).Take(500).ToListAsync(ct);
            if (marks.Count > 0) { examAvg = decimal.Round(marks.Average(), 1); }
        }

        int? activeAssignments = null;
        int? openDoubts = null;
        if (permissions.CanReadLms)
        {
            await using var ltx = await learningDb.Database.BeginTransactionAsync(ct);
            activeAssignments = await learningDb.Assignments.AsNoTracking().CountAsync(ct);
            openDoubts = await learningDb.DoubtTickets.AsNoTracking().CountAsync(d => d.Status == DoubtStatus.Open, ct);
        }

        int? openMaintenance = null;
        if (permissions.CanReadCampus)
        {
            await using var mtx = await campusDb.Database.BeginTransactionAsync(ct);
            openMaintenance = await campusDb.MaintenanceTickets.AsNoTracking().CountAsync(t => t.Status != "Resolved" && t.Status != "Closed", ct);
        }

        decimal? latestPayrollNet = null;
        if (permissions.CanReadPayroll)
        {
            await using var ptx = await payrollDb.Database.BeginTransactionAsync(ct);
            var latestRun = await payrollDb.PayrollRuns.AsNoTracking()
                .Where(r => r.Status == PayrollRunStatus.Executed)
                .OrderByDescending(r => r.Year).ThenByDescending(r => r.Month)
                .FirstOrDefaultAsync(ct);
            latestPayrollNet = latestRun?.TotalNetPay;
        }

        return new ExecutiveDashboardPortDto(
            tenantId,
            branchId,
            totalStudents,
            totalEmployees,
            feeCollectionMtd,
            outstandingFees,
            todayAttPct,
            pendingAdmissions,
            conversionRate,
            examAvg,
            activeAssignments,
            openDoubts,
            openMaintenance,
            latestPayrollNet,
            monthlyRevenue,
            attendanceTrend,
            funnel,
            enrollmentGrowth,
            now);
    }

    public async Task<AnalyticsReportResultPortDto> RunReportAsync(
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
        CancellationToken ct = default)
    {
        string type = reportType.Trim().ToLowerInvariant();
        var allRows = new List<IReadOnlyDictionary<string, object?>>();
        DateOnly today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        switch (type)
        {
            case "students":
            {
                await using var tx = await studentsDb.Database.BeginTransactionAsync(ct);
                var q = studentsDb.Students.AsNoTracking().Include(s => s.Enrollments).AsQueryable();
                if (branchId.HasValue) { q = q.Where(s => s.BranchId == branchId.Value); }
                var list = await q.OrderBy(s => s.AdmissionNumber).Take(1000).ToListAsync(ct);
                allRows.AddRange(list.Select(s =>
                {
                    var cur = s.Enrollments.FirstOrDefault(e => e.IsCurrent);
                    return (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?>
                    {
                        ["admissionNumber"] = s.AdmissionNumber,
                        ["fullName"] = $"{s.FirstName} {s.LastName}".Trim(),
                        ["status"] = s.Status.ToString(),
                        ["className"] = cur?.ClassName ?? "",
                        ["sectionName"] = cur?.SectionName ?? "",
                        ["branchId"] = s.BranchId.ToString("D")
                    };
                }));
                break;
            }
            case "admissions":
            {
                await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
                var q = crmDb.Admissions.AsNoTracking().AsQueryable();
                if (branchId.HasValue) { q = q.Where(a => a.BranchId == branchId.Value); }
                var list = await q.OrderByDescending(a => a.CreatedAtUtc).Take(1000).ToListAsync(ct);
                allRows.AddRange(list.Select(a => (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?>
                {
                    ["applicationNumber"] = a.ApplicationNumber,
                    ["applicantName"] = $"{a.ApplicantFirstName} {a.ApplicantLastName}".Trim(),
                    ["status"] = a.Status.ToString(),
                    ["source"] = a.LeadId.HasValue ? "Lead" : "Direct",
                    ["createdAtUtc"] = a.CreatedAtUtc.ToString("O")
                }));
                break;
            }
            case "attendance":
            {
                await using var tx = await attendanceDb.Database.BeginTransactionAsync(ct);
                var q = attendanceDb.AttendanceSessions.AsNoTracking().AsQueryable();
                if (branchId.HasValue) { q = q.Where(s => s.BranchId == branchId.Value); }
                var sessions = await q.OrderByDescending(s => s.SessionDate).Take(500).ToListAsync(ct);
                var sids = sessions.Select(s => s.Id).ToList();
                var recs = await attendanceDb.StudentAttendances.AsNoTracking().Where(r => sids.Contains(r.AttendanceSessionId)).ToListAsync(ct);
                allRows.AddRange(sessions.Select(s =>
                {
                    var sr = recs.Where(r => r.AttendanceSessionId == s.Id).ToList();
                    return (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?>
                    {
                        ["attendanceDate"] = s.SessionDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                        ["scopeType"] = s.ScopeType,
                        ["presentCount"] = sr.Count(r => r.Status == AttendanceStatus.Present || r.Status == AttendanceStatus.Late),
                        ["absentCount"] = sr.Count(r => r.Status == AttendanceStatus.Absent),
                        ["status"] = s.Status.ToString()
                    };
                }));
                break;
            }
            case "academics":
            {
                await using var tx = await academicsDb.Database.BeginTransactionAsync(ct);
                var batches = await academicsDb.Batches.AsNoTracking().OrderBy(b => b.Code).Take(500).ToListAsync(ct);
                allRows.AddRange(batches.Select(b => (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?>
                {
                    ["name"] = b.Name, ["code"] = b.Code, ["capacity"] = b.Capacity, ["isActive"] = b.IsActive
                }));
                break;
            }
            case "examinations":
            {
                await using var tx = await examDb.Database.BeginTransactionAsync(ct);
                var exams = await examDb.Exams.AsNoTracking().OrderByDescending(e => e.CreatedAtUtc).Take(500).ToListAsync(ct);
                allRows.AddRange(exams.Select(e => (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?>
                {
                    ["code"] = e.Code, ["title"] = e.Title, ["status"] = e.Status.ToString(), ["createdAtUtc"] = e.CreatedAtUtc.ToString("O")
                }));
                break;
            }
            case "lms":
            {
                await using var tx = await learningDb.Database.BeginTransactionAsync(ct);
                var assignments = await learningDb.Assignments.AsNoTracking().OrderByDescending(a => a.DueAtUtc).Take(500).ToListAsync(ct);
                allRows.AddRange(assignments.Select(a => (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?>
                {
                    ["title"] = a.Title, ["dueAtUtc"] = a.DueAtUtc.ToString("O"), ["maxMarks"] = a.MaxMarks, ["status"] = "Published"
                }));
                break;
            }
            case "financeinvoices":
            case "overduefees":
            {
                await using var tx = await financeDb.Database.BeginTransactionAsync(ct);
                var q = financeDb.FeeInvoices.AsNoTracking().Include(i => i.Items).Include(i => i.Allocations).Include(i => i.Concessions).AsQueryable();
                if (branchId.HasValue) { q = q.Where(i => i.BranchId == branchId.Value); }
                var list = await q.OrderBy(i => i.DueDate).Take(1000).ToListAsync(ct);
                foreach (var inv in list)
                {
                    var d = InvoiceBalanceCalculator.Derive(inv);
                    int daysOverdue = today > inv.DueDate ? today.DayNumber - inv.DueDate.DayNumber : 0;
                    if (type == "overduefees" && (d.OutstandingBalance <= 0m || daysOverdue <= 0)) { continue; }
                    allRows.Add(type == "overduefees"
                        ? new Dictionary<string, object?>
                        {
                            ["invoiceNumber"] = inv.InvoiceNumber,
                            ["dueDate"] = inv.DueDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                            ["daysOverdue"] = daysOverdue,
                            ["balance"] = d.OutstandingBalance
                        }
                        : new Dictionary<string, object?>
                        {
                            ["invoiceNumber"] = inv.InvoiceNumber,
                            ["currency"] = inv.Currency,
                            ["dueDate"] = inv.DueDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                            ["totalCharges"] = d.GrossTotal,
                            ["balance"] = d.OutstandingBalance
                        });
                }
                break;
            }
            case "hr":
            {
                await using var tx = await hrDb.Database.BeginTransactionAsync(ct);
                var q = hrDb.Employees.AsNoTracking().AsQueryable();
                if (branchId.HasValue) { q = q.Where(e => e.BranchId == branchId.Value); }
                var list = await q.OrderBy(e => e.EmployeeCode).Take(1000).ToListAsync(ct);
                allRows.AddRange(list.Select(e => (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?>
                {
                    ["employeeCode"] = e.EmployeeCode, ["fullName"] = e.FullName, ["status"] = e.Status.ToString(), ["isTeacher"] = e.IsTeacher
                }));
                break;
            }
            case "payrollsummary":
            {
                await using var tx = await payrollDb.Database.BeginTransactionAsync(ct);
                var runs = await payrollDb.PayrollRuns.AsNoTracking().OrderByDescending(r => r.Year).ThenByDescending(r => r.Month).Take(100).ToListAsync(ct);
                allRows.AddRange(runs.Select(r => (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?>
                {
                    ["runCode"] = r.RunCode, ["year"] = r.Year, ["month"] = r.Month,
                    ["status"] = r.Status.ToString(), ["totalGross"] = r.TotalGross, ["totalNetPay"] = r.TotalNetPay
                }));
                break;
            }
            case "campus":
            {
                await using var tx = await campusDb.Database.BeginTransactionAsync(ct);
                var q = campusDb.InventoryAssets.AsNoTracking().AsQueryable();
                if (branchId.HasValue) { q = q.Where(a => a.BranchId == branchId.Value); }
                var list = await q.OrderBy(a => a.AssetCode).Take(500).ToListAsync(ct);
                allRows.AddRange(list.Select(a => (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?>
                {
                    ["assetCode"] = a.AssetCode, ["name"] = a.Name, ["category"] = a.Category,
                    ["quantityOnHand"] = a.QuantityOnHand, ["reorderLevel"] = a.ReorderLevel
                }));
                break;
            }
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            string s = search.Trim();
            allRows = allRows.Where(r => r.Values.Any(v => v?.ToString()?.Contains(s, StringComparison.OrdinalIgnoreCase) == true)).ToList();
        }

        var columns = selectedColumns is { Count: > 0 }
            ? selectedColumns
            : (allRows.Count > 0 ? allRows[0].Keys.ToList() : new List<string>());

        if (!string.IsNullOrWhiteSpace(sortBy) && columns.Contains(sortBy, StringComparer.OrdinalIgnoreCase))
        {
            bool desc = string.Equals(sortDir, "desc", StringComparison.OrdinalIgnoreCase);
            allRows = desc
                ? allRows.OrderByDescending(r => r.TryGetValue(sortBy, out var v) ? v?.ToString() : null).ToList()
                : allRows.OrderBy(r => r.TryGetValue(sortBy, out var v) ? v?.ToString() : null).ToList();
        }

        int total = allRows.Count;
        var paged = allRows.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return new AnalyticsReportResultPortDto(reportType, columns, paged, total, page, pageSize);
    }
}
