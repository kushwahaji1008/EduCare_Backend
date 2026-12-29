using EduCore.BuildingBlocks.Abstractions.Entitlements;
using EduCore.BuildingBlocks.Security;

using EduCore.Modules.Students.Contracts;
using EduCore.Modules.Students.Models;

using EduCore.Modules.Students.Services;

using Microsoft.AspNetCore.Http;

using Microsoft.AspNetCore.Mvc;

using Microsoft.AspNetCore.RateLimiting;



namespace EduCore.Modules.Students.Controllers.V1;



[ApiController]

[Route("")]

[RequireEntitlement(EntitlementKeys.Core)]
public sealed class StudentsController([FromServices] StudentsAppService service) : ControllerBase

{

    [HttpGet("/api/v1/students")]

    public async Task<IResult> ListStudentsAsync([FromQuery] StudentStatus? status, [FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] string? search, CancellationToken ct)

        => (await service.ListStudentsAsync(status, page, pageSize, search, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/students/my-children")]

    public async Task<IResult> ListMyChildrenAsync(CancellationToken ct)

        => (await service.ListMyChildrenAsync(ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/students/{studentId:guid}")]

    public async Task<IResult> GetStudentDetailAsync([FromRoute] Guid studentId, CancellationToken ct)

        => (await service.GetStudentDetailAsync(studentId, ct)).ToHttpResult(HttpContext);



    [HttpPut("/api/v1/students/{studentId:guid}/profile")]

    public async Task<IResult> UpdateStudentProfileAsync([FromRoute] Guid studentId, [FromBody] UpdateStudentProfileRequest request, CancellationToken ct)

        => (await service.UpdateStudentProfileAsync(studentId, request, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/students/{studentId:guid}/guardians")]

    public async Task<IResult> AddGuardianAsync([FromRoute] Guid studentId, [FromBody] AddGuardianLinkRequest request, CancellationToken ct)

        => (await service.AddGuardianAsync(studentId, request, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/students/{studentId:guid}/transfers")]

    public async Task<IResult> RecordTransferAsync([FromRoute] Guid studentId, [FromBody] StudentTransferRequest request, CancellationToken ct)

        => (await service.RecordTransferAsync(studentId, request, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/students/{studentId:guid}/notes")]

    public async Task<IResult> AddNoteAsync([FromRoute] Guid studentId, [FromBody] AddStudentNoteRequest request, CancellationToken ct)

        => (await service.AddNoteAsync(studentId, request, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/students/{studentId:guid}/documents")]
    [IgnoreAntiforgeryToken]

    public async Task<IResult> UploadStudentDocumentAsync([FromRoute] Guid studentId, [FromForm] IFormFile file, [FromQuery] string documentType, CancellationToken ct)

        => (await service.UploadStudentDocumentAsync(studentId, file, documentType, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/students/{studentId:guid}/documents/{documentId:guid}/download")]

    public async Task<IResult> GetStudentDocumentDownloadUrlAsync([FromRoute] Guid studentId, [FromRoute] Guid documentId, CancellationToken ct)

        => (await service.GetStudentDocumentDownloadUrlAsync(studentId, documentId, ct)).ToHttpResult(HttpContext);



}

