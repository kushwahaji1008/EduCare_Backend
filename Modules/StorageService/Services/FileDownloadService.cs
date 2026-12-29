using EduCore.BuildingBlocks.Application.Results;
using EduCore.BuildingBlocks.Application.Storage;
using EduCore.Modules.Storage.Contracts;

namespace EduCore.Modules.Storage.Services;

public sealed class FileDownloadService(
    IDownloadTicketService tickets,
    IObjectStorageService objectStorage)
{
    public ServiceOutcome IssueTicket(Guid tenantId, Guid userId, string objectKey, string fileName)
    {
        try
        {
            var ticket = tickets.IssueTicket(tenantId, userId, objectKey.Trim(), fileName.Trim());
            return ServiceOutcome.Ok(ticket);
        }
        catch (UnauthorizedAccessException)
        {
            return ServiceOutcome.Fail(403, "CROSS_TENANT_KEY_DENIED", "Access denied", "Object key does not belong to the active tenant (ACC-011).");
        }
    }

    public async Task<ServiceOutcome> RedeemTicketAsync(Guid tenantId, string ticket, CancellationToken ct)
    {
        if (!tickets.TryValidateTicket(ticket, tenantId, out string objectKey, out _))
        {
            return ServiceOutcome.Fail(403, "INVALID_DOWNLOAD_TICKET", "Access denied", "Download ticket is invalid, expired, or scoped to another tenant.");
        }

        Uri presigned = await objectStorage.CreatePresignedDownloadUrlAsync(tenantId, objectKey, TimeSpan.FromMinutes(2), ct);
        return ServiceOutcome.Ok(new { downloadUrl = presigned.ToString() });
    }
}
