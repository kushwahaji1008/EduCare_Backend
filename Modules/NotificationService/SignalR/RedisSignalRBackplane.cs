using System.Text.Json;
using EduCare.Api.Hubs;
using EduCare.Modules.Communications.Domain;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace EduCare.Modules.Notification.SignalR;

public sealed record SignalRBackplaneEnvelope(string OriginNodeId, string GroupName, string EventName, JsonElement Payload);

/// <summary>
/// Publishes real-time notification events to local SignalR connections and fans out across
/// horizontally scaled API instances via Redis Pub/Sub (no extra SignalR Redis package required).
/// </summary>
public sealed class NotificationRealtimePublisher(
    IHubContext<NotificationHub> hub,
    IServiceProvider serviceProvider,
    ILogger<NotificationRealtimePublisher> logger)
{
    public static readonly string NodeId = Guid.CreateVersion7().ToString("N");

    public async Task PublishToGroupAsync(string groupName, string eventName, object payload, CancellationToken ct = default)
    {
        try
        {
            await hub.Clients.Group(groupName).SendAsync(eventName, payload, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Local SignalR broadcast failed for event {EventName}.", eventName);
        }

        var redis = serviceProvider.GetService<IConnectionMultiplexer>();
        if (redis is null || !redis.IsConnected) { return; }

        try
        {
            var jsonElem = JsonSerializer.SerializeToElement(payload);
            string msg = JsonSerializer.Serialize(new SignalRBackplaneEnvelope(NodeId, groupName, eventName, jsonElem));
            var sub = redis.GetSubscriber();
            await sub.PublishAsync(RedisChannel.Literal(NotificationDomainRules.RedisBackplaneChannel), msg);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Redis SignalR backplane publish failed for event {EventName}.", eventName);
        }
    }

    public Task ReceiveNotificationAsync(Guid tenantId, Guid userId, object payload, CancellationToken ct = default) =>
        PublishToGroupAsync(NotificationHub.UserGroup(tenantId, userId), "ReceiveNotification", payload, ct);

    public Task UnreadCountUpdatedAsync(Guid tenantId, Guid userId, int unreadCount, CancellationToken ct = default) =>
        PublishToGroupAsync(NotificationHub.UserGroup(tenantId, userId), "UnreadCountUpdated", new { unreadCount }, ct);

    public Task AnnouncementPublishedAsync(Guid tenantId, Guid? branchId, object payload, CancellationToken ct = default) =>
        PublishToGroupAsync(
            branchId.HasValue ? NotificationHub.BranchGroup(tenantId, branchId.Value) : NotificationHub.TenantGroup(tenantId),
            "AnnouncementPublished",
            payload,
            ct);

    public Task DeliveryStatusUpdatedAsync(Guid tenantId, Guid deliveryId, string status, CancellationToken ct = default) =>
        PublishToGroupAsync(NotificationHub.TenantGroup(tenantId), "DeliveryStatusUpdated", new { deliveryId, status }, ct);
}

public sealed class RedisSignalRBackplaneService(
    IServiceProvider serviceProvider,
    IHubContext<NotificationHub> hub,
    ILogger<RedisSignalRBackplaneService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var redis = serviceProvider.GetService<IConnectionMultiplexer>();
        if (redis is null)
        {
            logger.LogInformation("Redis SignalR backplane inactive (Redis disabled); using single-node SignalR.");
            return;
        }

        try
        {
            var subscriber = redis.GetSubscriber();
            var channel = RedisChannel.Literal(NotificationDomainRules.RedisBackplaneChannel);
            await subscriber.SubscribeAsync(channel, async (_, value) =>
            {
                if (!value.HasValue) { return; }
                try
                {
                    var env = JsonSerializer.Deserialize<SignalRBackplaneEnvelope>((string)value!);
                    if (env is null || string.Equals(env.OriginNodeId, NotificationRealtimePublisher.NodeId, StringComparison.Ordinal))
                    {
                        return;
                    }

                    await hub.Clients.Group(env.GroupName).SendAsync(env.EventName, env.Payload, CancellationToken.None);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Failed to relay Redis SignalR backplane message.");
                }
            });

            logger.LogInformation("Redis SignalR backplane subscribed to {Channel}.", NotificationDomainRules.RedisBackplaneChannel);
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Clean shutdown
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Redis SignalR backplane listener unavailable; falling back to local SignalR.");
        }
    }
}
