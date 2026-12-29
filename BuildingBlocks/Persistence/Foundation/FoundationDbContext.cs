using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.BuildingBlocks.Infrastructure.Persistence;
using EduCore.BuildingBlocks.Infrastructure.Persistence.Audit;
using EduCore.BuildingBlocks.Infrastructure.Persistence.MultiTenancy;
using EduCore.BuildingBlocks.Infrastructure.Persistence.Outbox;
using EduCore.BuildingBlocks.Infrastructure.Persistence.Security;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Modules.System.Persistence;

/// <summary>
/// R0 foundation DbContext owning transactional outbox_messages and immutable audit_logs tables.
/// Both tables enforce PostgreSQL ENABLE + FORCE ROW LEVEL SECURITY via EF Core migrations.
/// </summary>
public sealed class FoundationDbContext(
    DbContextOptions<FoundationDbContext> options,
    IClock clock,
    ICurrentActor currentActor) : EduCoreDbContextBase(options, clock, currentActor)
{
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<DeadLetterMessage> DeadLetterMessages => Set<DeadLetterMessage>();
    public DbSet<AuditLogEntry> AuditLogs => Set<AuditLogEntry>();
    public DbSet<DataProtectionKeyRecord> DataProtectionKeys => Set<DataProtectionKeyRecord>();
    public DbSet<TenantDatabaseRoute> TenantDatabaseRoutes => Set<TenantDatabaseRoute>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new InboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new DeadLetterMessageConfiguration());
        modelBuilder.ApplyConfiguration(new AuditLogEntryConfiguration());
        modelBuilder.ApplyConfiguration(new DataProtectionKeyRecordConfiguration());
        modelBuilder.ApplyConfiguration(new TenantDatabaseRouteConfiguration());
        base.OnModelCreating(modelBuilder);
    }
}
