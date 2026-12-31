using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using EduCare.BuildingBlocks.Application.Caching;
using EduCare.BuildingBlocks.Application.Storage;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Caching;
using EduCare.Modules.System.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace EduCare.Modules.Platform.Models;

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
