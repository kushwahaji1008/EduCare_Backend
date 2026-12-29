using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using EduCore.BuildingBlocks.Application.Caching;
using EduCore.BuildingBlocks.Application.Storage;
using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.BuildingBlocks.Infrastructure.Caching;
using EduCore.Modules.System.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace EduCore.Modules.Platform.Models;

public sealed record DatabaseStatusDto(
    string Status,
    string? ServerVersion,
    string? CurrentRole,
    bool RoleIsBypassRls,
    int RlsProtectedTableCount,
    int UnprotectedTenantTableCount,
    double LatencyMs,
    string? ErrorCode);

public sealed record RedisStatusDto(
    string Status,
    bool Enabled,
    double? LatencyMs,
    string? ErrorCode);

public sealed record StorageStatusDto(
    string Status,
    bool Configured,
    string? BucketName,
    string? EndpointHost,
    string? Region,
    IReadOnlyList<string> MissingEnvKeys);

public sealed record SystemInfoResponse(
    string ServiceName,
    string Version,
    string Environment,
    string Framework,
    string CorrelationId,
    DateTimeOffset UtcNow,
    DatabaseStatusDto Database,
    RedisStatusDto Redis,
    StorageStatusDto Storage);
