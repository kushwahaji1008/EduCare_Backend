using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.Modules.Communications.Contracts;
using EduCare.Modules.Communications.Domain;
using EduCare.Modules.Communications.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace EduCare.Modules.Notification.Services;

public sealed record CreditReserveResult(bool Succeeded, int RemainingBalance, bool AlreadyCharged);

/// <summary>
/// Atomic tenant SMS/WhatsApp message credit metering backed by PostgreSQL append-only ledger
/// and Redis atomic check-and-decrement key tenant:{tenantId}:msg_credits.
/// </summary>
public sealed class MessageCreditService(
    CommunicationsDbContext db,
    IClock clock,
    IServiceProvider serviceProvider,
    ILogger<MessageCreditService> logger)
{
    private const string AtomicDecrementLua = """
        local current = redis.call('GET', KEYS[1])
        if not current then return -2 end
        local bal = tonumber(current)
        local cost = tonumber(ARGV[1])
        if bal < cost then return -1 end
        return redis.call('DECRBY', KEYS[1], cost)
        """;

    public async Task<TenantMessageUsage> GetOrCreateUsageAsync(Guid tenantId, CancellationToken ct)
    {
        var usage = await db.TenantMessageUsages.FirstOrDefaultAsync(u => u.TenantId == tenantId, ct);
        if (usage is not null) { return usage; }

        usage = new TenantMessageUsage { TenantId = tenantId, CreditBalance = 0, UpdatedAtUtc = clock.UtcNow };
        db.TenantMessageUsages.Add(usage);
        await db.SaveChangesAsync(ct);
        return usage;
    }

    public async Task<CreditReserveResult> ReserveAsync(
        Guid tenantId,
        NotificationChannel channel,
        int cost,
        string referenceId,
        string reason,
        Guid? actorUserId,
        CancellationToken ct)
    {
        if (cost <= 0 || NotificationDomainRules.ComputeCreditCost(channel) == 0)
        {
            var cur = await db.TenantMessageUsages.AsNoTracking().FirstOrDefaultAsync(u => u.TenantId == tenantId, ct);
            return new CreditReserveResult(true, cur?.CreditBalance ?? 0, false);
        }

        // Idempotent replay protection — never charge twice for the same dispatch reference.
        bool alreadyDebited = await db.NotificationCreditTransactions.AsNoTracking()
            .AnyAsync(t => t.ReferenceId == referenceId && t.TxType == "debit", ct);
        if (alreadyDebited)
        {
            var cur = await db.TenantMessageUsages.AsNoTracking().FirstOrDefaultAsync(u => u.TenantId == tenantId, ct);
            return new CreditReserveResult(true, cur?.CreditBalance ?? 0, true);
        }

        var redis = serviceProvider.GetService<IConnectionMultiplexer>();
        string redisKey = NotificationDomainRules.BuildCreditCacheKey(tenantId);
        bool decrementedInRedis = false;

        if (redis is not null && redis.IsConnected)
        {
            try
            {
                var rdb = redis.GetDatabase();
                long res = (long)await rdb.ScriptEvaluateAsync(AtomicDecrementLua, [redisKey], [cost]);
                if (res == -1) { return new CreditReserveResult(false, 0, false); }
                if (res >= 0) { decrementedInRedis = true; }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Redis atomic debit unavailable for tenant {TenantId}; enforcing PostgreSQL atomic update.", tenantId);
            }
        }

        DateTimeOffset now = clock.UtcNow;
        int affected = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE public.tenant_message_usage
               SET credit_balance = credit_balance - {cost},
                   sms_used = sms_used + {(channel == NotificationChannel.Sms ? cost : 0)},
                   whatsapp_used = whatsapp_used + {(channel == NotificationChannel.WhatsApp ? cost : 0)},
                   updated_at_utc = {now}
             WHERE tenant_id = {tenantId}
               AND credit_balance >= {cost}
            """, ct);

        if (affected == 0)
        {
            if (decrementedInRedis && redis is not null && redis.IsConnected)
            {
                try { await redis.GetDatabase().StringIncrementAsync(redisKey, cost); } catch { /* reconciled later */ }
            }
            return new CreditReserveResult(false, 0, false);
        }

        var usage = await db.TenantMessageUsages.AsNoTracking().FirstAsync(u => u.TenantId == tenantId, ct);
        db.NotificationCreditTransactions.Add(new NotificationCreditTransaction
        {
            TenantId = tenantId,
            TxType = "debit",
            Channel = channel.ToString(),
            Amount = -cost,
            BalanceAfter = usage.CreditBalance,
            ReferenceId = referenceId,
            Reason = reason,
            PerformedByUserId = actorUserId,
            CreatedAtUtc = now
        });
        await db.SaveChangesAsync(ct);

        if (!decrementedInRedis)
        {
            await TrySyncRedisAsync(tenantId, usage.CreditBalance);
        }

        return new CreditReserveResult(true, usage.CreditBalance, false);
    }

    public async Task RefundAsync(
        Guid tenantId,
        NotificationChannel channel,
        int cost,
        string referenceId,
        string reason,
        CancellationToken ct)
    {
        if (cost <= 0) { return; }
        bool alreadyRefunded = await db.NotificationCreditTransactions.AsNoTracking()
            .AnyAsync(t => t.ReferenceId == referenceId && t.TxType == "refund", ct);
        if (alreadyRefunded) { return; }

        DateTimeOffset now = clock.UtcNow;
        var usage = await GetOrCreateUsageAsync(tenantId, ct);
        usage.CreditBalance += cost;
        if (channel == NotificationChannel.Sms) { usage.SmsUsed = Math.Max(0, usage.SmsUsed - cost); }
        if (channel == NotificationChannel.WhatsApp) { usage.WhatsAppUsed = Math.Max(0, usage.WhatsAppUsed - cost); }
        usage.UpdatedAtUtc = now;

        db.NotificationCreditTransactions.Add(new NotificationCreditTransaction
        {
            TenantId = tenantId,
            TxType = "refund",
            Channel = channel.ToString(),
            Amount = cost,
            BalanceAfter = usage.CreditBalance,
            ReferenceId = referenceId,
            Reason = reason,
            CreatedAtUtc = now
        });
        await db.SaveChangesAsync(ct);
        await TrySyncRedisAsync(tenantId, usage.CreditBalance);
    }

    public async Task<int> AdjustAsync(
        Guid tenantId,
        int delta,
        string txType,
        string referenceId,
        string reason,
        Guid actorUserId,
        CancellationToken ct)
    {
        var usage = await GetOrCreateUsageAsync(tenantId, ct);
        int next = usage.CreditBalance + delta;
        if (next < 0) { throw new InvalidOperationException("INSUFFICIENT_MESSAGE_CREDITS"); }

        DateTimeOffset now = clock.UtcNow;
        usage.CreditBalance = next;
        usage.UpdatedAtUtc = now;
        db.NotificationCreditTransactions.Add(new NotificationCreditTransaction
        {
            TenantId = tenantId,
            TxType = txType,
            Amount = delta,
            BalanceAfter = next,
            ReferenceId = referenceId,
            Reason = reason,
            PerformedByUserId = actorUserId,
            CreatedAtUtc = now
        });
        await db.SaveChangesAsync(ct);
        await TrySyncRedisAsync(tenantId, next);
        return next;
    }

    public async Task ReconcileTenantAsync(Guid tenantId, CancellationToken ct)
    {
        var usage = await db.TenantMessageUsages.AsNoTracking().FirstOrDefaultAsync(u => u.TenantId == tenantId, ct);
        if (usage is null) { return; }
        await TrySyncRedisAsync(tenantId, usage.CreditBalance);
    }

    private async Task TrySyncRedisAsync(Guid tenantId, int balance)
    {
        var redis = serviceProvider.GetService<IConnectionMultiplexer>();
        if (redis is null || !redis.IsConnected) { return; }
        try
        {
            await redis.GetDatabase().StringSetAsync(NotificationDomainRules.BuildCreditCacheKey(tenantId), balance, TimeSpan.FromHours(6));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Redis credit sync skipped for tenant {TenantId}.", tenantId);
        }
    }
}
