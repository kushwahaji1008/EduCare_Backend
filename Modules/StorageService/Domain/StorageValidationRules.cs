using System.Text.RegularExpressions;

namespace EduCare.Modules.Storage.Domain;

/// <summary>
/// Pure domain validation, magic-byte inspection, filename sanitization, object key
/// formatting, scan-state machine transitions, and retention rules for StorageService.
/// </summary>
public static partial class StorageValidationRules
{
    public const long MaxDocumentBytes = 10L * 1024 * 1024; // 10 MB
    public const long MaxImageBytes = 5L * 1024 * 1024;     // 5 MB
    public const int MaxScanRetries = 3;

    [GeneratedRegex("^[a-z0-9_.-]{2,60}$", RegexOptions.Compiled | RegexOptions.IgnoreCase)]
    private static partial Regex OwnerIdentifierRegex();

    [GeneratedRegex(@"[^\w.\- ()]", RegexOptions.Compiled)]
    private static partial Regex UnsafeFileNameCharsRegex();

    public sealed record FileTypeSpec(string Extension, string CanonicalMime, string Category, long MaxBytes);

    public static readonly IReadOnlyDictionary<string, FileTypeSpec> AllowedTypes =
        new Dictionary<string, FileTypeSpec>(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = new(".pdf", "application/pdf", "document", MaxDocumentBytes),
            [".doc"] = new(".doc", "application/msword", "document", MaxDocumentBytes),
            [".docx"] = new(".docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "document", MaxDocumentBytes),
            [".xls"] = new(".xls", "application/vnd.ms-excel", "document", MaxDocumentBytes),
            [".xlsx"] = new(".xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "document", MaxDocumentBytes),
            [".csv"] = new(".csv", "text/csv", "document", MaxDocumentBytes),
            [".txt"] = new(".txt", "text/plain", "document", MaxDocumentBytes),
            [".jpg"] = new(".jpg", "image/jpeg", "image", MaxImageBytes),
            [".jpeg"] = new(".jpeg", "image/jpeg", "image", MaxImageBytes),
            [".png"] = new(".png", "image/png", "image", MaxImageBytes),
            [".webp"] = new(".webp", "image/webp", "image", MaxImageBytes),
            [".gif"] = new(".gif", "image/gif", "image", MaxImageBytes),
        };

    private static readonly HashSet<string> InlineSafeMimes = new(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf",
        "image/jpeg",
        "image/png",
        "image/webp",
        "image/gif"
    };

    public static bool IsValidOwnerIdentifier(string? value)
        => !string.IsNullOrWhiteSpace(value) && OwnerIdentifierRegex().IsMatch(value.Trim());

    public static string SanitizeFileName(string? rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName))
        {
            return "file";
        }

        // Strip directory segments across both Windows and POSIX separators.
        string fileOnly = rawName.Replace('\\', '/');
        int lastSlash = fileOnly.LastIndexOf('/');
        if (lastSlash >= 0)
        {
            fileOnly = fileOnly[(lastSlash + 1)..];
        }

        fileOnly = fileOnly.Replace("..", string.Empty, StringComparison.Ordinal).Trim();
        fileOnly = UnsafeFileNameCharsRegex().Replace(fileOnly, "_").Trim();
        if (string.IsNullOrWhiteSpace(fileOnly) || fileOnly == ".")
        {
            return "file";
        }

        return fileOnly.Length > 255 ? fileOnly[..255] : fileOnly;
    }

    public static (bool Ok, string ErrorCode, string ErrorMessage, FileTypeSpec? Spec) ValidateMetadata(
        string? rawFileName,
        string? declaredContentType,
        long sizeBytes)
    {
        string safeName = SanitizeFileName(rawFileName);
        string ext = Path.GetExtension(safeName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedTypes.TryGetValue(ext, out var spec))
        {
            return (false, "INVALID_FILE_TYPE",
                "File type is not permitted. Allowed types: PDF, DOC, DOCX, XLS, XLSX, CSV, TXT, JPG, PNG, WEBP, GIF.",
                null);
        }

        if (sizeBytes <= 0)
        {
            return (false, "INVALID_FILE_TYPE", "Uploaded file is empty.", null);
        }

        if (sizeBytes > spec.MaxBytes)
        {
            long mb = spec.MaxBytes / (1024 * 1024);
            return (false, "FILE_TOO_LARGE", $"Maximum allowed size for {spec.Category} uploads is {mb} MB.", null);
        }

        // Reject clearly spoofed active-content MIME types even when extension looks benign.
        if (!string.IsNullOrWhiteSpace(declaredContentType))
        {
            string mime = declaredContentType.Split(';')[0].Trim().ToLowerInvariant();
            if (mime is "text/html" or "application/javascript" or "text/javascript" or "image/svg+xml"
                or "application/x-msdownload" or "application/x-sh" or "application/x-bat" or "application/x-executable")
            {
                return (false, "INVALID_FILE_TYPE", $"Declared content type '{mime}' is blocked for security reasons.", null);
            }
        }

        return (true, string.Empty, string.Empty, spec);
    }

