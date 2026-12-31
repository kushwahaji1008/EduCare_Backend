namespace EduCare.Modules.Storage.Models;

public sealed record IssueDownloadTicketRequest(string ObjectKey, string FileName);

public sealed record CreateFileDownloadTicketRequest(bool Inline = false);
