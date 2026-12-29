using EduCore.BuildingBlocks.Application.Pagination;
using EduCore.BuildingBlocks.Application.Storage;
using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.BuildingBlocks.Domain.Exceptions;
using EduCore.Modules.Students.Contracts;
using EduCore.Modules.Students.Domain;
using EduCore.Modules.Students.Persistence;

namespace EduCore.Modules.Students.Models;

public sealed record UpdateStudentProfileRequest(
    DateOnly? DateOfBirth, string? Gender, string? BloodGroup, string? AddressLine,
    string? City, string? State, string? PostalCode, string? EmergencyContactName, string? EmergencyContactPhone, string? MedicalNotes);

public sealed record AddGuardianLinkRequest(
    string FullName, string Phone, string? Email, Guid? LinkedUserId, GuardianRelationshipType RelationshipType,
    bool IsPrimary, bool CanViewAttendance, bool CanViewFees, bool CanViewResults, bool CanReceiveNotifications, bool IsAuthorizedPickup);

public sealed record StudentTransferRequest(
    string TransferType, Guid? ToBranchId, string? NewClassName, string? NewSectionName, string? NewBatchName,
    StudentStatus NewStatus, string Reason);

public sealed record AddStudentNoteRequest(string Category, string Content, bool IsConfidential);
