using Microsoft.AspNetCore.Http;

using EduCore.BuildingBlocks.Abstractions.Ports;

using System.Text.Json;

using EduCore.BuildingBlocks.Security;

using EduCore.BuildingBlocks.Application.Pagination;

using EduCore.BuildingBlocks.Application.Storage;

using EduCore.BuildingBlocks.Domain.Abstractions;

using EduCore.BuildingBlocks.Domain.Exceptions;

using EduCore.BuildingBlocks.Infrastructure.Context;

using EduCore.Modules.Crm.Contracts;

using EduCore.Modules.Crm.Domain;

using EduCore.Modules.Crm.Persistence;

using EduCore.BuildingBlocks.Abstractions.Security;

using Microsoft.EntityFrameworkCore;

using EduCore.BuildingBlocks.Application.Results;

using EduCore.Modules.Crm.Models;



namespace EduCore.Modules.Crm.Services;



public sealed class AdmissionsAppService(IPlatformTenantPort platformService, CrmDbContext crmDb, ScopedTenantContext tenantContext, IClock clock, IAuthorizationPolicyContext authz, IAuditEventRecorder audit, IStudentEnrollmentPort studentService, IObjectStorageService storage, IMalwareScanner scanner)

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


    public async Task<ServiceOutcome> SubmitPublicEnquiryAsync(string tenantSlug, PublicEnquiryRequest request, CancellationToken ct)

    {
        if (string.IsNullOrWhiteSpace(request.StudentName) || string.IsNullOrWhiteSpace(request.Phone))
        {
            return ServiceOutcome.Fail( 400, "INVALID_ENQUIRY", "Missing details", "Student name and phone number are required.");
        }

        var tenant = await platformService.ResolveTenantBySlugAsync(tenantSlug, ct);
        if (tenant is null)
        {
            return ServiceOutcome.Fail( 404, "INSTITUTION_NOT_FOUND", "Not found", "Institution enquiry form is unavailable.");
        }

        DateTimeOffset now = clock.UtcNow;
        string inquiryNumber = $"ENQ-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}";

        tenantContext.SetVerifiedTenant(tenant.Id);
        var lead = new Lead
        {
            TenantId = tenant.Id,
            BranchId = tenant.Branches.FirstOrDefault(b => b.IsPrimary)?.Id,
            InquiryNumber = inquiryNumber,
            StudentName = request.StudentName.Trim(),
            GuardianName = request.GuardianName?.Trim(),
            Phone = request.Phone.Trim(),
            Email = request.Email?.Trim().ToLowerInvariant(),
            TargetProgram = request.TargetProgram?.Trim(),
            CaptureChannel = "public_form",
            Status = LeadStatus.New,
            Priority = LeadPriority.Medium,
            Notes = request.Notes?.Trim(),
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        crmDb.Leads.Add(lead);
        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ServiceOutcome.Created(string.Empty, new { inquiryNumber, submittedAtUtc = now });
    }



    public async Task<ServiceOutcome> ListLeadSourcesAsync(CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await crmDb.LeadSources.AsNoTracking().OrderBy(s => s.Name).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateLeadSourceAsync(CreateLeadSourceRequest request, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        var source = new LeadSource
        {
            TenantId = tenantId,
            Code = request.Code.Trim().ToUpperInvariant(),
            Name = request.Name.Trim(),
            IsActive = true,
            CreatedAtUtc = clock.UtcNow
        };
        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        crmDb.LeadSources.Add(source);
        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/leads/sources", source);
    }



    public async Task<ServiceOutcome> ListLeadsAsync(LeadStatus? status, int? page, int? pageSize, bool? overdueOnly, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        var paging = PageRequest.CreateClamped(page, pageSize);
        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var query = crmDb.Leads.AsNoTracking().Include(l => l.FollowUps).AsQueryable();
        if (status.HasValue)
        {
            query = query.Where(l => l.Status == status.Value);
        }

        if (overdueOnly == true)
        {
            DateTimeOffset now = clock.UtcNow;
            query = query.Where(l => l.NextFollowUpAtUtc != null && l.NextFollowUpAtUtc < now && l.Status != LeadStatus.Converted && l.Status != LeadStatus.Lost);
        }

        long total = await query.LongCountAsync(ct);
        var items = await query.OrderByDescending(l => l.CreatedAtUtc)
            .Skip(paging.Skip).Take(paging.PageSize)
            .Select(l => new
            {
                l.Id,
                l.InquiryNumber,
                l.StudentName,
                l.GuardianName,
                l.Phone,
                l.Email,
                l.TargetProgram,
                l.CaptureChannel,
                status = l.Status.ToString(),
                priority = l.Priority.ToString(),
                l.AssignedCounsellorUserId,
                l.LostReason,
                l.NextFollowUpAtUtc,
                followUpCount = l.FollowUps.Count,
                l.CreatedAtUtc
            })
            .ToListAsync(ct);

        return ServiceOutcome.Ok(new PagedResponse<object>(items, paging.Page, paging.PageSize, total));
    }



    public async Task<ServiceOutcome> CreateLeadAsync(CreateLeadRequest request, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        var lead = new Lead
        {
            TenantId = tenantId,
            BranchId = request.BranchId ?? session.ActiveBranchId,
            SourceId = request.SourceId,
            InquiryNumber = $"ENQ-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}",
            StudentName = request.StudentName.Trim(),
            GuardianName = request.GuardianName?.Trim(),
            Phone = request.Phone.Trim(),
            Email = request.Email?.Trim().ToLowerInvariant(),
            TargetProgram = request.TargetProgram?.Trim(),
            CaptureChannel = "manual",
            Status = LeadStatus.New,
            Priority = request.Priority,
            AssignedCounsellorUserId = session.UserId,
            NextFollowUpAtUtc = request.NextFollowUpAtUtc,
            Notes = request.Notes?.Trim(),
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        crmDb.Leads.Add(lead);
        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ServiceOutcome.Created($"/api/v1/leads/{lead.Id}", lead);
    }



    public async Task<ServiceOutcome> UpdateLeadAsync(Guid leadId, UpdateLeadStatusRequest request, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var lead = await crmDb.Leads.FirstOrDefaultAsync(l => l.Id == leadId, ct);
        if (lead is null)
        {
            return ServiceOutcome.Fail( 404, "LEAD_NOT_FOUND", "Not found", "Lead not found.");
        }

        lead.Status = request.Status;
        if (request.Priority.HasValue)
        {
            lead.Priority = request.Priority.Value;
        }

        lead.LostReason = request.Status == LeadStatus.Lost ? request.LostReason?.Trim() : null;
        if (request.AssignedCounsellorUserId.HasValue)
        {
            lead.AssignedCounsellorUserId = request.AssignedCounsellorUserId;
        }

        lead.NextFollowUpAtUtc = request.NextFollowUpAtUtc;
        lead.UpdatedAtUtc = clock.UtcNow;

        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(lead);
    }



    public async Task<ServiceOutcome> AddFollowUpAsync(Guid leadId, CreateFollowUpRequest request, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var lead = await crmDb.Leads.FirstOrDefaultAsync(l => l.Id == leadId, ct);
        if (lead is null)
        {
            return ServiceOutcome.Fail( 404, "LEAD_NOT_FOUND", "Not found", "Lead not found.");
        }

        var followUp = new FollowUp
        {
            TenantId = tenantId,
            LeadId = leadId,
            ActorUserId = session.UserId,
            Channel = request.Channel.Trim().ToLowerInvariant(),
            Summary = request.Summary.Trim(),
            Outcome = request.Outcome?.Trim(),
            ScheduledNextAtUtc = request.ScheduledNextAtUtc,
            OccurredAtUtc = now
        };
        crmDb.FollowUps.Add(followUp);
        if (lead.Status == LeadStatus.New)
        {
            lead.Status = LeadStatus.Contacted;
        }

        lead.NextFollowUpAtUtc = request.ScheduledNextAtUtc;
        lead.UpdatedAtUtc = now;

        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/leads/{leadId}/follow-ups", followUp);
    }



    public async Task<ServiceOutcome> ScheduleDemoAsync(Guid leadId, ScheduleDemoRequest request, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var lead = await crmDb.Leads.FirstOrDefaultAsync(l => l.Id == leadId, ct);
        if (lead is null)
        {
            return ServiceOutcome.Fail( 404, "LEAD_NOT_FOUND", "Not found", "Lead not found.");
        }

        var demo = new DemoSession
        {
            TenantId = tenantId,
            LeadId = leadId,
            BranchId = request.BranchId ?? lead.BranchId,
            Topic = request.Topic.Trim(),
            FacultyName = request.FacultyName?.Trim(),
            ScheduledAtUtc = request.ScheduledAtUtc.ToUniversalTime(),
            Status = "Scheduled",
            CreatedAtUtc = clock.UtcNow
        };
        crmDb.DemoSessions.Add(demo);
        lead.Status = LeadStatus.DemoScheduled;
        lead.UpdatedAtUtc = clock.UtcNow;

        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/leads/{leadId}/demos", demo);
    }



    public async Task<ServiceOutcome> GetFunnelAnalyticsAsync(CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        int totalLeads = await crmDb.Leads.CountAsync(ct);
        var byStatus = await crmDb.Leads.GroupBy(l => l.Status)
            .Select(g => new { status = g.Key.ToString(), count = g.Count() }).ToListAsync(ct);
        var lostReasons = await crmDb.Leads.Where(l => l.Status == LeadStatus.Lost && l.LostReason != null)
            .GroupBy(l => l.LostReason!)
            .Select(g => new { reason = g.Key, count = g.Count() }).ToListAsync(ct);
        var counsellorPerf = await crmDb.Leads.Where(l => l.AssignedCounsellorUserId != null)
            .GroupBy(l => l.AssignedCounsellorUserId!.Value)
            .Select(g => new
            {
                counsellorUserId = g.Key,
                total = g.Count(),
                converted = g.Count(l => l.Status == LeadStatus.Converted)
            }).ToListAsync(ct);

        int converted = byStatus.FirstOrDefault(s => s.status == nameof(LeadStatus.Converted))?.count ?? 0;
        return ServiceOutcome.Ok(new
        {
            totalLeads,
            convertedLeads = converted,
            conversionRatePercent = totalLeads == 0 ? 0 : Math.Round(converted * 100.0 / totalLeads, 2),
            byStatus,
            lostReasons,
            counsellorPerformance = counsellorPerf
        });
    }



    public async Task<ServiceOutcome> ListChecklistAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await crmDb.AdmissionChecklistTemplates.AsNoTracking().OrderBy(c => c.SortOrder).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> UpsertChecklistItemAsync(CreateChecklistItemRequest request, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        string docType = request.DocumentType.Trim().ToLowerInvariant();
        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var item = await crmDb.AdmissionChecklistTemplates.FirstOrDefaultAsync(c => c.TenantId == tenantId && c.DocumentType == docType, ct);
        if (item is null)
        {
            item = new AdmissionChecklistTemplate { TenantId = tenantId, DocumentType = docType };
            crmDb.AdmissionChecklistTemplates.Add(item);
        }

        item.DisplayName = request.DisplayName.Trim();
        item.IsRequired = request.IsRequired;
        item.SortOrder = request.SortOrder;
        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(item);
    }



    public async Task<ServiceOutcome> ListAdmissionsAsync(AdmissionStatus? status, int? page, int? pageSize, CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }

        var paging = PageRequest.CreateClamped(page, pageSize);
        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var query = crmDb.Admissions.AsNoTracking().Include(a => a.Documents).AsQueryable();
        if (status.HasValue)
        {
            query = query.Where(a => a.Status == status.Value);
        }

        long total = await query.LongCountAsync(ct);
        var items = await query.OrderByDescending(a => a.CreatedAtUtc)
            .Skip(paging.Skip).Take(paging.PageSize)
            .Select(a => new
            {
                a.Id,
                a.ApplicationNumber,
                a.BranchId,
                a.LeadId,
                status = a.Status.ToString(),
                applicantName = a.ApplicantFirstName + " " + a.ApplicantLastName,
                a.AcademicSessionName,
                a.TargetClassName,
                a.TargetBatchName,
                a.PrimaryGuardianName,
                a.PrimaryGuardianPhone,
                a.EnrolledStudentId,
                a.AssignedAdmissionNumber,
                documentCount = a.Documents.Count,
                a.CreatedAtUtc
            }).ToListAsync(ct);

        return ServiceOutcome.Ok(new PagedResponse<object>(items, paging.Page, paging.PageSize, total));
    }



    public async Task<ServiceOutcome> GetAdmissionAsync(Guid admissionId, CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var adm = await crmDb.Admissions.AsNoTracking()
            .Include(a => a.Documents)
            .Include(a => a.Reviews)
            .FirstOrDefaultAsync(a => a.Id == admissionId, ct);
        return adm is null
            ? ServiceOutcome.Fail( 404, "ADMISSION_NOT_FOUND", "Not found", "Admission application not found.")
            : ServiceOutcome.Ok(adm);
    }



    public async Task<ServiceOutcome> CreateAdmissionAsync(CreateAdmissionRequest request, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        if (!authz.HasBranchAccess(request.BranchId))
        {
            return ServiceOutcome.Fail( 403, "BRANCH_ACCESS_DENIED", "Access denied", "You do not have access to this branch.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        var admission = new AdmissionApplication
        {
            TenantId = tenantId,
            BranchId = request.BranchId,
            LeadId = request.LeadId,
            ApplicationNumber = $"APP-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}",
            Status = AdmissionStatus.Submitted,
            ApplicantFirstName = request.ApplicantFirstName.Trim(),
            ApplicantLastName = request.ApplicantLastName.Trim(),
            DateOfBirth = request.DateOfBirth,
            Gender = request.Gender?.Trim(),
            ApplicantEmail = request.ApplicantEmail?.Trim().ToLowerInvariant(),
            ApplicantPhone = request.ApplicantPhone?.Trim(),
            AcademicSessionName = request.AcademicSessionName.Trim(),
            TargetClassName = request.TargetClassName?.Trim(),
            TargetSectionName = request.TargetSectionName?.Trim(),
            TargetCourseName = request.TargetCourseName?.Trim(),
            TargetBatchName = request.TargetBatchName?.Trim(),
            PrimaryGuardianName = request.PrimaryGuardianName.Trim(),
            PrimaryGuardianRelationship = string.IsNullOrWhiteSpace(request.PrimaryGuardianRelationship) ? "Father" : request.PrimaryGuardianRelationship.Trim(),
            PrimaryGuardianPhone = request.PrimaryGuardianPhone.Trim(),
            PrimaryGuardianEmail = request.PrimaryGuardianEmail?.Trim().ToLowerInvariant(),
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        crmDb.Admissions.Add(admission);
        if (request.LeadId.HasValue)
        {
            var lead = await crmDb.Leads.FirstOrDefaultAsync(l => l.Id == request.LeadId.Value, ct);
            if (lead is not null)
            {
                lead.Status = LeadStatus.Applied;
                lead.UpdatedAtUtc = now;
            }
        }

        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, request.BranchId, session.UserId, "user",
            "admission.created", "admission", admission.Id.ToString("D"), "succeeded", admission.ApplicationNumber, correlationId, null, cancellationToken: ct);

        return ServiceOutcome.Created($"/api/v1/admissions/{admission.Id}", admission);
    }



    public async Task<ServiceOutcome> DecideAdmissionAsync(Guid admissionId, AdmissionDecisionRequest request, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        if (request.ToStatus == AdmissionStatus.Enrolled)
        {
            return ServiceOutcome.Fail( 400, "USE_ENROLL_ENDPOINT", "Invalid transition",
                "Use POST /api/v1/admissions/{id}/enroll to convert an approved application into a student record.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var admission = await crmDb.Admissions.FirstOrDefaultAsync(a => a.Id == admissionId, ct);
        if (admission is null)
        {
            return ServiceOutcome.Fail( 404, "ADMISSION_NOT_FOUND", "Not found", "Admission application not found.");
        }

        if (admission.Status == AdmissionStatus.Enrolled)
        {
            return ServiceOutcome.Fail( 409, "ALREADY_ENROLLED", "Immutable status", "Enrolled applications cannot be reverted.");
        }

        var from = admission.Status;
        admission.Status = request.ToStatus;
        admission.DecisionRemarks = request.Remarks?.Trim();
        admission.UpdatedAtUtc = now;

        crmDb.AdmissionReviews.Add(new AdmissionReview
        {
            TenantId = tenantId,
            AdmissionId = admission.Id,
            ReviewerUserId = session.UserId,
            FromStatus = from,
            ToStatus = request.ToStatus,
            Remarks = request.Remarks?.Trim(),
            ReviewedAtUtc = now
        });

        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, admission.BranchId, session.UserId, "user",
            "admission.decision_recorded", "admission", admission.Id.ToString("D"), "succeeded",
            $"{from} -> {request.ToStatus}", correlationId, null, cancellationToken: ct);

        return ServiceOutcome.Ok(new { admission.Id, fromStatus = from.ToString(), toStatus = request.ToStatus.ToString() });
    }



    public async Task<ServiceOutcome> EnrollAdmissionAsync(Guid admissionId, EnrollAdmissionRequest request, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsWrite, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        AdmissionApplication? admission;
        await using (var tx = await crmDb.Database.BeginTransactionAsync(ct))
        {
            admission = await crmDb.Admissions.FirstOrDefaultAsync(a => a.Id == admissionId, ct);
        }

        if (admission is null)
        {
            return ServiceOutcome.Fail( 404, "ADMISSION_NOT_FOUND", "Not found", "Admission application not found.");
        }

        if (admission.Status != AdmissionStatus.Approved)
        {
            return ServiceOutcome.Fail( 409, "ADMISSION_NOT_APPROVED", "Approval required",
                "Only approved applications can be converted into enrolled students (ACC-005).");
        }

        string admissionNumber = await platformService.AllocateAdmissionNumberAsync(tenantId, ct);
        int rel = (admission.PrimaryGuardianRelationship ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "father" => 1,
            "mother" => 2,
            "legalguardian" or "legal guardian" => 3,
            "grandparent" => 4,
            "other" => 5,
            _ => 3
        };

        var enrolled = await studentService.EnrollFromAdmissionAsync(new EnrollApplicantPortRequest(
            TenantId: tenantId,
            BranchId: admission.BranchId,
            AdmissionId: admission.Id,
            AdmissionNumber: admissionNumber,
            FirstName: admission.ApplicantFirstName,
            LastName: admission.ApplicantLastName,
            DateOfBirth: admission.DateOfBirth,
            Gender: admission.Gender,
            StudentEmail: admission.ApplicantEmail,
            StudentPhone: admission.ApplicantPhone,
            AcademicSessionName: admission.AcademicSessionName,
            ClassName: admission.TargetClassName,
            SectionName: admission.TargetSectionName,
            CourseName: admission.TargetCourseName,
            BatchName: admission.TargetBatchName,
            PrimaryGuardianName: admission.PrimaryGuardianName,
            PrimaryGuardianRelationship: rel,
            PrimaryGuardianPhone: admission.PrimaryGuardianPhone,
            PrimaryGuardianEmail: admission.PrimaryGuardianEmail,
            PrimaryGuardianLinkedUserId: request.PrimaryGuardianLinkedUserId,
            ActorUserId: session.UserId), ct);

        DateTimeOffset now = clock.UtcNow;
        await using (var tx = await crmDb.Database.BeginTransactionAsync(ct))
        {
            var admToUpdate = await crmDb.Admissions.FirstAsync(a => a.Id == admissionId, ct);
            admToUpdate.Status = AdmissionStatus.Enrolled;
            admToUpdate.EnrolledStudentId = enrolled.StudentId;
            admToUpdate.AssignedAdmissionNumber = enrolled.AdmissionNumber;
            admToUpdate.UpdatedAtUtc = now;

            crmDb.AdmissionReviews.Add(new AdmissionReview
            {
                TenantId = tenantId,
                AdmissionId = admToUpdate.Id,
                ReviewerUserId = session.UserId,
                FromStatus = AdmissionStatus.Approved,
                ToStatus = AdmissionStatus.Enrolled,
                Remarks = $"Enrolled as {enrolled.AdmissionNumber}",
                ReviewedAtUtc = now
            });

            if (admToUpdate.LeadId.HasValue)
            {
                var lead = await crmDb.Leads.FirstOrDefaultAsync(l => l.Id == admToUpdate.LeadId.Value, ct);
                if (lead is not null)
                {
                    lead.Status = LeadStatus.Converted;
                    lead.UpdatedAtUtc = now;
                }
            }

            await crmDb.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        await audit.RecordAsync(tenantId, admission.BranchId, session.UserId, "user",
            "admission.enrolled", "student", enrolled.StudentId.ToString("D"), "succeeded",
            enrolled.AdmissionNumber, correlationId, null,
            outboxEventType: "students.enrolled",
            outboxPayloadJson: JsonSerializer.Serialize(new { tenantId, enrolled.StudentId, enrolled.AdmissionNumber, enrolled.GuardianId }),
            cancellationToken: ct);

        return ServiceOutcome.Ok(enrolled);
    }



    public async Task<ServiceOutcome> UploadAdmissionDocumentAsync(Guid admissionId, IFormFile file, string documentType, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage, requireTenantScope: true, requirePlatformScope: false);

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

        var stored = await storage.PutPrivateObjectAsync(tenantId, "admissions", validated.SafeExtension, stream, validated.ContentType, ct);

        var doc = new AdmissionDocument
        {
            TenantId = tenantId,
            AdmissionId = admissionId,
            DocumentType = string.IsNullOrWhiteSpace(documentType) ? "general" : documentType.Trim().ToLowerInvariant(),
            OriginalFileName = validated.OriginalFileNameSanitized,
            StorageObjectKey = stored.ObjectKey,
            ContentType = stored.ContentType,
            SizeBytes = stored.SizeBytes,
            Sha256Checksum = stored.Sha256Checksum,
            ScanStatus = scan.Status.ToString(),
            VerificationStatus = "Pending",
            UploadedByUserId = session.UserId,
            UploadedAtUtc = clock.UtcNow
        };

        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        crmDb.AdmissionDocuments.Add(doc);
        crmDb.FileScanResults.Add(new FileScanResult
        {
            TenantId = tenantId,
            StorageObjectKey = stored.ObjectKey,
            EngineName = scan.EngineName,
            Verdict = scan.Status.ToString(),
            SignatureName = scan.SignatureName,
            ScannedAtUtc = scan.ScannedAtUtc
        });
        await crmDb.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ServiceOutcome.Created($"/api/v1/admissions/{admissionId}/documents/{doc.Id}", doc);
    }



    public async Task<ServiceOutcome> GetAdmissionDocumentDownloadUrlAsync(Guid admissionId, Guid documentId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.AdmissionsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await crmDb.Database.BeginTransactionAsync(ct);
        var doc = await crmDb.AdmissionDocuments.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == documentId && d.AdmissionId == admissionId && d.TenantId == tenantId, ct);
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

