namespace EduCore.BuildingBlocks.Application.Storage;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    public string? Endpoint { get; set; }
    public string? Region { get; set; }
    public string? BucketName { get; set; }
    public string? AccessKeyId { get; set; }
    public string? SecretAccessKey { get; set; }
    public bool ForcePathStyle { get; set; } = true;
    public int PresignedUrlExpiryMinutes { get; set; } = 5;
}

public sealed record StoredObjectDescriptor(
    string ObjectKey,
    string ContentType,
    long SizeBytes,
    string Sha256Checksum);

public interface IObjectStorageService
{
    Task<StoredObjectDescriptor> PutPrivateObjectAsync(
        Guid tenantId,
        string category,
        string fileExtension,
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default);

    Task<Uri> CreatePresignedDownloadUrlAsync(
        Guid tenantId,
        string objectKey,
        TimeSpan? validFor = null,
        CancellationToken cancellationToken = default);

    Task DeleteObjectAsync(
        Guid tenantId,
        string objectKey,
        CancellationToken cancellationToken = default);
}

public sealed record ValidatedFileInfo(
    string SafeExtension,
    string ContentType,
    long SizeBytes,
    string OriginalFileNameSanitized);

public enum MalwareScanStatus
{
    PendingScan = 0,
    Clean = 1,
    Infected = 2,
    ScanUnavailable = 3
}

public sealed record MalwareScanResult(
    MalwareScanStatus Status,
    string EngineName,
    string? SignatureName,
    DateTimeOffset ScannedAtUtc);

public interface IMalwareScanner
{
    Task<MalwareScanResult> ScanAsync(Stream content, string fileName, CancellationToken cancellationToken = default);
}
