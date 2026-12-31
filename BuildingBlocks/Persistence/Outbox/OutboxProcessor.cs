using EduCare.BuildingBlocks.Application.Outbox;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EduCare.BuildingBlocks.Infrastructure.Persistence.Outbox;

public sealed class OutboxProcessorOptions
{
    public const string SectionName = "Outbox";

    public bool Enabled { get; set; }
    public int PollIntervalSeconds { get; set; } = 5;
    public int BatchSize { get; set; } = 20;
    public int MaxAttempts { get; set; } = 5;
}

/// <summary>
/// Background dispatcher for transactional outbox messages (SRS §2.2, §14, NFR-OBS-001).
/// Restores verified tenant/platform scope per message before invoking handlers and moves
/// permanently failing messages to DeadLetter status with truncated diagnostic error text.
/// </summary>
public sealed class OutboxProcessor<TDbContext>(
    IServiceScopeFactory scopeFactory,
    OutboxProcessorOptions options,
    ILogger<OutboxProcessor<TDbContext>> logger) : BackgroundService
    where TDbContext : DbContext
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Enabled)
        {
            logger.LogInformation("OutboxProcessor for {DbContext} is disabled by configuration.", typeof(TDbContext).Name);
            return;
        }

        var pollInterval = TimeSpan.FromSeconds(Math.Clamp(options.PollIntervalSeconds, 1, 60));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessBatchAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Unhandled error while polling outbox messages.");
            }

            await Task.Delay(pollInterval, stoppingToken);
        }
    }

    internal async Task<int> ProcessBatchAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var tenantContext = scope.ServiceProvider.GetRequiredService<ScopedTenantContext>();
        var currentActor = scope.ServiceProvider.GetRequiredService<ScopedCurrentActor>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();
        var dbContext = scope.ServiceProvider.GetRequiredService<TDbContext>();
        var handlers = scope.ServiceProvider.GetServices<IOutboxMessageHandler>()
            .GroupBy(h => h.EventType, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToArray(), StringComparer.Ordinal);

        // Platform scope sees platform-global outbox envelopes (tenant_id IS NULL) under RLS.
        // In R1+, tenant-scoped outbox dispatching iterates active tenant IDs (or uses a
        // scoped worker SECURITY DEFINER claim function) so every handler executes with
        // verified transaction-local app.tenant_id under educare_app.
        tenantContext.SetPlatformScope();
        currentActor.SetActor(null, "outbox-worker", isAuthenticated: false);

        DateTimeOffset now = clock.UtcNow;
        List<OutboxMessage> batch = await dbContext.Set<OutboxMessage>()
            .Where(m => m.Status == OutboxMessageStatus.Pending && m.NextAttemptAtUtc <= now)
            .OrderBy(m => m.OccurredAtUtc)
            .Take(Math.Clamp(options.BatchSize, 1, 100))
            .ToListAsync(cancellationToken);

        foreach (var message in batch)
        {
            using var logScope = logger.BeginScope(new Dictionary<string, object?>
            {
                ["CorrelationId"] = message.CorrelationId,
                ["OutboxMessageId"] = message.Id,
                ["TenantId"] = message.TenantId,
                ["EventType"] = message.EventType
            });

            if (message.TenantId.HasValue)
            {
                tenantContext.SetVerifiedTenant(message.TenantId.Value, message.BranchId);
            }
            else
            {
                tenantContext.SetPlatformScope();
            }

            currentActor.SetCorrelationId(message.CorrelationId);
            message.AttemptCount++;

            try
            {
                if (!handlers.TryGetValue(message.EventType, out var eventHandlers) || eventHandlers.Length == 0)
                {
                    throw new InvalidOperationException($"No outbox handler registered for event type '{message.EventType}'.");
                }

                var envelope = message.ToEnvelope();
                var strategy = dbContext.Database.CreateExecutionStrategy();
                await strategy.ExecuteAsync(async () =>
                {
                    await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);
                    foreach (var handler in eventHandlers)
                    {
                        await handler.HandleAsync(envelope, cancellationToken);
                    }

                    message.Status = OutboxMessageStatus.Processed;
                    message.ProcessedAtUtc = clock.UtcNow;
                    message.LastError = null;
                    await dbContext.SaveChangesAsync(cancellationToken);
                    await tx.CommitAsync(cancellationToken);
                });
            }
            catch (Exception ex)
            {
                string truncated = ex.Message.Length > 1800 ? ex.Message[..1800] : ex.Message;
                message.LastError = truncated;

                if (message.AttemptCount >= options.MaxAttempts)
                {
                    message.Status = OutboxMessageStatus.DeadLetter;
                    logger.LogError(ex, "Outbox message moved to DeadLetter after {Attempts} attempts.", message.AttemptCount);
                }
                else
                {
                    var backoffSeconds = Math.Min(300, Math.Pow(2, message.AttemptCount) * 5);
                    message.NextAttemptAtUtc = clock.UtcNow.AddSeconds(backoffSeconds);
                    message.Status = OutboxMessageStatus.Pending;
                    logger.LogWarning(ex, "Outbox message failed attempt {Attempt}; scheduled retry in {BackoffSeconds}s.",
                        message.AttemptCount, backoffSeconds);
                }

                tenantContext.SetPlatformScope();
                await using var failTx = await dbContext.Database.BeginTransactionAsync(cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);
                await failTx.CommitAsync(cancellationToken);
            }
            finally
            {
                tenantContext.SetPlatformScope();
            }
        }

        return batch.Count;
    }
}
