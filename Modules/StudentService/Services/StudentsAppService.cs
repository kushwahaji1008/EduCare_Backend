using Microsoft.AspNetCore.Http;

using EduCore.BuildingBlocks.Abstractions.Ports;

using EduCore.BuildingBlocks.Security;

using EduCore.BuildingBlocks.Application.Pagination;

using EduCore.BuildingBlocks.Application.Storage;

using EduCore.BuildingBlocks.Domain.Abstractions;

using EduCore.BuildingBlocks.Domain.Exceptions;

using EduCore.BuildingBlocks.Abstractions.Security;

using EduCore.Modules.Students.Contracts;

using EduCore.Modules.Students.Domain;

using EduCore.Modules.Students.Persistence;

using Microsoft.EntityFrameworkCore;

using EduCore.BuildingBlocks.Application.Results;

using EduCore.Modules.Students.Models;



namespace EduCore.Modules.Students.Services;



public sealed class StudentsAppService(IAuthorizationPolicyContext authz, StudentsDbContext db, IGuardianAccessChecker guardianChecker, IClock clock, IAuditEventRecorder audit, IObjectStorageService storage, IMalwareScanner scanner)

{


    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckAuthenticated(IAuthorizationPolicyContext ctx, bool allowDuringMfaSetup = false)
    {
        var session = ctx.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired && !allowDuringMfaSetup) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA enrollment required", "Your role requires MFA enrollment before accessing this resource.")); }
        return (session, null);
    }

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckPermission(IAuthorizationPolicyContext ctx, string permissionCode, bool requireTenantScope = false, bool requirePlatformScope = false)
    {
        var (session, err) = CheckAuthenticated(ctx);
        if (err is not null || session is null) { return (null, err); }
        if (requirePlatformScope && !session.IsPlatformMode) { return (null, ServiceOutcome.Fail(403, "PLATFORM_SCOPE_REQUIRED", "Platform scope required", "Switch to Platform Control Plane context to perform this action.")); }
        if (requireTenantScope && !session.ActiveTenantId.HasValue) { return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant scope required", "Select an active institution tenant to perform this action.")); }
        if (!ctx.HasPermission(permissionCode)) { return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'.")); }
        return (session, null);
    }


    public async Task<ServiceOutcome> ListStudentsAsync(StudentStatus? status, int? page, int? pageSize, string? search, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        var paging = PageRequest.CreateClamped(page, pageSize);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var query = db.Students.AsNoTracking().Include(s => s.Enrollments).AsQueryable();
        if (!session.AllBranchesAllowed)
        {
            query = query.Where(s => session.AllowedBranchIds.Contains(s.BranchId));
        }

        if (status.HasValue)
        {
            query = query.Where(s => s.Status == status.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            string pattern = $"%{search.Trim()}%";
            query = query.Where(s => EF.Functions.ILike(s.AdmissionNumber, pattern)
                || EF.Functions.ILike(s.FirstName, pattern)
                || EF.Functions.ILike(s.LastName, pattern));
        }

        long total = await query.LongCountAsync(ct);
        var items = await query.OrderByDescending(s => s.EnrolledAtUtc)
            .Skip(paging.Skip).Take(paging.PageSize)
            .Select(s => new
            {
                s.Id,
                s.AdmissionNumber,
                s.BranchId,
                fullName = s.FirstName + " " + s.LastName,
                status = s.Status.ToString(),
                currentEnrollment = s.Enrollments.Where(e => e.IsCurrent)
                    .Select(e => new { e.AcademicSessionName, e.ClassName, e.SectionName, e.CourseName, e.BatchName })
                    .FirstOrDefault(),
                s.EnrolledAtUtc
            }).ToListAsync(ct);

        return ServiceOutcome.Ok(new PagedResponse<object>(items, paging.Page, paging.PageSize, total));
    }



    public async Task<ServiceOutcome> ListMyChildrenAsync(CancellationToken ct)

    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null || !session.ActiveTenantId.HasValue)
        {
            return err ?? ServiceOutcome.Fail( 403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution.");
        }

        Guid tenantId = session.ActiveTenantId.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var children = await db.StudentGuardians
            .AsNoTracking()
            .Where(sg => sg.TenantId == tenantId && sg.IsActive && sg.Guardian != null && sg.Guardian.LinkedUserId == session.UserId)
            .Select(sg => new
            {
                studentId = sg.StudentId,
                admissionNumber = sg.Student!.AdmissionNumber,
                fullName = sg.Student.FirstName + " " + sg.Student.LastName,
                status = sg.Student.Status.ToString(),
                relationship = sg.RelationshipType.ToString(),
                sg.CanViewAttendance,
                sg.CanViewFees,
                sg.CanViewResults,
                sg.IsAuthorizedPickup
            }).ToListAsync(ct);

        return ServiceOutcome.Ok(children);
    }



    public async Task<ServiceOutcome> GetStudentDetailAsync(Guid studentId, CancellationToken ct)

    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null || !session.ActiveTenantId.HasValue)
        {
            return err ?? ServiceOutcome.Fail( 403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution.");
        }

        Guid tenantId = session.ActiveTenantId.Value;
        bool isStaffReader = authz.HasPermission(PermissionCodes.StudentsRead);
        bool isLinkedGuardian = false;

        if (!isStaffReader)
        {
            // ACC-003: Parent/guardian strictly denied if no active student_guardians link exists!
            isLinkedGuardian = await guardianChecker.CanUserAccessStudentAsync(tenantId, session.UserId, studentId, ct);
            if (!isLinkedGuardian)
            {
                return ServiceOutcome.Fail( 403, "STUDENT_ACCESS_DENIED", "Access denied",
                    "You are not authorized to view this student record.");
            }
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var student = await db.Students.AsNoTracking()
            .Include(s => s.Profile)
            .Include(s => s.Guardians).ThenInclude(sg => sg.Guardian)
            .Include(s => s.Enrollments)
            .Include(s => s.Transfers)
            .Include(s => s.Documents)
            .FirstOrDefaultAsync(s => s.Id == studentId, ct);

        if (student is null)
        {
            return ServiceOutcome.Fail( 404, "STUDENT_NOT_FOUND", "Not found", "Student not found.");
        }

        if (isStaffReader && !authz.HasBranchAccess(student.BranchId))
        {
            return ServiceOutcome.Fail( 403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }

        return ServiceOutcome.Ok(new
        {
            student.Id,
            student.AdmissionNumber,
            student.BranchId,
            student.FirstName,
            student.LastName,
            status = student.Status.ToString(),
            student.Email,
            student.Phone,
            student.EnrolledAtUtc,
            profile = student.Profile,
            guardians = isLinkedGuardian
                ? student.Guardians.Where(g => g.Guardian?.LinkedUserId == session.UserId).Select(g => new { g.RelationshipType, g.IsPrimary, g.Guardian!.FullName, g.CanViewAttendance, g.CanViewFees, g.CanViewResults, g.IsAuthorizedPickup })
                : student.Guardians.Select(g => new { g.RelationshipType, g.IsPrimary, g.Guardian!.FullName, g.CanViewAttendance, g.CanViewFees, g.CanViewResults, g.IsAuthorizedPickup }),
            enrollments = student.Enrollments,
            transfers = isStaffReader ? student.Transfers : [],
            documents = student.Documents.Select(d => new { d.Id, d.DocumentType, d.OriginalFileName, d.SizeBytes, d.ScanStatus, d.UploadedAtUtc })
        });
    }



    public async Task<ServiceOutcome> UpdateStudentProfileAsync(Guid studentId, UpdateStudentProfileRequest request, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var profile = await db.StudentProfiles.FirstOrDefaultAsync(p => p.TenantId == tenantId && p.StudentId == studentId, ct);
        if (profile is null)
        {
            profile = new StudentProfile { TenantId = tenantId, StudentId = studentId };
            db.StudentProfiles.Add(profile);
        }

        profile.DateOfBirth = request.DateOfBirth;
        profile.Gender = request.Gender?.Trim();
        profile.BloodGroup = request.BloodGroup?.Trim();
        profile.AddressLine = request.AddressLine?.Trim();
        profile.City = request.City?.Trim();
        profile.State = request.State?.Trim();
        profile.PostalCode = request.PostalCode?.Trim();
        profile.EmergencyContactName = request.EmergencyContactName?.Trim();
        profile.EmergencyContactPhone = request.EmergencyContactPhone?.Trim();
        profile.MedicalNotes = request.MedicalNotes?.Trim();
        profile.UpdatedAtUtc = clock.UtcNow;

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(profile);
    }



    public async Task<ServiceOutcome> AddGuardianAsync(Guid studentId, AddGuardianLinkRequest request, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var student = await db.Students.FirstOrDefaultAsync(s => s.Id == studentId, ct);
        if (student is null)
        {
            return ServiceOutcome.Fail( 404, "STUDENT_NOT_FOUND", "Not found", "Student not found.");
        }

        var guardian = new Guardian
        {
            TenantId = tenantId,
            LinkedUserId = request.LinkedUserId,
            FullName = request.FullName.Trim(),
            Phone = request.Phone.Trim(),
            Email = request.Email?.Trim().ToLowerInvariant(),
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.Guardians.Add(guardian);
        await db.SaveChangesAsync(ct);

        var link = new StudentGuardian
        {
            TenantId = tenantId,
            StudentId = studentId,
            GuardianId = guardian.Id,
            RelationshipType = request.RelationshipType,
            IsPrimary = request.IsPrimary,
            IsActive = true,
            CanViewAttendance = request.CanViewAttendance,
            CanViewFees = request.CanViewFees,
            CanViewResults = request.CanViewResults,
            CanReceiveNotifications = request.CanReceiveNotifications,
            IsAuthorizedPickup = request.IsAuthorizedPickup,
            LinkedAtUtc = now
        };
        db.StudentGuardians.Add(link);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, student.BranchId, session.UserId, "user",
            "student.guardian_linked", "student", studentId.ToString("D"), "succeeded",
            request.RelationshipType.ToString(), correlationId, null, cancellationToken: ct);

        return ServiceOutcome.Created($"/api/v1/students/{studentId}", new { guardianId = guardian.Id, linkId = link.Id });
    }



    public async Task<ServiceOutcome> RecordTransferAsync(Guid studentId, StudentTransferRequest request, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var student = await db.Students.Include(s => s.Enrollments).FirstOrDefaultAsync(s => s.Id == studentId, ct);
        if (student is null)
        {
            return ServiceOutcome.Fail( 404, "STUDENT_NOT_FOUND", "Not found", "Student not found.");
        }

        var current = student.Enrollments.FirstOrDefault(e => e.IsCurrent);
        var transfer = new StudentTransfer
        {
            TenantId = tenantId,
            StudentId = studentId,
            TransferType = request.TransferType.Trim(),
            FromBranchId = student.BranchId,
            ToBranchId = request.ToBranchId ?? student.BranchId,
            FromGroup = current is null ? null : $"{current.ClassName ?? current.CourseName} / {current.SectionName ?? current.BatchName}",
            ToGroup = $"{request.NewClassName ?? current?.CourseName} / {request.NewSectionName ?? request.NewBatchName}",
            Reason = request.Reason.Trim(),
            ActorUserId = session.UserId,
            EffectiveAtUtc = now
        };
        db.StudentTransfers.Add(transfer);

        student.Status = request.NewStatus;
        if (request.ToBranchId.HasValue)
        {
            student.BranchId = request.ToBranchId.Value;
        }

        student.UpdatedAtUtc = now;

        if (current is not null && (request.NewClassName is not null || request.NewSectionName is not null || request.NewBatchName is not null))
        {
            current.IsCurrent = false;
            current.EndDateUtc = now;
            db.Enrollments.Add(new Enrollment
            {
                TenantId = tenantId,
                BranchId = student.BranchId,
                StudentId = student.Id,
                AcademicSessionName = current.AcademicSessionName,
                ClassName = request.NewClassName ?? current.ClassName,
                SectionName = request.NewSectionName ?? current.SectionName,
                CourseName = current.CourseName,
                BatchName = request.NewBatchName ?? current.BatchName,
                IsCurrent = true,
                StartDateUtc = now
            });
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, student.BranchId, session.UserId, "user",
            "student.transferred", "student", studentId.ToString("D"), "succeeded",
            request.TransferType, correlationId, null, cancellationToken: ct);

        return ServiceOutcome.Ok(transfer);
    }



    public async Task<ServiceOutcome> AddNoteAsync(Guid studentId, AddStudentNoteRequest request, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        var note = new StudentNote
        {
            TenantId = tenantId,
            StudentId = studentId,
            Category = string.IsNullOrWhiteSpace(request.Category) ? "general" : request.Category.Trim(),
            Content = request.Content.Trim(),
            IsConfidential = request.IsConfidential,
            CreatedByUserId = session.UserId,
            CreatedAtUtc = clock.UtcNow
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.StudentNotes.Add(note);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/students/{studentId}", note);
    }



    public async Task<ServiceOutcome> UploadStudentDocumentAsync(Guid studentId, IFormFile file, string documentType, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var stream = file.OpenReadStream();
        ValidatedFileInfo validated;
        try
        {
            validated = await FileUploadValidator.ValidateAsync(stream, file.FileName, file.ContentType, cancellationToken: ct);
        }
        catch (DomainException ex)
        {
            return ServiceOutcome.Fail( 400, ex.ErrorCode, "Invalid upload", ex.Message);
        }

        var scan = await scanner.ScanAsync(stream, validated.OriginalFileNameSanitized, ct);
        if (scan.Status == MalwareScanStatus.Infected)
        {
            return ServiceOutcome.Fail( 422, "FILE_INFECTED", "Upload rejected", "Malware detected in uploaded file.");
        }

        var stored = await storage.PutPrivateObjectAsync(tenantId, "students", validated.SafeExtension, stream, validated.ContentType, ct);

        var doc = new StudentDocument
        {
            TenantId = tenantId,
            StudentId = studentId,
            DocumentType = string.IsNullOrWhiteSpace(documentType) ? "general" : documentType.Trim().ToLowerInvariant(),
            OriginalFileName = validated.OriginalFileNameSanitized,
            StorageObjectKey = stored.ObjectKey,
            ContentType = stored.ContentType,
            SizeBytes = stored.SizeBytes,
            Sha256Checksum = stored.Sha256Checksum,
            ScanStatus = scan.Status.ToString(),
            UploadedByUserId = session.UserId,
            UploadedAtUtc = clock.UtcNow
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.StudentDocuments.Add(doc);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ServiceOutcome.Created($"/api/v1/students/{studentId}", doc);
    }



    public async Task<ServiceOutcome> GetStudentDocumentDownloadUrlAsync(Guid studentId, Guid documentId, CancellationToken ct)

    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null || !session.ActiveTenantId.HasValue)
        {
            return err ?? ServiceOutcome.Fail( 403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution.");
        }

        Guid tenantId = session.ActiveTenantId.Value;
        bool allowed = authz.HasPermission(PermissionCodes.StudentsRead)
            || await guardianChecker.CanUserAccessStudentAsync(tenantId, session.UserId, studentId, ct);
        if (!allowed)
        {
            return ServiceOutcome.Fail( 403, "DOCUMENT_ACCESS_DENIED", "Access denied", "You are not authorized to access this file.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var doc = await db.StudentDocuments.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == documentId && d.StudentId == studentId && d.TenantId == tenantId, ct);
        if (doc is null)
        {
            return ServiceOutcome.Fail( 404, "DOCUMENT_NOT_FOUND", "Not found", "Document not found.");
        }

        if (doc.ScanStatus == nameof(MalwareScanStatus.Infected))
        {
            return ServiceOutcome.Fail( 403, "DOCUMENT_QUARANTINED", "Access blocked", "Infected documents cannot be downloaded.");
        }

        var url = await storage.CreatePresignedDownloadUrlAsync(tenantId, doc.StorageObjectKey, TimeSpan.FromMinutes(5), ct);
        return ServiceOutcome.Ok(new { downloadUrl = url, expiresInSeconds = 300, doc.ScanStatus });
    }



}

