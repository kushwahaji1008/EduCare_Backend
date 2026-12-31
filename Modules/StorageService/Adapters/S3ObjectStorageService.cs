using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using EduCare.BuildingBlocks.Application.Storage;
using EduCare.BuildingBlocks.Domain.Exceptions;

namespace EduCare.BuildingBlocks.Infrastructure.Storage;

/// <summary>
/// Real S3-compatible private object storage adapter (AWS S3, Cloudflare R2, MinIO).
/// Fails loudly with a clear configuration error listing required .env keys when
/// credentials are absent (zero fake local-memory storage fallbacks).
/// Enforces tenant-prefixed server-generated keys and short-lived presigned URLs (SEC-FILE-002).
/// </summary>
public sealed partial class S3ObjectStorageService : IObjectStorageService, IDisposable
{
    private readonly StorageOptions _options;
    private readonly Lazy<AmazonS3Client> _clientFactory;

    [GeneratedRegex("^[a-z0-9-]+$", RegexOptions.Compiled)]
    private static partial Regex SafeCategoryRegex();

    [GeneratedRegex("^\\.[a-z0-9]{1,10}$", RegexOptions.Compiled)]
    private static partial Regex SafeExtensionRegex();

    public S3ObjectStorageService(StorageOptions options)
    {
        _options = options;
        _clientFactory = new Lazy<AmazonS3Client>(CreateClient);
    }

