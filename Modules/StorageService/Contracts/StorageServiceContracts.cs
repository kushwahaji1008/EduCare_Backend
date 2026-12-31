namespace EduCare.Modules.Storage.Contracts;

public sealed record ExpiringDownloadTicket(
    string TicketToken,
    Guid TenantId,
    string ObjectKey,
    string FileName,
    DateTimeOffset ExpiresAtUtc);

public interface IDownloadTicketService
{
    ExpiringDownloadTicket IssueTicket(Guid tenantId, Guid actorUserId, string objectKey, string fileName, TimeSpan? ttl = null);
    bool TryValidateTicket(string ticketToken, Guid expectedTenantId, out string objectKey, out string fileName);
}

public static class StorageModuleInfo
{
    public const string Name = "StorageService";
}
