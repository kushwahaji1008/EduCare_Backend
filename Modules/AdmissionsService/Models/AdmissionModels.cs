using System.Text.Json;
using EduCore.BuildingBlocks.Application.Pagination;
using EduCore.BuildingBlocks.Application.Storage;
using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.BuildingBlocks.Domain.Exceptions;
using EduCore.BuildingBlocks.Infrastructure.Context;
using EduCore.Modules.Crm.Contracts;
using EduCore.Modules.Crm.Domain;
using EduCore.Modules.Crm.Persistence;

namespace EduCore.Modules.Crm.Models;

public sealed record PublicEnquiryRequest(string StudentName, string? GuardianName, string Phone, string? Email, string? TargetProgram, string? Notes);

public sealed record CreateLeadRequest(string StudentName, string? GuardianName, string Phone, string? Email, string? TargetProgram, Guid? SourceId, Guid? BranchId, LeadPriority Priority, DateTimeOffset? NextFollowUpAtUtc, string? Notes);

public sealed record UpdateLeadStatusRequest(LeadStatus Status, LeadPriority? Priority, string? LostReason, Guid? AssignedCounsellorUserId, DateTimeOffset? NextFollowUpAtUtc);

public sealed record CreateLeadSourceRequest(string Code, string Name);

public sealed record CreateFollowUpRequest(string Channel, string Summary, string? Outcome, DateTimeOffset? ScheduledNextAtUtc);

public sealed record ScheduleDemoRequest(string Topic, string? FacultyName, DateTimeOffset ScheduledAtUtc, Guid? BranchId);

public sealed record CreateChecklistItemRequest(string DocumentType, string DisplayName, bool IsRequired, int SortOrder);

public sealed record CreateAdmissionRequest(
    Guid BranchId,
    Guid? LeadId,
    string ApplicantFirstName,
    string ApplicantLastName,
    DateOnly? DateOfBirth,
    string? Gender,
    string? ApplicantEmail,
    string? ApplicantPhone,
    string AcademicSessionName,
    string? TargetClassName,
    string? TargetSectionName,
    string? TargetCourseName,
    string? TargetBatchName,
    string PrimaryGuardianName,
    string PrimaryGuardianRelationship,
    string PrimaryGuardianPhone,
    string? PrimaryGuardianEmail);

public sealed record AdmissionDecisionRequest(AdmissionStatus ToStatus, string? Remarks);

public sealed record EnrollAdmissionRequest(Guid? PrimaryGuardianLinkedUserId);
