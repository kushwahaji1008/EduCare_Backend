using System.Security.Cryptography;
using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Pagination;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Application.Storage;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Domain.Exceptions;
using EduCare.BuildingBlocks.Infrastructure.Storage;
using EduCare.Modules.Storage.Domain;
using EduCare.Modules.Storage.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace EduCare.Modules.Storage.Services;

public sealed class FileVaultAppService(
    StorageDbContext db,
    StorageQuotaService quotaService,
    IObjectStorageService objectStorage,
    IAuthorizationPolicyContext authz,
    IAuditEventRecorder audit,
    IClock clock,
    IServiceProvider serviceProvider)
{
    private static readonly TimeSpan TicketTtl = TimeSpan.FromSeconds(120);
    private sealed record CachedDownloadTicket(Guid TenantId, Guid FileId, string StorageKey, string FileName, string ContentType, bool Inline);

    private static string TicketRedisKey(string rawTicket)
    {
        byte[] hash = SHA256.HashData(global::System.Text.Encoding.UTF8.GetBytes(rawTicket));
        return $"file:ticket:{Convert.ToHexStringLower(hash)}";
    }

    private (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) Authorize(string permissionCode)
    {
        var session = authz.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA required", "Enroll TOTP MFA before accessing files.")); }
        if (session.IsPlatformMode || !session.ActiveTenantId.HasValue) { return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant.")); }
        if (!authz.HasPermission(permissionCode)) { return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'.")); }
        return (session, null);
    }

    public async Task<ServiceOutcome> UploadAsync(
        IFormFile? file,
        string? ownerModule,
        string? ownerEntityType,
        Guid? ownerEntityId,
        DateTimeOffset? retentionUntilUtc,
        string correlationId,
        CancellationToken cancellationToken)
    {
        var (session, authErr) = Authorize(PermissionCodes.StorageUpload);
        if (authErr is not null || session is null) { return authErr!; }

        if (file is null || file.Length <= 0)
        {
            return ServiceOutcome.Fail(400, "INVALID_FILE_TYPE", "Missing file", "Provide a non-empty file in the 'file' form field.");
        }

        if (!StorageValidationRules.IsValidOwnerIdentifier(ownerModule) || !StorageValidationRules.IsValidOwnerIdentifier(ownerEntityType))
        {
            return ServiceOutcome.Fail(400, "INVALID_OWNER", "Invalid owner metadata", "Provide valid ownerModule and ownerEntityType identifiers.");
        }

        var (ok, errCode, errMsg, spec) = StorageValidationRules.ValidateMetadata(file.FileName, file.ContentType, file.Length);
        if (!ok || spec is null)
        {
            int status = errCode == "FILE_TOO_LARGE" ? 413 : 400;
            return ServiceOutcome.Fail(status, errCode, "File rejected", errMsg);
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        string safeName = StorageValidationRules.SanitizeFileName(file.FileName);
        string tempPath = Path.Combine(Path.GetTempPath(), $"educare-up-{Guid.NewGuid():N}.tmp");

        try
        {
            // Stream into bounded temp file while computing SHA-256 and verifying magic bytes.
            long totalBytes = 0;
            byte[] header = new byte[Math.Min(512, (int)Math.Min(file.Length, 512))];
            int headerFilled = 0;
            using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

            await using (var src = file.OpenReadStream())
            await using (var dst = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                byte[] buffer = new byte[81920];
                int read;
                while ((read = await src.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    totalBytes += read;
                    if (totalBytes > spec.MaxBytes)
                    {
                        long mb = spec.MaxBytes / (1024 * 1024);
                        return ServiceOutcome.Fail(413, "FILE_TOO_LARGE", "File too large", $"Maximum allowed size for {spec.Category} uploads is {mb} MB.");
                    }

                    if (headerFilled < header.Length)
                    {
                        int toCopy = Math.Min(read, header.Length - headerFilled);
                        buffer.AsSpan(0, toCopy).CopyTo(header.AsSpan(headerFilled));
                        headerFilled += toCopy;
                    }

                    sha.AppendData(buffer, 0, read);
                    await dst.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
            }

            if (!StorageValidationRules.MatchesMagicBytes(spec, header.AsSpan(0, headerFilled)))
            {
                return ServiceOutcome.Fail(400, "INVALID_FILE_TYPE", "File signature mismatch",
                    "The uploaded file's binary contents do not match its extension or permitted format.");
            }

            string sha256Hex = Convert.ToHexStringLower(sha.GetHashAndReset());

            bool reserved = await quotaService.TryReserveAsync(tenantId, totalBytes, cancellationToken);
            if (!reserved)
            {
                return ServiceOutcome.Fail(403, "PLAN_LIMIT_REACHED", "Storage quota exceeded",
                    "This upload exceeds your institution's storage quota. Delete unused files or upgrade your plan.");
            }

            Guid fileId = Guid.CreateVersion7();
            DateTimeOffset now = clock.UtcNow;
            string quarantineKey = StorageValidationRules.BuildQuarantineKey(tenantId, fileId, now);

            if (objectStorage is not S3ObjectStorageService s3)
            {
                await quotaService.ReleaseAsync(tenantId, totalBytes, cancellationToken);
                return ServiceOutcome.Fail(503, "STORAGE_UNAVAILABLE", "Storage unavailable", "Configured object storage provider does not support quarantine uploads.");
            }

            try
            {
                await using var uploadStream = new FileStream(tempPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
                await s3.PutAtExactKeyAsync(tenantId, quarantineKey, uploadStream, spec.CanonicalMime, sha256Hex, cancellationToken);
            }
            catch (ConfigurationMissingException ex)
            {
                await quotaService.ReleaseAsync(tenantId, totalBytes, cancellationToken);
                return ServiceOutcome.Fail(503, "STORAGE_NOT_CONFIGURED", "Object storage not configured", ex.Message);
            }
            catch
            {
                await quotaService.ReleaseAsync(tenantId, totalBytes, cancellationToken);
                throw;
            }

            var entity = new StoredFile
            {
                Id = fileId,
                TenantId = tenantId,
                BranchId = session.ActiveBranchId,
                OwnerModule = ownerModule!.Trim().ToLowerInvariant(),
                OwnerEntityType = ownerEntityType!.Trim().ToLowerInvariant(),
                OwnerEntityId = ownerEntityId,
                OriginalFileName = safeName,
                StorageKey = quarantineKey,
                ContentType = spec.CanonicalMime,
                SizeBytes = totalBytes,
                Sha256Checksum = sha256Hex,
                ScanStatus = FileScanStatuses.PendingScan,
                ScanRetryCount = 0,
                UploadedBy = session.UserId,
                RetentionUntilUtc = retentionUntilUtc,
                IsDeleted = false,
                CreatedAtUtc = now
            };

            try
            {
                await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
                db.StoredFiles.Add(entity);
                await db.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);
            }
            catch
            {
                try { await objectStorage.DeleteObjectAsync(tenantId, quarantineKey, CancellationToken.None); } catch { /* Best-effort orphan cleanup */ }
                await quotaService.ReleaseAsync(tenantId, totalBytes, CancellationToken.None);
                throw;
            }

            await audit.RecordAsync(tenantId, session.ActiveBranchId, session.UserId, "user",
                "storage.file_uploaded", "stored_file", entity.Id.ToString("D"),
                "succeeded", $"{entity.OwnerModule}/{entity.OwnerEntityType}", correlationId, null,
                JsonSerializer.Serialize(new { entity.OriginalFileName, entity.ContentType, entity.SizeBytes, entity.ScanStatus }),
                cancellationToken: cancellationToken);

            return ServiceOutcome.Created($"/api/v1/files/{entity.Id}", new
            {
                fileId = entity.Id,
                originalFileName = entity.OriginalFileName,
                ownerModule = entity.OwnerModule,
                ownerEntityType = entity.OwnerEntityType,
                ownerEntityId = entity.OwnerEntityId,
                contentType = entity.ContentType,
                sizeBytes = entity.SizeBytes,
                scanStatus = entity.ScanStatus,
                createdAtUtc = entity.CreatedAtUtc
            });
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try { File.Delete(tempPath); } catch { /* OS temp cleanup */ }
            }
        }
    }

    public async Task<ServiceOutcome> ListFilesAsync(
        int? page,
        int? pageSize,
        string? ownerModule,
        string? ownerEntityType,
        Guid? ownerEntityId,
        string? scanStatus,
        CancellationToken cancellationToken)
    {
        var (session, authErr) = Authorize(PermissionCodes.StorageRead);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        var paging = PageRequest.CreateClamped(page, pageSize);

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var q = db.StoredFiles.AsNoTracking().Where(f => f.TenantId == tenantId && !f.IsDeleted);
        if (!string.IsNullOrWhiteSpace(ownerModule))
        {
            string mod = ownerModule.Trim().ToLowerInvariant();
            q = q.Where(f => f.OwnerModule == mod);
        }
        if (!string.IsNullOrWhiteSpace(ownerEntityType))
        {
            string ent = ownerEntityType.Trim().ToLowerInvariant();
            q = q.Where(f => f.OwnerEntityType == ent);
        }
        if (ownerEntityId.HasValue) { q = q.Where(f => f.OwnerEntityId == ownerEntityId.Value); }
        if (!string.IsNullOrWhiteSpace(scanStatus))
        {
            string st = scanStatus.Trim().ToLowerInvariant();
            q = q.Where(f => f.ScanStatus == st);
        }

        long total = await q.LongCountAsync(cancellationToken);
        var items = await q.OrderByDescending(f => f.CreatedAtUtc)
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .Select(f => new
            {
                fileId = f.Id,
                f.BranchId,
                f.OwnerModule,
                f.OwnerEntityType,
                f.OwnerEntityId,
                f.OriginalFileName,
                f.ContentType,
                f.SizeBytes,
                f.ScanStatus,
                f.ScanEngine,
                f.ScannedAtUtc,
                f.ScanRetryCount,
                f.RetentionUntilUtc,
                f.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);

        return ServiceOutcome.Ok(new PagedResponse<object>(items, paging.Page, paging.PageSize, total));
    }

    public async Task<ServiceOutcome> GetFileMetadataAsync(Guid fileId, CancellationToken cancellationToken)
    {
        var (session, authErr) = Authorize(PermissionCodes.StorageRead);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var file = await db.StoredFiles.AsNoTracking()
            .FirstOrDefaultAsync(f => f.TenantId == tenantId && f.Id == fileId && !f.IsDeleted, cancellationToken);
        if (file is null)
        {
            return ServiceOutcome.Fail(404, "FILE_NOT_FOUND", "Not found", "File not found.");
        }

        // Never expose physical StorageKey or raw malware signature diagnostics to ordinary users.
        return ServiceOutcome.Ok(new
        {
            fileId = file.Id,
            file.BranchId,
            file.OwnerModule,
            file.OwnerEntityType,
            file.OwnerEntityId,
            file.OriginalFileName,
            file.ContentType,
            file.SizeBytes,
            file.Sha256Checksum,
            file.ScanStatus,
            file.ScanEngine,
            file.ScannedAtUtc,
            file.ScanRetryCount,
            file.RetentionUntilUtc,
            file.UploadedBy,
            file.CreatedAtUtc
        });
    }

    public async Task<ServiceOutcome> IssueDownloadTicketAsync(
        Guid fileId,
        bool inline,
        string correlationId,
        CancellationToken cancellationToken)
    {
        var (session, authErr) = Authorize(PermissionCodes.StorageRead);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var file = await db.StoredFiles.AsNoTracking()
            .FirstOrDefaultAsync(f => f.TenantId == tenantId && f.Id == fileId && !f.IsDeleted, cancellationToken);
        if (file is null)
        {
            await audit.RecordAsync(tenantId, session.ActiveBranchId, session.UserId, "user",
                "storage.unauthorized_file_access", "stored_file", fileId.ToString("D"),
                "denied", "file_not_found_or_cross_tenant", correlationId, null, cancellationToken: cancellationToken);
            return ServiceOutcome.Fail(404, "FILE_NOT_FOUND", "Not found", "File not found.");
        }

        if (!string.Equals(file.ScanStatus, FileScanStatuses.Clean, StringComparison.Ordinal))
        {
            return ServiceOutcome.Fail(403, "FILE_NOT_CLEAN", "File unavailable for download",
                file.ScanStatus == FileScanStatuses.Infected
                    ? "This file was blocked by malware scanning and cannot be downloaded."
                    : $"File scan status is '{file.ScanStatus}'. Only verified clean files can be downloaded.");
        }

        var redis = serviceProvider.GetService<IConnectionMultiplexer>();
        if (redis is null)
        {
            return ServiceOutcome.Fail(503, "REDIS_UNAVAILABLE", "Ticket service unavailable",
                "Single-use download tickets require Redis, which is currently unavailable.");
        }

        bool allowInline = inline && StorageValidationRules.IsInlinePreviewAllowed(file.ContentType);
        byte[] ticketBytes = RandomNumberGenerator.GetBytes(32);
        string rawTicket = Convert.ToBase64String(ticketBytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        DateTimeOffset expiresAt = clock.UtcNow.Add(TicketTtl);

        var payload = new CachedDownloadTicket(file.TenantId, file.Id, file.StorageKey, file.OriginalFileName, file.ContentType, allowInline);
        string json = JsonSerializer.Serialize(payload);
        await redis.GetDatabase().StringSetAsync(TicketRedisKey(rawTicket), json, TicketTtl);

        await audit.RecordAsync(tenantId, session.ActiveBranchId, session.UserId, "user",
            "storage.download_ticket_issued", "stored_file", file.Id.ToString("D"),
            "succeeded", allowInline ? "inline" : "attachment", correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new
        {
            fileId = file.Id,
            downloadUrl = $"/api/v1/files/download/{rawTicket}",
            expiresAtUtc = expiresAt
        });
    }

    public async Task<(Stream? Stream, string? ContentType, string? ContentDisposition, ServiceOutcome? Error)>
        ConsumeAndOpenDownloadAsync(string rawTicket, CancellationToken cancellationToken)
    {
        var (session, authErr) = Authorize(PermissionCodes.StorageRead);
        if (authErr is not null || session is null) { return (null, null, null, authErr); }

        if (string.IsNullOrWhiteSpace(rawTicket) || rawTicket.Length < 20)
        {
            return (null, null, null, ServiceOutcome.Fail(404, "TICKET_EXPIRED", "Invalid or expired ticket", "Download ticket is invalid or expired."));
        }

        var redis = serviceProvider.GetService<IConnectionMultiplexer>();
        if (redis is null)
        {
            return (null, null, null, ServiceOutcome.Fail(503, "REDIS_UNAVAILABLE", "Ticket service unavailable", "Download tickets require Redis."));
        }

        // Atomic single-use consume (Redis GETDEL): prevents replay attacks!
        RedisValue rawJson = await redis.GetDatabase().StringGetDeleteAsync(TicketRedisKey(rawTicket));
        if (rawJson.IsNullOrEmpty)
        {
            return (null, null, null, ServiceOutcome.Fail(404, "TICKET_EXPIRED", "Ticket expired or already used",
                "This download ticket has expired or was already consumed. Request a fresh ticket."));
        }

        CachedDownloadTicket? ticket;
        try { ticket = JsonSerializer.Deserialize<CachedDownloadTicket>(rawJson.ToString()); }
        catch { return (null, null, null, ServiceOutcome.Fail(404, "TICKET_EXPIRED", "Invalid ticket", "Download ticket could not be decoded.")); }

        Guid tenantId = session.ActiveTenantId!.Value;
        if (ticket is null || ticket.TenantId != tenantId)
        {
            return (null, null, null, ServiceOutcome.Fail(404, "TICKET_EXPIRED", "Access denied", "Download ticket does not belong to the active institution."));
        }

        if (objectStorage is not S3ObjectStorageService s3)
        {
            return (null, null, null, ServiceOutcome.Fail(503, "STORAGE_UNAVAILABLE", "Storage unavailable", "Object storage provider does not support streaming."));
        }

        var (stream, _, _) = await s3.GetObjectStreamAsync(tenantId, ticket.StorageKey, cancellationToken);
        string safeFileName = StorageValidationRules.SanitizeFileName(ticket.FileName).Replace("\"", string.Empty, StringComparison.Ordinal);
        string dispositionType = ticket.Inline && StorageValidationRules.IsInlinePreviewAllowed(ticket.ContentType) ? "inline" : "attachment";
        string disposition = $"{dispositionType}; filename=\"{safeFileName}\"";
        return (stream, ticket.ContentType, disposition, null);
    }

    public async Task<ServiceOutcome> DeleteAsync(Guid fileId, string correlationId, CancellationToken cancellationToken)
    {
        var (session, authErr) = Authorize(PermissionCodes.StorageManage);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var file = await db.StoredFiles.FirstOrDefaultAsync(f => f.TenantId == tenantId && f.Id == fileId && !f.IsDeleted, cancellationToken);
        if (file is null)
        {
            return ServiceOutcome.Fail(404, "FILE_NOT_FOUND", "Not found", "File not found.");
        }

        if (StorageValidationRules.IsRetentionLocked(file.RetentionUntilUtc, now))
        {
            await audit.RecordAsync(tenantId, session.ActiveBranchId, session.UserId, "user",
                "storage.retention_delete_blocked", "stored_file", file.Id.ToString("D"),
                "denied", $"retained_until={file.RetentionUntilUtc:O}", correlationId, null, cancellationToken: cancellationToken);
            return ServiceOutcome.Fail(409, "RETENTION_LOCKED", "Retention lock active",
                $"This file is locked by retention policy until {file.RetentionUntilUtc:yyyy-MM-dd HH:mm} UTC and cannot be deleted yet.");
        }

        file.IsDeleted = true;
        file.DeletedAtUtc = now;
        file.DeletedBy = session.UserId;
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await quotaService.ReleaseAsync(tenantId, file.SizeBytes, cancellationToken);

        await audit.RecordAsync(tenantId, session.ActiveBranchId, session.UserId, "user",
            "storage.file_deleted", "stored_file", file.Id.ToString("D"),
            "succeeded", file.OriginalFileName, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new { deleted = true, fileId });
    }

    public async Task<ServiceOutcome> RetryScanAsync(Guid fileId, string correlationId, CancellationToken cancellationToken)
    {
        var (session, authErr) = Authorize(PermissionCodes.StorageManage);
        if (authErr is not null || session is null) { return authErr!; }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var file = await db.StoredFiles.FirstOrDefaultAsync(f => f.TenantId == tenantId && f.Id == fileId && !f.IsDeleted, cancellationToken);
        if (file is null) { return ServiceOutcome.Fail(404, "FILE_NOT_FOUND", "Not found", "File not found."); }
        if (file.ScanStatus != FileScanStatuses.ScanFailed)
        {
            return ServiceOutcome.Fail(409, "INVALID_SCAN_STATE", "Not retryable", $"Only files in 'scan_failed' status can be manually retried (current: '{file.ScanStatus}').");
        }

        file.ScanStatus = FileScanStatuses.PendingScan;
        file.ScanRetryCount = 0;
        file.NextScanAttemptAtUtc = null;
        file.ScanDetails = "Manual retry requested by administrator.";
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(tenantId, session.ActiveBranchId, session.UserId, "user",
            "storage.scan_retry_requested", "stored_file", file.Id.ToString("D"),
            "succeeded", null, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new { fileId, scanStatus = file.ScanStatus });
    }

    public async Task<ServiceOutcome> GetUsageAsync(CancellationToken cancellationToken)
    {
        var (session, authErr) = Authorize(PermissionCodes.StorageRead);
        if (authErr is not null || session is null) { return authErr!; }

        var snapshot = await quotaService.GetUsageSnapshotAsync(session.ActiveTenantId!.Value, cancellationToken);
        return ServiceOutcome.Ok(snapshot);
    }
}
