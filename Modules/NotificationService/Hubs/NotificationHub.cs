using EduCore.BuildingBlocks.Abstractions.Security;
using Microsoft.AspNetCore.SignalR;

namespace EduCore.Api.Hubs;

/// <summary>
/// Authorized, tenant- and branch-scoped real-time SignalR hub (FR-COM-001, SEC-TEN-001).
/// Depends solely on BuildingBlocks.Abstractions ICurrentUser — zero cross-module reference.
/// Never accepts client-supplied TenantId/BranchId.
/// </summary>
public sealed class NotificationHub(ICurrentUser currentUser) : Hub
{
    public override async Task OnConnectedAsync()
    {
        if (!currentUser.IsAuthenticated || !currentUser.ActiveTenantId.HasValue || !currentUser.UserId.HasValue)
        {
            Context.Abort();
            return;
        }

        Guid tenantId = currentUser.ActiveTenantId.Value;
        await Groups.AddToGroupAsync(Context.ConnectionId, TenantGroup(tenantId));
        await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(tenantId, currentUser.UserId.Value));

        if (currentUser.ActiveBranchId.HasValue)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, BranchGroup(tenantId, currentUser.ActiveBranchId.Value));
        }

        await base.OnConnectedAsync();
    }

    public static string TenantGroup(Guid tenantId) => $"tenant:{tenantId:D}";
    public static string UserGroup(Guid tenantId, Guid userId) => $"tenant:{tenantId:D}:user:{userId:D}";
    public static string BranchGroup(Guid tenantId, Guid branchId) => $"tenant:{tenantId:D}:branch:{branchId:D}";
}
