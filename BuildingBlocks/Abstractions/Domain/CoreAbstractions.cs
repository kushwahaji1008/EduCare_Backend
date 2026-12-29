namespace EduCore.BuildingBlocks.Domain.Abstractions;

public interface IClock
{
    DateTimeOffset UtcNow { get; }

    DateTimeOffset ToLocalTime(DateTimeOffset utcInstant, string timeZoneId);
}

public interface ITenantContext
{
    bool IsResolved { get; }

    Guid? TenantId { get; }

    Guid? BranchId { get; }

    string TimeZoneId { get; }

    bool IsPlatformScope { get; }

    Guid RequireTenantId();
}

public interface ICurrentActor
{
    bool IsAuthenticated { get; }

    Guid? UserId { get; }

    string ActorType { get; }

    string? CorrelationId { get; }
}

public interface ICorrelationContextSetter
{
    void SetCorrelationId(string correlationId);
}

public interface IAuditableEntity
{
    DateTimeOffset CreatedAtUtc { get; set; }

    string CreatedBy { get; set; }

    DateTimeOffset? UpdatedAtUtc { get; set; }

    string? UpdatedBy { get; set; }
}

public interface ISoftDeletable
{
    bool IsDeleted { get; set; }

    DateTimeOffset? DeletedAtUtc { get; set; }

    string? DeletedBy { get; set; }
}

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    Task ExecuteInTenantTransactionAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken = default);

    Task<TResult> ExecuteInTenantTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken = default);
}
