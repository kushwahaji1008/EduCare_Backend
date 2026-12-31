using EduCare.BuildingBlocks.Domain.Exceptions;

namespace EduCare.BuildingBlocks.Application.Storage;

/// <summary>
/// Strict upload validation enforcing size, extension allowlist, MIME match, and
/// magic-byte file signature checks (SEC-FILE-001). Rejects SVG/HTML/JS/executables
/// and disguised polyglot files.
/// </summary>
public static class FileUploadValidator
{
    public const long MaxDocumentBytes = 10 * 1024 * 1024; // 10 MB

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".png", ".jpg", ".jpeg", ".webp"
    };

    private static readonly Dictionary<string, string> ExtensionToMime = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".webp"] = "image/webp"
    };

    public static async Task<ValidatedFileInfo> ValidateAsync(
        Stream stream,
        string originalFileName,
        string declaredContentType,
        long maxBytes = MaxDocumentBytes,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(originalFileName))
        {
            throw new DomainException("FILE_NAME_REQUIRED", "A file name is required.");
        }

        string baseName = Path.GetFileName(originalFileName).Trim();
        if (baseName.Contains("..", StringComparison.Ordinal) || baseName.Contains('\0', StringComparison.Ordinal))
        {
            throw new DomainException("FILE_NAME_INVALID", "File name contains invalid path characters.");
        }

        string ext = Path.GetExtension(baseName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext))
        {
            throw new DomainException(
                "FILE_TYPE_NOT_ALLOWED",
                "Only PDF, PNG, JPEG, and WebP documents are accepted.");
        }

        if (stream.CanSeek && stream.Length == 0)
        {
            throw new DomainException("FILE_EMPTY", "Uploaded file cannot be empty.");
        }

        if (stream.CanSeek && stream.Length > maxBytes)
        {
            throw new DomainException("FILE_TOO_LARGE", $"File exceeds the maximum allowed size of {maxBytes / (1024 * 1024)} MB.");
        }

        byte[] header = new byte[12];
        if (stream.CanSeek)
        {
            stream.Position = 0;
        }

        int read = await stream.ReadAsync(header.AsMemory(0, header.Length), cancellationToken);
        if (stream.CanSeek)
        {
            stream.Position = 0;
        }

        if (!MatchesMagicBytes(ext, header.AsSpan(0, read)))
        {
            throw new DomainException(
                "FILE_SIGNATURE_MISMATCH",
                "File content signature does not match the declared file extension.");
        }

        string expectedMime = ExtensionToMime[ext];
        string safeDeclared = (declaredContentType ?? string.Empty).Split(';', 2)[0].Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(safeDeclared)
            && !string.Equals(safeDeclared, expectedMime, StringComparison.Ordinal)
            && !(ext is ".jpg" or ".jpeg" && safeDeclared == "image/jpg"))
        {
            throw new DomainException(
                "FILE_MIME_MISMATCH",
                $"Declared content type '{safeDeclared}' does not match '{expectedMime}'.");
        }

        long length = stream.CanSeek ? stream.Length : read;
        string sanitized = string.Concat(baseName.Take(120).Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_'));
        return new ValidatedFileInfo(ext, expectedMime, length, sanitized);
    }

    private static bool MatchesMagicBytes(string extension, ReadOnlySpan<byte> header) => extension switch
    {
        // %PDF-
        ".pdf" => header.Length >= 5
            && header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46 && header[4] == 0x2D,
        // \x89PNG\r\n\x1a\n
        ".png" => header.Length >= 8
            && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
            && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A,
        // FF D8 FF
        ".jpg" or ".jpeg" => header.Length >= 3
            && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
        // RIFF....WEBP
        ".webp" => header.Length >= 12
            && header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46
            && header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50,
        _ => false
    };
}