    public static void ValidateOptions(StorageOptions options)
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(options.BucketName))
        {
            missing.Add("Storage__BucketName");
        }

        if (string.IsNullOrWhiteSpace(options.AccessKeyId))
        {
            missing.Add("Storage__AccessKeyId");
        }

        if (string.IsNullOrWhiteSpace(options.SecretAccessKey))
        {
            missing.Add("Storage__SecretAccessKey");
        }

        if (string.IsNullOrWhiteSpace(options.Region) && string.IsNullOrWhiteSpace(options.Endpoint))
        {
            missing.Add("Storage__Region or Storage__Endpoint");
        }

        if (missing.Count > 0)
        {
            throw new ConfigurationMissingException(
                StorageOptions.SectionName,
                $"S3-compatible object storage is not configured. Missing required environment variables: {string.Join(", ", missing)}. See .env.example.");
        }
    }

    public async Task<StoredObjectDescriptor> PutPrivateObjectAsync(
        Guid tenantId,
        string category,
        string fileExtension,
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty)
        {
            throw new TenantContextMissingException();
        }

        string safeCategory = (category ?? string.Empty).Trim().ToLowerInvariant();
        if (!SafeCategoryRegex().IsMatch(safeCategory))
        {
            throw new DomainException("STORAGE_INVALID_CATEGORY", "Storage category contains invalid characters.");
        }

        string safeExt = (fileExtension ?? string.Empty).Trim().ToLowerInvariant();
        if (!SafeExtensionRegex().IsMatch(safeExt))
        {
            throw new DomainException("STORAGE_INVALID_EXTENSION", "File extension must be alphanumeric (e.g., '.pdf').");
        }

        var client = _clientFactory.Value;

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        buffer.Position = 0;

        byte[] hashBytes = await SHA256.HashDataAsync(buffer, cancellationToken);
        string sha256Hex = Convert.ToHexStringLower(hashBytes);
        buffer.Position = 0;

        string objectKey = $"tenants/{tenantId:N}/{safeCategory}/{Guid.CreateVersion7():N}{safeExt}";

        var request = new PutObjectRequest
        {
            BucketName = _options.BucketName!,
            Key = objectKey,
            InputStream = buffer,
            ContentType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType,
            CannedACL = S3CannedACL.Private,
            AutoCloseStream = false
        };
        request.Metadata["x-educare-tenant-id"] = tenantId.ToString("D");
        request.Metadata["x-educare-sha256"] = sha256Hex;

        await client.PutObjectAsync(request, cancellationToken);

        return new StoredObjectDescriptor(objectKey, request.ContentType, buffer.Length, sha256Hex);
    }

    public async Task<Uri> CreatePresignedDownloadUrlAsync(
        Guid tenantId,
        string objectKey,
        TimeSpan? validFor = null,
        CancellationToken cancellationToken = default)
    {
        EnsureTenantOwnsKey(tenantId, objectKey);
        var client = _clientFactory.Value;

        var maxExpiry = TimeSpan.FromMinutes(Math.Clamp(_options.PresignedUrlExpiryMinutes, 1, 15));
        var effectiveExpiry = validFor is { } requested && requested > TimeSpan.Zero && requested <= maxExpiry
            ? requested
            : maxExpiry;

        var request = new GetPreSignedUrlRequest
        {
            BucketName = _options.BucketName!,
            Key = objectKey,
            Verb = HttpVerb.GET,
            Expires = DateTime.UtcNow.Add(effectiveExpiry)
        };

        string url = await client.GetPreSignedURLAsync(request);
        return new Uri(url, UriKind.Absolute);
    }

    public async Task DeleteObjectAsync(
        Guid tenantId,
        string objectKey,
        CancellationToken cancellationToken = default)
    {
        EnsureTenantOwnsKey(tenantId, objectKey);
        var client = _clientFactory.Value;

        await client.DeleteObjectAsync(new DeleteObjectRequest
        {
            BucketName = _options.BucketName!,
            Key = objectKey
        }, cancellationToken);
    }

    public async Task PutAtExactKeyAsync(
        Guid tenantId,
        string objectKey,
        Stream content,
        string contentType,
        string sha256Hex,
        CancellationToken cancellationToken = default)
    {
        EnsureTenantOwnsKey(tenantId, objectKey);
        var client = _clientFactory.Value;

        if (content.CanSeek)
        {
            content.Position = 0;
        }

        var request = new PutObjectRequest
        {
            BucketName = _options.BucketName!,
            Key = objectKey,
            InputStream = content,
            ContentType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType,
            CannedACL = S3CannedACL.Private,
            AutoCloseStream = false
        };
        request.Metadata["x-educare-tenant-id"] = tenantId.ToString("D");
        request.Metadata["x-educare-sha256"] = sha256Hex;

        await client.PutObjectAsync(request, cancellationToken);
    }

    public async Task<(Stream Content, string ContentType, long ContentLength)> GetObjectStreamAsync(
        Guid tenantId,
        string objectKey,
        CancellationToken cancellationToken = default)
    {
        EnsureTenantOwnsKey(tenantId, objectKey);
        var client = _clientFactory.Value;

        var response = await client.GetObjectAsync(new GetObjectRequest
        {
            BucketName = _options.BucketName!,
            Key = objectKey
        }, cancellationToken);

        return (response.ResponseStream, response.Headers.ContentType ?? "application/octet-stream", response.Headers.ContentLength);
    }

    public async Task PromoteQuarantineToVaultAsync(
        Guid tenantId,
        string quarantineKey,
        string vaultKey,
        CancellationToken cancellationToken = default)
    {
        EnsureTenantOwnsKey(tenantId, quarantineKey);
        EnsureTenantOwnsKey(tenantId, vaultKey);
        var client = _clientFactory.Value;

        await client.CopyObjectAsync(new CopyObjectRequest
        {
            SourceBucket = _options.BucketName!,
            SourceKey = quarantineKey,
            DestinationBucket = _options.BucketName!,
            DestinationKey = vaultKey,
            CannedACL = S3CannedACL.Private
        }, cancellationToken);

        await client.GetObjectMetadataAsync(new GetObjectMetadataRequest
        {
            BucketName = _options.BucketName!,
            Key = vaultKey
        }, cancellationToken);

        await client.DeleteObjectAsync(new DeleteObjectRequest
        {
            BucketName = _options.BucketName!,
            Key = quarantineKey
        }, cancellationToken);
    }

    public static void EnsureTenantOwnsKey(Guid tenantId, string objectKey)
    {
        if (tenantId == Guid.Empty)
        {
            throw new TenantContextMissingException();
        }

        if (string.IsNullOrWhiteSpace(objectKey) || objectKey.Contains("..", StringComparison.Ordinal))
        {
            throw new DomainException("STORAGE_TENANT_VIOLATION", "Object key does not belong to the active tenant boundary.");
        }

        string pN = $"tenants/{tenantId:N}/";
        string pD = $"tenants/{tenantId:D}/";
        string pQuarantine = $"quarantine/tenants/{tenantId:D}/";
        string pVault = $"vault/tenants/{tenantId:D}/";

        bool valid = objectKey.StartsWith(pN, StringComparison.Ordinal)
            || objectKey.StartsWith(pD, StringComparison.Ordinal)
            || objectKey.StartsWith(pQuarantine, StringComparison.Ordinal)
            || objectKey.StartsWith(pVault, StringComparison.Ordinal);

        if (!valid)
        {
            throw new DomainException("STORAGE_TENANT_VIOLATION", "Object key does not belong to the active tenant boundary.");
        }
    }

    private AmazonS3Client CreateClient()
    {
        ValidateOptions(_options);

        var config = new AmazonS3Config
        {
            ForcePathStyle = _options.ForcePathStyle
        };

        if (!string.IsNullOrWhiteSpace(_options.Endpoint))
        {
            config.ServiceURL = _options.Endpoint;
            if (!string.IsNullOrWhiteSpace(_options.Region))
            {
                config.AuthenticationRegion = _options.Region;
            }
        }
        else
        {
            config.RegionEndpoint = RegionEndpoint.GetBySystemName(_options.Region!);
        }

        var credentials = new BasicAWSCredentials(_options.AccessKeyId!, _options.SecretAccessKey!);
        return new AmazonS3Client(credentials, config);
    }

    public void Dispose()
    {
        if (_clientFactory.IsValueCreated)
        {
            _clientFactory.Value.Dispose();
        }
    }
}
