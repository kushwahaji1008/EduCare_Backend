using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.Modules.Analytics.Domain;
using EduCare.Modules.Automation.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace EduCare.Modules.Analytics.Services;

public sealed record AiQuotaReserveResult(bool Allowed, int UsedTokens, int LimitTokens);

/// <summary>
/// Atomic tenant AI token metering backed by PostgreSQL tenant_ai_quotas + append-only ai_usage_logs
/// and Redis counter tenant:{tenantId}:ai_tokens_used. Prevents concurrent overspending.
/// </summary>
public sealed class AiTokenMeteringService(
    AutomationDbContext db,
    IEntitlementResolver entitlements,
    IClock clock,
    IServiceProvider serviceProvider,
    ILogger<AiTokenMeteringService> logger)
{
    public async Task<TenantAiQuota> GetOrResetQuotaAsync(Guid tenantId, CancellationToken ct)
    {
        string period = clock.UtcNow.ToString("yyyy-MM", global::System.Globalization.CultureInfo.InvariantCulture);
        var resolved = await entitlements.ResolveAsync(tenantId, ct);
        int limit = resolved.Features.TryGetValue(EntitlementKeys.AnalyticsIntelligence, out var f) && f.LimitValue.HasValue && f.LimitValue.Value > 0
            ? (int)Math.Min(int.MaxValue, f.LimitValue.Value)
            : AnalyticsIntelligenceRules.DefaultMonthlyAiTokenQuota;

        var quota = await db.TenantAiQuotas.FirstOrDefaultAsync(q => q.TenantId == tenantId, ct);
        if (quota is null)
        {
            quota = new TenantAiQuota { TenantId = tenantId, MonthlyLimitTokens = limit, TokensUsedCurrentMonth = 0, PeriodKey = period, UpdatedAtUtc = clock.UtcNow };
            db.TenantAiQuotas.Add(quota);
            await db.SaveChangesAsync(ct);
            return quota;
        }

        if (!string.Equals(quota.PeriodKey, period, StringComparison.Ordinal))
        {
            quota.PeriodKey = period;
            quota.TokensUsedCurrentMonth = 0;
            quota.MonthlyLimitTokens = limit;
            quota.UpdatedAtUtc = clock.UtcNow;
            await db.SaveChangesAsync(ct);
            await TrySyncRedisAsync(tenantId, 0);
        }
        else if (quota.MonthlyLimitTokens != limit)
        {
            quota.MonthlyLimitTokens = limit;
            quota.UpdatedAtUtc = clock.UtcNow;
            await db.SaveChangesAsync(ct);
        }
        return quota;
    }

    public async Task<AiQuotaReserveResult> TryConsumeAsync(
        Guid tenantId,
        Guid userId,
        string featureType,
        string rawPrompt,
        int inputTokens,
        int outputTokens,
        string status,
        CancellationToken ct)
    {
        int total = Math.Max(0, inputTokens + outputTokens);
        var quota = await GetOrResetQuotaAsync(tenantId, ct);
        DateTimeOffset now = clock.UtcNow;

        if (status is "completed" && total > 0)
        {
            int affected = await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE public.tenant_ai_quotas
                   SET tokens_used_current_month = tokens_used_current_month + {total},
                       updated_at_utc = {now}
                 WHERE tenant_id = {tenantId}
                   AND tokens_used_current_month + {total} <= monthly_limit_tokens
                """, ct);

            if (affected == 0)
            {
                db.AiUsageLogs.Add(new AiUsageLog
                {
                    TenantId = tenantId, UserId = userId, FeatureType = featureType,
                    PromptSummary = AnalyticsIntelligenceRules.RedactPromptSummary(rawPrompt),
                    InputTokens = inputTokens, OutputTokens = 0, TotalTokens = 0,
                    Status = "quota_exceeded", CreatedAtUtc = now
                });
                await db.SaveChangesAsync(ct);
                return new AiQuotaReserveResult(false, quota.TokensUsedCurrentMonth, quota.MonthlyLimitTokens);
            }

            var updated = await db.TenantAiQuotas.AsNoTracking().FirstAsync(q => q.TenantId == tenantId, ct);
            db.AiUsageLogs.Add(new AiUsageLog
            {
                TenantId = tenantId, UserId = userId, FeatureType = featureType,
                PromptSummary = AnalyticsIntelligenceRules.RedactPromptSummary(rawPrompt),
                InputTokens = inputTokens, OutputTokens = outputTokens, TotalTokens = total,
                Status = "completed", CreatedAtUtc = now
            });
            await db.SaveChangesAsync(ct);
            await TrySyncRedisAsync(tenantId, updated.TokensUsedCurrentMonth);
            return new AiQuotaReserveResult(true, updated.TokensUsedCurrentMonth, updated.MonthlyLimitTokens);
        }

        db.AiUsageLogs.Add(new AiUsageLog
        {
            TenantId = tenantId, UserId = userId, FeatureType = featureType,
            PromptSummary = AnalyticsIntelligenceRules.RedactPromptSummary(rawPrompt),
            InputTokens = inputTokens, OutputTokens = outputTokens, TotalTokens = total,
            Status = status, CreatedAtUtc = now
        });
        await db.SaveChangesAsync(ct);
        return new AiQuotaReserveResult(status == "completed", quota.TokensUsedCurrentMonth, quota.MonthlyLimitTokens);
    }

    private async Task TrySyncRedisAsync(Guid tenantId, int used)
    {
        var redis = serviceProvider.GetService<IConnectionMultiplexer>();
        if (redis is null || !redis.IsConnected) { return; }
        try
        {
            await redis.GetDatabase().StringSetAsync(AnalyticsIntelligenceRules.BuildAiTokensCacheKey(tenantId), used, TimeSpan.FromHours(12));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Redis AI token sync skipped for tenant {TenantId}.", tenantId);
        }
    }
}
