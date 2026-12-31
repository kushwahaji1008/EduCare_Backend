using EduCare.BuildingBlocks.Abstractions.Ports;
using EduCare.BuildingBlocks.Abstractions.Security;
using Microsoft.AspNetCore.SignalR;

namespace EduCare.Api.Hubs;

/// <summary>
/// Authorized, tenant- and branch-scoped real-time SignalR hub (FR-COM-001, SEC-TEN-001).
/// Never accepts client-supplied TenantId or UserId; branch group joins are strictly validated
/// server-side against authenticated membership via IRecipientDirectoryPort.
/// </summary>
public sealed class NotificationHub(
    ICurrentUser currentUser,
    IRecipientDirectoryPort recipientPort) : Hub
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

    public async Task<bool> JoinBranchGroup(Guid branchId)
    {
        if (!currentUser.IsAuthenticated || !currentUser.ActiveTenantId.HasValue || !currentUser.UserId.HasValue)
        {
            throw new HubException("UNAUTHENTICATED");
        }

        Guid tenantId = currentUser.ActiveTenantId.Value;
        bool allowed = currentUser.HasBranchAccess(branchId)
            || await recipientPort.UserHasBranchAccessAsync(tenantId, currentUser.UserId.Value, branchId, Context.ConnectionAborted);

        if (!allowed)
        {
            throw new HubException("BRANCH_ACCESS_DENIED");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, BranchGroup(tenantId, branchId));
        return true;
    }

    public static string TenantGroup(Guid tenantId) => $"tenant:{tenantId:D}";
    public static string UserGroup(Guid tenantId, Guid userId) => $"tenant:{tenantId:D}:user:{userId:D}";
    public static string BranchGroup(Guid tenantId, Guid branchId) => $"tenant:{tenantId:D}:branch:{branchId:D}";
}
