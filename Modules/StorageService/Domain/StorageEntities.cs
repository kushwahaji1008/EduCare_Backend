namespace EduCare.Modules.Storage.Domain;

public static class FileScanStatuses
{
    public const string PendingScan = "pending_scan";
    public const string Scanning = "scanning";
    public const string Clean = "clean";
    public const string Infected = "infected";
    public const string ScanFailed = "scan_failed";
}

public sealed class StoredFile
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid? BranchId { get; set; }
    public string OwnerModule { get; set; } = string.Empty;
    public string OwnerEntityType { get; set; } = string.Empty;
    public Guid? OwnerEntityId { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string StorageKey { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string Sha256Checksum { get; set; } = string.Empty;
    public string ScanStatus { get; set; } = FileScanStatuses.PendingScan;
    public string? ScanEngine { get; set; }
    public string? ScanDetails { get; set; }
    public DateTimeOffset? ScannedAtUtc { get; set; }
    public int ScanRetryCount { get; set; }
    public DateTimeOffset? NextScanAttemptAtUtc { get; set; }
    public Guid UploadedBy { get; set; }
    public DateTimeOffset? RetentionUntilUtc { get; set; }
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAtUtc { get; set; }
    public Guid? DeletedBy { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class TenantStorageUsage
{
    public Guid TenantId { get; init; }
    public long UsedBytes { get; set; }
    public int FileCount { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
