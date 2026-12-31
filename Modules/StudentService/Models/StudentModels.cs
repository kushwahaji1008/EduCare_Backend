using EduCare.Modules.Students.Contracts;

namespace EduCare.Modules.Students.Models;

public sealed record CreateStudentRequest(
    Guid BranchId,
    string AdmissionNumber,
    string FirstName,
    string LastName,
    string? Email = null,
    string? Phone = null,
    string? RollNumber = null,
    DateOnly? DateOfBirth = null,
    string? Gender = null,
    string? BloodGroup = null,
    string? AddressLine = null,
    string? AcademicSessionName = null,
    string? ClassName = null,
    string? SectionName = null,
    string? CourseName = null,
    string? BatchName = null,
    string? GuardianName = null,
    string? GuardianPhone = null,
    string? GuardianEmail = null,
    GuardianRelationshipType? GuardianRelationship = null);

public sealed record UpdateStudentRequest(
    string FirstName,
    string LastName,
    string? Email = null,
    string? Phone = null,
    string? RollNumber = null,
    string? PhotoObjectKey = null);

public sealed record ChangeStudentStatusRequest(
    StudentStatus Status,
    string Reason,
    DateOnly? EffectiveDate = null);

public sealed record PromoteStudentRequest(
    string TargetSessionName,
    string? TargetClassName = null,
    string? TargetSectionName = null,
    string? TargetCourseName = null,
    string? TargetBatchName = null,
    Guid? TargetBranchId = null,
    string? RollNumber = null,
    string? Reason = null);

public sealed record UpdateGuardianLinkRequest(
    GuardianRelationshipType RelationshipType,
    bool IsPrimary,
    bool CanViewAttendance,
    bool CanViewFees,
    bool CanViewResults,
    bool CanReceiveNotifications,
    bool IsAuthorizedPickup);

public sealed record UpdateStudentNoteRequest(
    string Category,
    string Content,
    bool IsConfidential);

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
