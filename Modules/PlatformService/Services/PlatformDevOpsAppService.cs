using System.Text.RegularExpressions;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Caching;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Persistence.Outbox;
using EduCare.Modules.Platform.Domain;
using EduCare.Modules.Platform.Models;
using EduCare.Modules.Platform.Persistence;
using EduCare.Modules.System.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Platform.Services;

/// <summary>
/// Developer / SRE control-plane operations: feature flags (cached in Redis), outbox/DLQ
/// monitoring, safe retry of non-financial dead-letter jobs, and sanitized integration logs.
/// Zero tenant PII payloads are ever returned.
/// </summary>
public sealed partial class PlatformDevOpsAppService(
    PlatformDbContext db,
    FoundationDbContext foundationDb,
    IAuthorizationPolicyContext authz,
    IAuditEventRecorder audit,
    IClock clock,
    IServiceProvider serviceProvider)
{
    private const string FeatureFlagsCacheKey = "platform:feature-flags";
    private static readonly string[] ValidEnvs = ["all", "development", "staging", "production"];
    private static readonly string[] FinancialKeywords = ["payment", "refund", "journal", "payroll", "invoice", "ledger", "fee", "payout", "commission"];

    [GeneratedRegex("^[a-z0-9][a-z0-9._-]{2,95}$", RegexOptions.Compiled)]
    private static partial Regex FlagKeyRegex();

    private (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) Authorize(params string[] anyOfPermissions)
    {
        var session = authz.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA required", "Enroll TOTP MFA before accessing DevOps controls.")); }
        if (!session.IsPlatformMode) { return (null, ServiceOutcome.Fail(403, "PLATFORM_SCOPE_REQUIRED", "Platform scope required", "This endpoint requires a Platform Admin session.")); }
        if (!anyOfPermissions.Any(authz.HasPermission))
        {
            return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission ({string.Join(" or ", anyOfPermissions)})."));
        }

        return (session, null);
    }

    private static bool IsFinancialEventType(string eventType) =>
        FinancialKeywords.Any(kw => eventType.Contains(kw, StringComparison.OrdinalIgnoreCase));

    private static string TruncateError(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) { return string.Empty; }
        return value.Length <= 300 ? value : value[..300] + "...";
    }

    public async Task<ServiceOutcome> ListFeatureFlagsAsync(CancellationToken cancellationToken)
    {
        var (_, err) = Authorize(PermissionCodes.PlatformFeatureFlagsManage, PermissionCodes.PlatformDiagnosticsRead);
        if (err is not null) { return err; }

        var cache = serviceProvider.GetService<IDistributedCacheService>();
        if (cache is not null)
        {
            var cached = await cache.GetAsync<List<PlatformFeatureFlag>>(FeatureFlagsCacheKey, cancellationToken);
            if (cached is not null) { return ServiceOutcome.Ok(cached); }
        }

        var flags = await db.PlatformFeatureFlags.AsNoTracking().OrderBy(f => f.Key).ToListAsync(cancellationToken);
        if (cache is not null)
        {
            await cache.SetAsync(FeatureFlagsCacheKey, flags, TimeSpan.FromMinutes(5), cancellationToken);
        }

        return ServiceOutcome.Ok(flags);
    }

    public async Task<ServiceOutcome> UpsertFeatureFlagAsync(
        string rawKey,
        UpsertFeatureFlagRequest request,
        string correlationId,
        CancellationToken cancellationToken)
    {
        var (session, err) = Authorize(PermissionCodes.PlatformFeatureFlagsManage);
        if (err is not null || session is null) { return err!; }

        string key = (rawKey ?? string.Empty).Trim().ToLowerInvariant();
        if (!FlagKeyRegex().IsMatch(key))
        {
            return ServiceOutcome.Fail(400, "INVALID_FLAG_KEY", "Invalid flag key", "Key must be 3-96 lowercase letters, digits, dots, underscores, or hyphens.");
        }

        string env = string.IsNullOrWhiteSpace(request.Environment) ? "all" : request.Environment.Trim().ToLowerInvariant();
        if (!ValidEnvs.Contains(env, StringComparer.Ordinal))
        {
            return ServiceOutcome.Fail(400, "INVALID_ENV", "Invalid environment", $"Allowed environments: {string.Join(", ", ValidEnvs)}.");
        }

        if (request.RolloutPercent is < 0 or > 100)
        {
            return ServiceOutcome.Fail(400, "INVALID_ROLLOUT", "Invalid rollout", "Rollout percentage must be between 0 and 100.");
        }

        string displayName = string.IsNullOrWhiteSpace(request.DisplayName) ? key : request.DisplayName.Trim();
        var flag = await db.PlatformFeatureFlags.FirstOrDefaultAsync(f => f.Key == key, cancellationToken);
        if (flag is null)
        {
            flag = new PlatformFeatureFlag { Key = key };
            db.PlatformFeatureFlags.Add(flag);
        }

        flag.DisplayName = displayName[..Math.Min(160, displayName.Length)];
        flag.Description = (request.Description ?? string.Empty).Trim();
        flag.IsEnabled = request.IsEnabled;
        flag.RolloutPercent = request.RolloutPercent;
        flag.Environment = env;
        flag.UpdatedByUserId = session.UserId;
        flag.UpdatedAtUtc = clock.UtcNow;

        await db.SaveChangesAsync(cancellationToken);

        var cache = serviceProvider.GetService<IDistributedCacheService>();
        if (cache is not null) { await cache.RemoveAsync(FeatureFlagsCacheKey, cancellationToken); }

        await audit.RecordAsync(null, null, session.UserId, "platform-admin",
            "platform.feature_flag_updated", "feature_flag", flag.Key,
            "succeeded", $"enabled={flag.IsEnabled},rollout={flag.RolloutPercent},env={flag.Environment}",
            correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(flag);
    }

    public async Task<ServiceOutcome> GetJobQueueSummaryAsync(CancellationToken cancellationToken)
    {
        var (_, err) = Authorize(PermissionCodes.PlatformJobsRetry, PermissionCodes.PlatformDiagnosticsRead);
        if (err is not null) { return err; }

        await using var tx = await foundationDb.Database.BeginTransactionAsync(cancellationToken);
        var byStatus = await foundationDb.OutboxMessages.AsNoTracking()
            .GroupBy(m => m.Status)
            .Select(g => new { status = g.Key.ToString(), count = g.LongCount() })
            .ToListAsync(cancellationToken);

        long dlqTotal = await foundationDb.DeadLetterMessages.AsNoTracking().LongCountAsync(cancellationToken);
        long dlqUnreplayed = await foundationDb.DeadLetterMessages.AsNoTracking().LongCountAsync(d => !d.IsReplayed, cancellationToken);

        return ServiceOutcome.Ok(new
        {
            outboxByStatus = byStatus,
            deadLetterTotal = dlqTotal,
            deadLetterPendingRetry = dlqUnreplayed
        });
    }

    public async Task<ServiceOutcome> ListDeadLettersAsync(CancellationToken cancellationToken)
    {
        var (_, err) = Authorize(PermissionCodes.PlatformJobsRetry, PermissionCodes.PlatformDiagnosticsRead);
        if (err is not null) { return err; }

        await using var tx = await foundationDb.Database.BeginTransactionAsync(cancellationToken);
        var items = await foundationDb.DeadLetterMessages.AsNoTracking()
            .OrderByDescending(d => d.DeadLetteredAtUtc)
            .Take(100)
            .ToListAsync(cancellationToken);

        // Sanitized view: never expose raw PayloadJson (may contain tenant PII).
        return ServiceOutcome.Ok(items.Select(d => new
        {
            d.Id,
            d.OriginalOutboxMessageId,
            d.EventType,
            d.CorrelationId,
            d.AttemptCount,
            lastError = TruncateError(d.LastError),
            d.DeadLetteredAtUtc,
            d.IsReplayed,
            isFinancialBlocked = IsFinancialEventType(d.EventType)
        }));
    }

    public async Task<ServiceOutcome> RetryDeadLetterAsync(Guid deadLetterId, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = Authorize(PermissionCodes.PlatformJobsRetry);
        if (err is not null || session is null) { return err!; }

        await using var tx = await foundationDb.Database.BeginTransactionAsync(cancellationToken);
        var dlq = await foundationDb.DeadLetterMessages.FirstOrDefaultAsync(d => d.Id == deadLetterId, cancellationToken);
        if (dlq is null) { return ServiceOutcome.Fail(404, "DLQ_NOT_FOUND", "Not found", "Dead-letter message not found."); }
        if (dlq.IsReplayed) { return ServiceOutcome.Fail(409, "ALREADY_REPLAYED", "Already replayed", "This dead-letter message has already been re-queued."); }

        if (IsFinancialEventType(dlq.EventType))
        {
            return ServiceOutcome.Fail(
                403,
                "FINANCIAL_JOB_RETRY_FORBIDDEN",
                "Financial job retry blocked",
                $"Event '{dlq.EventType}' is financial/accounting-sensitive and cannot be retried from the SRE console. Use domain reconciliation instead.");
        }

        DateTimeOffset now = clock.UtcNow;
        var original = await foundationDb.OutboxMessages.FirstOrDefaultAsync(o => o.Id == dlq.OriginalOutboxMessageId, cancellationToken);
        Guid requeuedOutboxId;
        if (original is not null)
        {
            original.Status = OutboxMessageStatus.Pending;
            original.AttemptCount = 0;
            original.NextAttemptAtUtc = now;
            original.LastError = null;
            requeuedOutboxId = original.Id;
        }
        else
        {
            var fresh = new OutboxMessage
            {
                TenantId = dlq.TenantId,
                EventType = dlq.EventType,
                PayloadJson = dlq.PayloadJson,
                CorrelationId = dlq.CorrelationId,
                OccurredAtUtc = now,
                NextAttemptAtUtc = now,
                Status = OutboxMessageStatus.Pending
            };
            foundationDb.OutboxMessages.Add(fresh);
            requeuedOutboxId = fresh.Id;
        }

        dlq.IsReplayed = true;
        await foundationDb.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(null, null, session.UserId, "platform-admin",
            "platform.dlq_job_retried", "dead_letter_message", dlq.Id.ToString("D"),
            "succeeded", dlq.EventType, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new { deadLetterId = dlq.Id, requeuedOutboxId, dlq.EventType, status = "Pending" });
    }

    public async Task<ServiceOutcome> ListSanitizedIntegrationLogsAsync(CancellationToken cancellationToken)
    {
        var (_, err) = Authorize(PermissionCodes.PlatformIntegrationsLogsRead);
        if (err is not null) { return err; }

        await using var tx = await foundationDb.Database.BeginTransactionAsync(cancellationToken);
        var logs = await foundationDb.AuditLogs.AsNoTracking()
            .Where(a => a.Action.Contains("webhook")
                || a.Action.Contains("sms")
                || a.Action.Contains("whatsapp")
                || a.Action.Contains("email")
                || a.Action.Contains("smtp")
                || a.Action.Contains("gps")
                || a.Action.Contains("gateway")
                || a.Action.Contains("device"))
            .OrderByDescending(a => a.OccurredAtUtc)
            .Take(100)
            .Select(a => new
            {
                a.Id,
                a.Action,
                a.ResourceType,
                a.Outcome,
                a.CorrelationId,
                a.OccurredAtUtc
                // Intentionally omits MetadataJson, ActorUserId, TenantId, and IpAddressHash (zero PII/secrets).
            })
            .ToListAsync(cancellationToken);

        return ServiceOutcome.Ok(logs);
    }
}
