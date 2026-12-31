using System.Text;
using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Students.Contracts;
using EduCare.Modules.Students.Models;
using EduCare.Modules.Students.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EduCare.Modules.Students.Controllers.V1;

[ApiController]
[Route("")]
[RequireEntitlement(EntitlementKeys.Core)]
public sealed class StudentsController(
    [FromServices] StudentsAppService service,
    [FromServices] StudentBulkImportService bulkImport) : ControllerBase
{
    [HttpGet("/api/v1/students/summary")]
    public async Task<IResult> GetSummaryAsync(CancellationToken ct)
        => (await service.GetSummaryAsync(ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/students")]
    public async Task<IResult> ListStudentsAsync(
        [FromQuery] StudentStatus? status,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        [FromQuery] string? search,
        [FromQuery] Guid? branchId,
        [FromQuery] string? sessionName,
        CancellationToken ct)
        => (await service.ListStudentsAsync(status, page, pageSize, search, branchId, sessionName, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/students")]
    public async Task<IResult> CreateStudentAsync([FromBody] CreateStudentRequest request, CancellationToken ct)
        => (await service.CreateStudentAsync(request, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/students/my-children")]
    [HttpGet("/api/v1/guardians/me/children")]
    public async Task<IResult> ListMyChildrenAsync(CancellationToken ct)
        => (await service.ListMyChildrenAsync(ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/students/{studentId:guid}")]
    public async Task<IResult> GetStudentDetailAsync([FromRoute] Guid studentId, CancellationToken ct)
        => (await service.GetStudentDetailAsync(studentId, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/students/{studentId:guid}")]
    public async Task<IResult> UpdateStudentAsync([FromRoute] Guid studentId, [FromBody] UpdateStudentRequest request, CancellationToken ct)
        => (await service.UpdateStudentAsync(studentId, request, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/students/{studentId:guid}/profile")]
    public async Task<IResult> UpdateStudentProfileAsync([FromRoute] Guid studentId, [FromBody] UpdateStudentProfileRequest request, CancellationToken ct)
        => (await service.UpdateStudentProfileAsync(studentId, request, ct)).ToHttpResult(HttpContext);

    [HttpPatch("/api/v1/students/{studentId:guid}/status")]
    public async Task<IResult> ChangeStatusAsync([FromRoute] Guid studentId, [FromBody] ChangeStudentStatusRequest request, CancellationToken ct)
        => (await service.ChangeStatusAsync(studentId, request, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/students/{studentId:guid}/lifecycle-history")]
    public async Task<IResult> GetLifecycleHistoryAsync([FromRoute] Guid studentId, CancellationToken ct)
        => (await service.GetLifecycleHistoryAsync(studentId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/students/{studentId:guid}/promote")]
    public async Task<IResult> PromoteStudentAsync([FromRoute] Guid studentId, [FromBody] PromoteStudentRequest request, CancellationToken ct)
        => (await service.PromoteStudentAsync(studentId, request, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/students/{studentId:guid}/transfers")]
    [HttpPost("/api/v1/students/{studentId:guid}/transfer")]
    public async Task<IResult> RecordTransferAsync([FromRoute] Guid studentId, [FromBody] StudentTransferRequest request, CancellationToken ct)
        => (await service.RecordTransferAsync(studentId, request, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/students/{studentId:guid}/guardians")]
    public async Task<IResult> ListGuardiansAsync([FromRoute] Guid studentId, CancellationToken ct)
        => (await service.ListGuardiansAsync(studentId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/students/{studentId:guid}/guardians")]
    public async Task<IResult> AddGuardianAsync([FromRoute] Guid studentId, [FromBody] AddGuardianLinkRequest request, CancellationToken ct)
        => (await service.AddGuardianAsync(studentId, request, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/students/{studentId:guid}/guardians/{guardianId:guid}")]
    public async Task<IResult> UpdateGuardianLinkAsync([FromRoute] Guid studentId, [FromRoute] Guid guardianId, [FromBody] UpdateGuardianLinkRequest request, CancellationToken ct)
        => (await service.UpdateGuardianLinkAsync(studentId, guardianId, request, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpDelete("/api/v1/students/{studentId:guid}/guardians/{guardianId:guid}")]
    public async Task<IResult> UnlinkGuardianAsync([FromRoute] Guid studentId, [FromRoute] Guid guardianId, CancellationToken ct)
        => (await service.UnlinkGuardianAsync(studentId, guardianId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/students/{studentId:guid}/notes")]
    public async Task<IResult> ListNotesAsync([FromRoute] Guid studentId, CancellationToken ct)
        => (await service.ListNotesAsync(studentId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/students/{studentId:guid}/notes")]
    public async Task<IResult> AddNoteAsync([FromRoute] Guid studentId, [FromBody] AddStudentNoteRequest request, CancellationToken ct)
        => (await service.AddNoteAsync(studentId, request, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/students/{studentId:guid}/notes/{noteId:guid}")]
    public async Task<IResult> UpdateNoteAsync([FromRoute] Guid studentId, [FromRoute] Guid noteId, [FromBody] UpdateStudentNoteRequest request, CancellationToken ct)
        => (await service.UpdateNoteAsync(studentId, noteId, request, ct)).ToHttpResult(HttpContext);

    [HttpDelete("/api/v1/students/{studentId:guid}/notes/{noteId:guid}")]
    public async Task<IResult> DeleteNoteAsync([FromRoute] Guid studentId, [FromRoute] Guid noteId, CancellationToken ct)
        => (await service.DeleteNoteAsync(studentId, noteId, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/students/{studentId:guid}/documents")]
    public async Task<IResult> ListDocumentsAsync([FromRoute] Guid studentId, CancellationToken ct)
        => (await service.ListDocumentsAsync(studentId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/students/{studentId:guid}/documents")]
    [IgnoreAntiforgeryToken]
    public async Task<IResult> UploadStudentDocumentAsync([FromRoute] Guid studentId, [FromForm] IFormFile file, [FromQuery] string documentType, CancellationToken ct)
        => (await service.UploadStudentDocumentAsync(studentId, file, documentType, ct)).ToHttpResult(HttpContext);

    [HttpDelete("/api/v1/students/{studentId:guid}/documents/{documentId:guid}")]
    public async Task<IResult> DeleteDocumentAsync([FromRoute] Guid studentId, [FromRoute] Guid documentId, CancellationToken ct)
        => (await service.DeleteDocumentAsync(studentId, documentId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/students/{studentId:guid}/documents/{documentId:guid}/download")]
    public async Task<IResult> GetStudentDocumentDownloadUrlAsync([FromRoute] Guid studentId, [FromRoute] Guid documentId, CancellationToken ct)
        => (await service.GetStudentDocumentDownloadUrlAsync(studentId, documentId, ct)).ToHttpResult(HttpContext);

    // ---- Bulk CSV Import ----
    [HttpGet("/api/v1/students/bulk-import/template")]
    public IResult DownloadBulkImportTemplate()
        => Results.File(Encoding.UTF8.GetBytes(StudentBulkImportService.BuildCsvTemplate()), "text/csv", "educare-students-template.csv");

    [HttpPost("/api/v1/students/bulk-import")]
    [IgnoreAntiforgeryToken]
    public async Task<IResult> StageBulkImportAsync([FromForm] IFormFile? file, [FromForm] Guid branchId, CancellationToken ct)
        => (await bulkImport.StageCsvImportAsync(file, branchId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/students/bulk-import/{jobId:guid}")]
    public async Task<IResult> GetImportJobAsync([FromRoute] Guid jobId, CancellationToken ct)
        => (await bulkImport.GetJobAsync(jobId, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/students/bulk-import/{jobId:guid}/errors")]
    public async Task<IResult> GetImportJobErrorsAsync([FromRoute] Guid jobId, CancellationToken ct)
        => (await bulkImport.GetJobErrorsAsync(jobId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/students/bulk-import/{jobId:guid}/confirm")]
    public async Task<IResult> ConfirmImportJobAsync([FromRoute] Guid jobId, CancellationToken ct)
        => (await bulkImport.ConfirmJobAsync(jobId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/students/bulk-import/{jobId:guid}/cancel")]
    public async Task<IResult> CancelImportJobAsync([FromRoute] Guid jobId, CancellationToken ct)
        => (await bulkImport.CancelJobAsync(jobId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);
}