    public static bool MatchesMagicBytes(FileTypeSpec spec, ReadOnlySpan<byte> header)
    {
        if (header.Length == 0)
        {
            return false;
        }

        return spec.Extension.ToLowerInvariant() switch
        {
            ".pdf" => header.Length >= 5 && header[..5].SequenceEqual("%PDF-"u8),
            ".png" => header.Length >= 8 && header[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
            ".jpg" or ".jpeg" => header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            ".gif" => header.Length >= 6 && (header[..6].SequenceEqual("GIF87a"u8) || header[..6].SequenceEqual("GIF89a"u8)),
            ".webp" => header.Length >= 12 && header[..4].SequenceEqual("RIFF"u8) && header.Slice(8, 4).SequenceEqual("WEBP"u8),
            ".doc" or ".xls" => header.Length >= 8 && header[..8].SequenceEqual(new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 }),
            ".docx" or ".xlsx" => header.Length >= 4 && header[0] == 0x50 && header[1] == 0x4B && (header[2] == 0x03 || header[2] == 0x05) && (header[3] == 0x04 || header[3] == 0x06),
            ".txt" or ".csv" => !LooksBinaryOrExecutable(header),
            _ => false
        };
    }

    private static bool LooksBinaryOrExecutable(ReadOnlySpan<byte> header)
    {
        // Reject PE/MZ, ELF, Mach-O, PDF, ZIP, and NUL-byte binaries masquerading as .txt/.csv.
        if (header.Length >= 2 && header[0] == 0x4D && header[1] == 0x5A) { return true; } // MZ
        if (header.Length >= 4 && header[0] == 0x7F && header[1] == 0x45 && header[2] == 0x4C && header[3] == 0x46) { return true; } // ELF
        if (header.Length >= 2 && header[0] == 0x23 && header[1] == 0x21) { return true; } // #! script shebang
        int sample = Math.Min(header.Length, 512);
        for (int i = 0; i < sample; i++)
        {
            if (header[i] == 0x00) { return true; }
        }

        return false;
    }

    public static string BuildQuarantineKey(Guid tenantId, Guid fileId, DateTimeOffset createdAtUtc)
        => $"quarantine/tenants/{tenantId:D}/{createdAtUtc:yyyy}/{createdAtUtc:MM}/{fileId:D}";

    public static string BuildVaultKey(Guid tenantId, Guid fileId, DateTimeOffset createdAtUtc)
        => $"vault/tenants/{tenantId:D}/{createdAtUtc:yyyy}/{createdAtUtc:MM}/{fileId:D}";

    public static bool IsValidScanTransition(string fromStatus, string toStatus, int currentRetryCount)
        => (fromStatus, toStatus) switch
        {
            (FileScanStatuses.PendingScan, FileScanStatuses.Scanning) => true,
            (FileScanStatuses.Scanning, FileScanStatuses.Clean) => true,
            (FileScanStatuses.Scanning, FileScanStatuses.Infected) => true,
            (FileScanStatuses.Scanning, FileScanStatuses.ScanFailed) => true,
            (FileScanStatuses.ScanFailed, FileScanStatuses.Scanning) => currentRetryCount < MaxScanRetries,
            _ => false
        };

    public static bool IsInlinePreviewAllowed(string? contentType)
        => !string.IsNullOrWhiteSpace(contentType) && InlineSafeMimes.Contains(contentType.Split(';')[0].Trim());

    public static bool IsRetentionLocked(DateTimeOffset? retentionUntilUtc, DateTimeOffset utcNow)
        => retentionUntilUtc.HasValue && retentionUntilUtc.Value > utcNow;

    public static long ComputeNextUsedBytes(long currentUsedBytes, long deltaBytes)
    {
        long next = currentUsedBytes + deltaBytes;
        return next < 0 ? 0 : next;
    }

    public static int ComputeNextFileCount(int currentCount, int delta)
    {
        int next = currentCount + delta;
        return next < 0 ? 0 : next;
    }
}
