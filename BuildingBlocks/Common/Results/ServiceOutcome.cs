namespace EduCare.BuildingBlocks.Application.Results;

/// <summary>
/// Framework-agnostic outcome returned by module Services so Controllers stay thin
/// and Services never depend on HttpContext or ASP.NET Core MVC.
/// </summary>
public sealed record ServiceOutcome(
    int StatusCode,
    object? Body = null,
    string? Location = null,
    string? TextContent = null,
    string? ContentType = null,
    string? ErrorCode = null,
    string? Title = null,
    string? Detail = null,
    byte[]? FileBytes = null,
    string? FileName = null)
{
    public static ServiceOutcome Ok(object? body) => new(200, Body: body);
    public static ServiceOutcome Created(string location, object? body) => new(201, Body: body, Location: location);
    public static ServiceOutcome Text(string content, string contentType) => new(200, TextContent: content, ContentType: contentType);
    public static ServiceOutcome File(byte[] bytes, string contentType, string fileName) => new(200, FileBytes: bytes, ContentType: contentType, FileName: fileName);
    public static ServiceOutcome Fail(int statusCode, string errorCode, string title, string detail) =>
        new(statusCode, ErrorCode: errorCode, Title: title, Detail: detail);
}
