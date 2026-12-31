using System.Text.Json.Serialization;
using EduCare.Modules.Students.Contracts;

namespace EduCare.Modules.Students.Domain;

public sealed class Student
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid? AdmissionId { get; set; }
    public Guid? LinkedUserId { get; set; }
    public string AdmissionNumber { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? PhotoObjectKey { get; set; }
    public string? RollNumber { get; set; }
    public StudentStatus Status { get; set; } = StudentStatus.Active;
    public DateTimeOffset EnrolledAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    public StudentProfile? Profile { get; set; }
    public ICollection<StudentGuardian> Guardians { get; init; } = [];
    public ICollection<Enrollment> Enrollments { get; init; } = [];
    public ICollection<StudentTransfer> Transfers { get; init; } = [];
    public ICollection<StudentNote> Notes { get; init; } = [];
    public ICollection<StudentDocument> Documents { get; init; } = [];
}

public sealed class StudentProfile
{
    public Guid TenantId { get; set; }
    public Guid StudentId { get; init; }
    public DateOnly? DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public string? BloodGroup { get; set; }
    public string? AddressLine { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? PostalCode { get; set; }
    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactPhone { get; set; }
    public string? MedicalNotes { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    [JsonIgnore]
    public Student? Student { get; set; }
}

public sealed class Guardian
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid? LinkedUserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Occupation { get; set; }
    public string? AddressLine { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class StudentGuardian
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid StudentId { get; set; }
    public Guid GuardianId { get; set; }
    public GuardianRelationshipType RelationshipType { get; set; } = GuardianRelationshipType.Father;
    public bool IsPrimary { get; set; }
    public bool IsActive { get; set; } = true;
    public bool CanViewAttendance { get; set; } = true;
    public bool CanViewFees { get; set; } = true;
    public bool CanViewResults { get; set; } = true;
    public bool CanReceiveNotifications { get; set; } = true;
    public bool IsAuthorizedPickup { get; set; }
    public DateTimeOffset LinkedAtUtc { get; set; }

    [JsonIgnore]
    public Student? Student { get; set; }
    public Guardian? Guardian { get; set; }
}

public sealed class Enrollment
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid StudentId { get; set; }
    public string AcademicSessionName { get; set; } = string.Empty;
    public string? ClassName { get; set; }
    public string? SectionName { get; set; }
    public string? CourseName { get; set; }
    public string? BatchName { get; set; }
    public string? RollNumber { get; set; }
    public bool IsCurrent { get; set; } = true;
    public DateTimeOffset StartDateUtc { get; set; }
    public DateTimeOffset? EndDateUtc { get; set; }

    [JsonIgnore]
    public Student? Student { get; set; }
}

public sealed class StudentTransfer
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid StudentId { get; set; }
    public string TransferType { get; set; } = string.Empty; // Promotion, BatchChange, BranchTransfer, Withdrawal, ReAdmission, Alumni
    public Guid? FromBranchId { get; set; }
    public Guid? ToBranchId { get; set; }
    public string? FromGroup { get; set; }
    public string? ToGroup { get; set; }
    public string Reason { get; set; } = string.Empty;
    public Guid ActorUserId { get; set; }
    public DateTimeOffset EffectiveAtUtc { get; set; }

    [JsonIgnore]
    public Student? Student { get; set; }
}

public sealed class StudentNote
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid StudentId { get; set; }
    public string Category { get; set; } = "general";
    public string Content { get; set; } = string.Empty;
    public bool IsConfidential { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }

    [JsonIgnore]
    public Student? Student { get; set; }
}

public sealed class StudentLifecycleHistory
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid StudentId { get; set; }
    public string PreviousStatus { get; set; } = string.Empty;
    public string NewStatus { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public DateTimeOffset EffectiveAtUtc { get; set; }
    public Guid PerformedByUserId { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }

    [JsonIgnore]
    public Student? Student { get; set; }
}

public sealed class StudentImportJob
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string Status { get; set; } = "validation_completed"; // validation_completed, importing, completed, partially_completed, failed, cancelled
    public int TotalRows { get; set; }
    public int ValidRows { get; set; }
    public int InvalidRows { get; set; }
    public int ImportedRows { get; set; }
    public int FailedRows { get; set; }
    public string? StagedRowsJson { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
}

public sealed class StudentImportError
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid ImportJobId { get; set; }
    public int RowNumber { get; set; }
    public string ColumnName { get; set; } = string.Empty;
    public string ErrorCode { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class StudentDocument
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid StudentId { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string StorageObjectKey { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string Sha256Checksum { get; set; } = string.Empty;
    public string ScanStatus { get; set; } = "PendingScan";
    public DateTimeOffset? RetentionUntilUtc { get; set; }
    public Guid UploadedByUserId { get; set; }
    public DateTimeOffset UploadedAtUtc { get; set; }

    [JsonIgnore]
    public Student? Student { get; set; }
}
