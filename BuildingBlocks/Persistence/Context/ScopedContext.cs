using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Domain.Exceptions;

namespace EduCare.BuildingBlocks.Infrastructure.Context;

/// <summary>
/// Scoped ambient tenant context. Starts unresolved (fail-closed) on every HTTP request
/// or background job. Only verified authentication/membership middleware (R1+) or a validated
/// outbox job envelope may call SetVerifiedTenant. Never call from client-supplied TenantId.
/// </summary>
public sealed class ScopedTenantContext : ITenantContext
{
    public bool IsResolved { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid? BranchId { get; private set; }
    public string TimeZoneId { get; private set; } = "UTC";
    public bool IsPlatformScope { get; private set; }

    public Guid RequireTenantId()
    {
        if (!IsResolved || TenantId is null || TenantId == Guid.Empty)
        {
            throw new TenantContextMissingException();
        }

        return TenantId.Value;
    }

    public void SetVerifiedTenant(Guid tenantId, Guid? branchId = null, string? timeZoneId = null)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("Verified tenantId cannot be empty.", nameof(tenantId));
        }

        TenantId = tenantId;
        BranchId = branchId is { } b && b != Guid.Empty ? b : null;
        TimeZoneId = string.IsNullOrWhiteSpace(timeZoneId) ? "UTC" : timeZoneId.Trim();
        IsPlatformScope = false;
        IsResolved = true;
    }

    public void SetPlatformScope()
    {
        TenantId = null;
        BranchId = null;
        TimeZoneId = "UTC";
        IsPlatformScope = true;
        IsResolved = true;
    }

    public void Clear()
    {
        TenantId = null;
        BranchId = null;
        TimeZoneId = "UTC";
        IsPlatformScope = false;
        IsResolved = false;
    }
}

public sealed class ScopedCurrentActor : ICurrentActor, ICorrelationContextSetter
{
    public bool IsAuthenticated { get; private set; }
    public Guid? UserId { get; private set; }
    public string ActorType { get; private set; } = "anonymous";
    public string? CorrelationId { get; private set; }

    public void SetActor(Guid? userId, string actorType, bool isAuthenticated)
    {
        UserId = userId;
        ActorType = string.IsNullOrWhiteSpace(actorType) ? "system" : actorType;
        IsAuthenticated = isAuthenticated;
    }

    public void SetCorrelationId(string correlationId)
    {
        CorrelationId = correlationId;
    }
}
