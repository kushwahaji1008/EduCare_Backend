using System.Text;
using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.Modules.Students.Contracts;
using EduCare.Modules.Students.Domain;
using EduCare.Modules.Students.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Students.Services;

public sealed class StudentBulkImportService(
    StudentsDbContext db,
    IAuthorizationPolicyContext authz,
    IEntitlementResolver entitlementResolver,
    IAuditEventRecorder audit,
    IClock clock)
{
    private const int MaxImportRows = 1000;
    private const long MaxCsvBytes = 5L * 1024 * 1024;

    private sealed record StagedImportRow(
        int RowNumber,
        string AdmissionNumber,
        string FirstName,
        string LastName,
        string? Email,
        string? Phone,
        string? RollNumber,
        string? AcademicSessionName,
        string? ClassName,
        string? SectionName,
        string? CourseName,
        string? BatchName,
        string? GuardianName,
        string? GuardianPhone,
        string? GuardianEmail);

    private (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) AuthorizeWrite()
    {
        var session = authz.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in.")); }
        if (session.MfaSetupRequired) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA required", "Enroll TOTP MFA first.")); }
        if (!session.ActiveTenantId.HasValue) { return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an institution.")); }
        if (!authz.HasPermission(PermissionCodes.StudentsWrite)) { return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Missing 'students.write' permission.")); }
        return (session, null);
    }

    public static string BuildCsvTemplate()
        => "admission_number,first_name,last_name,email,phone,roll_number,session_name,class_name,section_name,course_name,batch_name,guardian_name,guardian_phone,guardian_email\n"
         + "ADM-2026-1001,Aarav,Sharma,aarav@example.edu.in,+919876543210,1,2026-27,Grade 10,A,,,Rajesh Sharma,+919876543211,rajesh@example.com\n";

    public async Task<ServiceOutcome> StageCsvImportAsync(IFormFile? file, Guid branchId, string correlationId, CancellationToken ct)
    {
        var (session, err) = AuthorizeWrite();
        if (err is not null || session is null) { return err!; }
        if (branchId == Guid.Empty || !authz.HasBranchAccess(branchId))
        {
            return ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch denied", "Select an authorized branch for import.");
        }

        if (file is null || file.Length <= 0)
        {
            return ServiceOutcome.Fail(400, "IMPORT_VALIDATION_FAILED", "File required", "Upload a non-empty UTF-8 CSV file.");
        }

        if (file.Length > MaxCsvBytes)
        {
            return ServiceOutcome.Fail(413, "FILE_TOO_LARGE", "CSV too large", "Maximum CSV import size is 5 MB.");
        }

        string ext = Path.GetExtension(file.FileName);
        if (!string.Equals(ext, ".csv", StringComparison.OrdinalIgnoreCase))
        {
            return ServiceOutcome.Fail(400, "IMPORT_VALIDATION_FAILED", "Unsupported format", "Upload a .csv file generated from the student import template.");
        }

        // Parse CSV completely OUTSIDE any database transaction.
        string rawCsv;
        await using (var stream = file.OpenReadStream())
        using (var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
        {
            rawCsv = await reader.ReadToEndAsync(ct);
        }

        var rows = StudentDomainRules.ParseCsv(rawCsv);
        if (rows.Count < 2)
        {
            return ServiceOutcome.Fail(400, "IMPORT_VALIDATION_FAILED", "Empty CSV", "Include the header row and at least one student row.");
        }

        if (rows.Count - 1 > MaxImportRows)
        {
            return ServiceOutcome.Fail(400, "IMPORT_VALIDATION_FAILED", "Too many rows", $"Maximum {MaxImportRows} student rows allowed per import job.");
        }

        var header = rows[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
        int Col(string name) => header.IndexOf(name);
        int iAdm = Col("admission_number"), iFirst = Col("first_name"), iLast = Col("last_name");
        if (iAdm < 0 || iFirst < 0 || iLast < 0)
        {
            return ServiceOutcome.Fail(400, "IMPORT_VALIDATION_FAILED", "Missing required columns",
                "CSV header must include admission_number, first_name, and last_name.");
        }

        string GetCell(List<string> r, int idx) => idx >= 0 && idx < r.Count ? r[idx].Trim() : string.Empty;

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var lookupTx = await db.Database.BeginTransactionAsync(ct);
        var existingAdmNumbers = (await db.Students.AsNoTracking()
            .Where(s => s.TenantId == tenantId)
            .Select(s => s.AdmissionNumber)
            .ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        long currentStudentCount = existingAdmNumbers.Count;
        await lookupTx.RollbackAsync(ct);

        var seenInFile = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var valid = new List<StagedImportRow>();
        var errors = new List<StudentImportError>();
        DateTimeOffset now = clock.UtcNow;
        Guid jobId = Guid.CreateVersion7();

        for (int rIdx = 1; rIdx < rows.Count; rIdx++)
        {
            var r = rows[rIdx];
            int rowNum = rIdx + 1;
            string adm = GetCell(r, iAdm);
            string first = GetCell(r, iFirst);
            string last = GetCell(r, iLast);

            bool rowValid = true;
            if (string.IsNullOrWhiteSpace(adm) || adm.Length > 64)
            {
                errors.Add(NewError(tenantId, jobId, rowNum, "admission_number", "REQUIRED", "Admission number is required (max 64 chars).", now));
                rowValid = false;
            }
            else if (existingAdmNumbers.Contains(adm))
            {
                errors.Add(NewError(tenantId, jobId, rowNum, "admission_number", "ADMISSION_NUMBER_EXISTS", $"Admission number '{adm}' already exists.", now));
                rowValid = false;
            }
            else if (!seenInFile.Add(adm))
            {
                errors.Add(NewError(tenantId, jobId, rowNum, "admission_number", "DUPLICATE_IN_FILE", $"Duplicate admission number '{adm}' in CSV.", now));
                rowValid = false;
            }

            if (string.IsNullOrWhiteSpace(first))
            {
                errors.Add(NewError(tenantId, jobId, rowNum, "first_name", "REQUIRED", "First name is required.", now));
                rowValid = false;
            }

            if (string.IsNullOrWhiteSpace(last))
            {
                errors.Add(NewError(tenantId, jobId, rowNum, "last_name", "REQUIRED", "Last name is required.", now));
                rowValid = false;
            }

            if (rowValid)
            {
                valid.Add(new StagedImportRow(
                    rowNum, adm, first, last,
                    NullIfEmpty(GetCell(r, Col("email"))),
                    NullIfEmpty(StudentDomainRules.NormalizePhone(GetCell(r, Col("phone")))),
                    NullIfEmpty(GetCell(r, Col("roll_number"))),
                    NullIfEmpty(GetCell(r, Col("session_name"))),
                    NullIfEmpty(GetCell(r, Col("class_name"))),
                    NullIfEmpty(GetCell(r, Col("section_name"))),
                    NullIfEmpty(GetCell(r, Col("course_name"))),
                    NullIfEmpty(GetCell(r, Col("batch_name"))),
                    NullIfEmpty(GetCell(r, Col("guardian_name"))),
                    NullIfEmpty(StudentDomainRules.NormalizePhone(GetCell(r, Col("guardian_phone")))),
                    NullIfEmpty(GetCell(r, Col("guardian_email")))));
            }
        }

        var resolved = await entitlementResolver.ResolveAsync(tenantId, ct);
        long? maxLimit = resolved.UsageLimits.TryGetValue("students", out long l) && l > 0 ? l : null;
        bool quotaAvailable = StudentDomainRules.CanAddStudents(currentStudentCount, valid.Count, maxLimit);

        var job = new StudentImportJob
        {
            Id = jobId,
            TenantId = tenantId,
            BranchId = branchId,
            FileName = Path.GetFileName(file.FileName),
            Status = "validation_completed",
            TotalRows = rows.Count - 1,
            ValidRows = valid.Count,
            InvalidRows = (rows.Count - 1) - valid.Count,
            ImportedRows = 0,
            FailedRows = 0,
            StagedRowsJson = JsonSerializer.Serialize(valid),
            CreatedByUserId = session.UserId,
            CreatedAtUtc = now
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.StudentImportJobs.Add(job);
        if (errors.Count > 0) { db.StudentImportErrors.AddRange(errors); }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, branchId, session.UserId, "user",
            "students.bulk_import_staged", "student_import_job", job.Id.ToString("D"),
            "succeeded", $"valid={job.ValidRows},invalid={job.InvalidRows}", correlationId, null, cancellationToken: ct);

        return ServiceOutcome.Created($"/api/v1/students/bulk-import/{job.Id}", new
        {
            job.Id,
            job.Status,
            job.FileName,
            job.TotalRows,
            job.ValidRows,
            job.InvalidRows,
            quotaAvailable,
            currentStudentCount,
            maxStudentsLimit = maxLimit,
            job.CreatedAtUtc
        });
    }

    public async Task<ServiceOutcome> GetJobAsync(Guid jobId, CancellationToken ct)
    {
        var (session, err) = AuthorizeWrite();
        if (err is not null || session is null) { return err!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var job = await db.StudentImportJobs.AsNoTracking()
            .Where(j => j.TenantId == tenantId && j.Id == jobId)
            .Select(j => new
            {
                j.Id,
                j.BranchId,
                j.FileName,
                j.Status,
                j.TotalRows,
                j.ValidRows,
                j.InvalidRows,
                j.ImportedRows,
                j.FailedRows,
                j.CreatedAtUtc,
                j.CompletedAtUtc
            })
            .FirstOrDefaultAsync(ct);

        return job is null ? ServiceOutcome.Fail(404, "IMPORT_JOB_NOT_FOUND", "Not found", "Import job not found.") : ServiceOutcome.Ok(job);
    }

    public async Task<ServiceOutcome> GetJobErrorsAsync(Guid jobId, CancellationToken ct)
    {
        var (session, err) = AuthorizeWrite();
        if (err is not null || session is null) { return err!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var errs = await db.StudentImportErrors.AsNoTracking()
            .Where(e => e.TenantId == tenantId && e.ImportJobId == jobId)
            .OrderBy(e => e.RowNumber)
            .Select(e => new { e.RowNumber, e.ColumnName, e.ErrorCode, e.ErrorMessage })
            .ToListAsync(ct);

        return ServiceOutcome.Ok(errs);
    }

    public async Task<ServiceOutcome> ConfirmJobAsync(Guid jobId, string correlationId, CancellationToken ct)
    {
        var (session, err) = AuthorizeWrite();
        if (err is not null || session is null) { return err!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var job = await db.StudentImportJobs.FirstOrDefaultAsync(j => j.TenantId == tenantId && j.Id == jobId, ct);
        if (job is null) { return ServiceOutcome.Fail(404, "IMPORT_JOB_NOT_FOUND", "Not found", "Import job not found."); }
        if (job.Status is "completed" or "partially_completed" or "cancelled")
        {
            return ServiceOutcome.Fail(409, "IMPORT_JOB_ALREADY_PROCESSED", "Already processed", $"Import job status is '{job.Status}'.");
        }

        if (job.Status != "validation_completed")
        {
            return ServiceOutcome.Fail(409, "IMPORT_JOB_NOT_READY", "Not ready", "Import job is not ready for confirmation.");
        }

        var rows = string.IsNullOrWhiteSpace(job.StagedRowsJson)
            ? []
            : JsonSerializer.Deserialize<List<StagedImportRow>>(job.StagedRowsJson) ?? [];

        var resolved = await entitlementResolver.ResolveAsync(tenantId, ct);
        long? maxLimit = resolved.UsageLimits.TryGetValue("students", out long l) && l > 0 ? l : null;
        long currentCount = await db.Students.CountAsync(s => s.TenantId == tenantId, ct);
        if (!StudentDomainRules.CanAddStudents(currentCount, rows.Count, maxLimit))
        {
            return ServiceOutcome.Fail(403, "PLAN_LIMIT_REACHED", "Student quota exceeded",
                $"Importing {rows.Count} student(s) exceeds your plan limit ({maxLimit}). Current count: {currentCount}.");
        }

        var existingAdm = (await db.Students.AsNoTracking()
            .Where(s => s.TenantId == tenantId)
            .Select(s => s.AdmissionNumber)
            .ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        int imported = 0;
        int failed = 0;

        foreach (var row in rows)
        {
            if (existingAdm.Contains(row.AdmissionNumber))
            {
                db.StudentImportErrors.Add(NewError(tenantId, job.Id, row.RowNumber, "admission_number", "ADMISSION_NUMBER_EXISTS", "Admission number already exists at confirm time.", now));
                failed++;
                continue;
            }

            existingAdm.Add(row.AdmissionNumber);
            var student = new Student
            {
                TenantId = tenantId,
                BranchId = job.BranchId,
                AdmissionNumber = row.AdmissionNumber,
                FirstName = row.FirstName,
                LastName = row.LastName,
                Email = row.Email?.ToLowerInvariant(),
                Phone = row.Phone,
                RollNumber = row.RollNumber,
                Status = StudentStatus.Active,
                EnrolledAtUtc = now,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            db.Students.Add(student);

            if (!string.IsNullOrWhiteSpace(row.AcademicSessionName))
            {
                db.Enrollments.Add(new Enrollment
                {
                    TenantId = tenantId,
                    BranchId = job.BranchId,
                    StudentId = student.Id,
                    AcademicSessionName = row.AcademicSessionName,
                    ClassName = row.ClassName,
                    SectionName = row.SectionName,
                    CourseName = row.CourseName,
                    BatchName = row.BatchName,
                    RollNumber = row.RollNumber,
                    IsCurrent = true,
                    StartDateUtc = now
                });
            }

            if (!string.IsNullOrWhiteSpace(row.GuardianName) && !string.IsNullOrWhiteSpace(row.GuardianPhone))
            {
                var guardian = new Guardian
                {
                    TenantId = tenantId,
                    FullName = row.GuardianName,
                    Phone = row.GuardianPhone,
                    Email = row.GuardianEmail?.ToLowerInvariant(),
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now
                };
                db.Guardians.Add(guardian);
                db.StudentGuardians.Add(new StudentGuardian
                {
                    TenantId = tenantId,
                    StudentId = student.Id,
                    GuardianId = guardian.Id,
                    RelationshipType = GuardianRelationshipType.LegalGuardian,
                    IsPrimary = true,
                    IsActive = true,
                    LinkedAtUtc = now
                });
            }

            imported++;
        }

        job.ImportedRows = imported;
        job.FailedRows = failed;
        job.Status = failed == 0 ? "completed" : (imported > 0 ? "partially_completed" : "failed");
        job.CompletedAtUtc = now;
        job.StagedRowsJson = null;

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, job.BranchId, session.UserId, "user",
            "students.bulk_import_confirmed", "student_import_job", job.Id.ToString("D"),
            "succeeded", $"imported={imported},failed={failed}", correlationId, null, cancellationToken: ct);

        return ServiceOutcome.Ok(new { job.Id, job.Status, job.ImportedRows, job.FailedRows, job.CompletedAtUtc });
    }

    public async Task<ServiceOutcome> CancelJobAsync(Guid jobId, string correlationId, CancellationToken ct)
    {
        var (session, err) = AuthorizeWrite();
        if (err is not null || session is null) { return err!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var job = await db.StudentImportJobs.FirstOrDefaultAsync(j => j.TenantId == tenantId && j.Id == jobId, ct);
        if (job is null) { return ServiceOutcome.Fail(404, "IMPORT_JOB_NOT_FOUND", "Not found", "Import job not found."); }
        if (job.Status is "completed" or "partially_completed")
        {
            return ServiceOutcome.Fail(409, "IMPORT_JOB_ALREADY_PROCESSED", "Already completed", "Completed import jobs cannot be cancelled.");
        }

        job.Status = "cancelled";
        job.StagedRowsJson = null;
        job.CompletedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, job.BranchId, session.UserId, "user",
            "students.bulk_import_cancelled", "student_import_job", job.Id.ToString("D"),
            "succeeded", null, correlationId, null, cancellationToken: ct);

        return ServiceOutcome.Ok(new { job.Id, job.Status });
    }

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static StudentImportError NewError(Guid tenantId, Guid jobId, int rowNumber, string col, string code, string message, DateTimeOffset now)
        => new()
        {
            TenantId = tenantId,
            ImportJobId = jobId,
            RowNumber = rowNumber,
            ColumnName = col,
            ErrorCode = code,
            ErrorMessage = message,
            CreatedAtUtc = now
        };
}
