using EduCore.BuildingBlocks.Abstractions.Entitlements;
using EduCore.BuildingBlocks.Security;

using EduCore.Modules.Exam.Models;

using EduCore.Modules.Exam.Services;

using Microsoft.AspNetCore.Http;

using Microsoft.AspNetCore.Mvc;

using Microsoft.AspNetCore.RateLimiting;



namespace EduCore.Modules.Exam.Controllers.V1;



[ApiController]

[Route("")]

[RequireEntitlement(EntitlementKeys.ExamCore)]
public sealed class ExamsController([FromServices] ExamAppService service) : ControllerBase

{

    [HttpGet("/api/v1/exams/grading-scales")]

    public async Task<IResult> ListGradingScalesAsync(CancellationToken ct)

        => (await service.ListGradingScalesAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/exams/grading-scales")]

    public async Task<IResult> CreateGradingScaleAsync([FromBody] CreateGradingScaleRequest req, CancellationToken ct)

        => (await service.CreateGradingScaleAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/exams/test-series")]

    public async Task<IResult> ListTestSeriesAsync(CancellationToken ct)

        => (await service.ListTestSeriesAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/exams/test-series")]

    public async Task<IResult> CreateTestSeriesAsync([FromBody] CreateTestSeriesRequest req, CancellationToken ct)

        => (await service.CreateTestSeriesAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/exams")]

    public async Task<IResult> ListExamsAsync(CancellationToken ct)

        => (await service.ListExamsAsync(ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/exams/{examId:guid}")]
    public async Task<IResult> GetExamAsync([FromRoute] Guid examId, CancellationToken ct)
        => (await service.GetExamAsync(examId, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/report-cards/{studentId:guid}/{examId:guid}/pdf")]
    [HttpGet("/api/v1/exams/{examId:guid}/report-cards/{studentId:guid}/pdf")]
    public async Task<IResult> GetReportCardPdfAsync([FromRoute] Guid studentId, [FromRoute] Guid examId, CancellationToken ct)
        => (await service.GetReportCardPdfAsync(studentId, examId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/exams")]

    public async Task<IResult> CreateExamAsync([FromBody] CreateExamRequest req, CancellationToken ct)

        => (await service.CreateExamAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/exams/{examId:guid}/roster")]

    public async Task<IResult> AddExamRosterAsync([FromRoute] Guid examId, [FromBody] AddExamRosterRequest req, CancellationToken ct)

        => (await service.AddExamRosterAsync(examId, req, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/exams/{examId:guid}/subjects/{examSubjectId:guid}/marks")]

    public async Task<IResult> RecordExamMarksAsync([FromRoute] Guid examId, [FromRoute] Guid examSubjectId, [FromBody] RecordExamMarksRequest req, CancellationToken ct)

        => (await service.RecordExamMarksAsync(examId, examSubjectId, req, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/exams/{examId:guid}/subjects/{examSubjectId:guid}/marks/import-csv")]

    public async Task<IResult> ImportMarksCsvAsync([FromRoute] Guid examId, [FromRoute] Guid examSubjectId, [FromBody] ImportMarksCsvRequest req, CancellationToken ct)

        => (await service.ImportMarksCsvAsync(examId, examSubjectId, req, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/exams/{examId:guid}/subjects/{examSubjectId:guid}/marks/omr")]
    [RequireEntitlement(EntitlementKeys.ExamOmr)]

    public async Task<IResult> ProcessOmrSheetAsync([FromRoute] Guid examId, [FromRoute] Guid examSubjectId, [FromBody] ProcessOmrSheetRequest req, CancellationToken ct)

        => (await service.ProcessOmrSheetAsync(examId, examSubjectId, req, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/exams/{examId:guid}/submit-review")]

    public async Task<IResult> SubmitExamForReviewAsync([FromRoute] Guid examId, CancellationToken ct)

        => (await service.SubmitExamForReviewAsync(examId, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/exams/{examId:guid}/approve")]

    public async Task<IResult> ApproveExamAsync([FromRoute] Guid examId, CancellationToken ct)

        => (await service.ApproveExamAsync(examId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/exams/{examId:guid}/publish")]

    public async Task<IResult> PublishExamAsync([FromRoute] Guid examId, CancellationToken ct)

        => (await service.PublishExamAsync(examId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/exams/{examId:guid}/rankings")]

    public async Task<IResult> GetExamRankingsAsync([FromRoute] Guid examId, CancellationToken ct)

        => (await service.GetExamRankingsAsync(examId, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/exams/{examId:guid}/report-cards/{studentId:guid}")]
    public async Task<IResult> GetReportCardAsync([FromRoute] Guid examId, [FromRoute] Guid studentId, CancellationToken ct)
        => (await service.GetReportCardAsync(examId, studentId, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/results/student/{studentId:guid}")]
    public async Task<IResult> GetStudentResultByQueryAsync([FromRoute] Guid studentId, [FromQuery] Guid examId, CancellationToken ct)
        => (await service.GetReportCardAsync(examId, studentId, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/exams/reevaluations")]

    public async Task<IResult> RequestReevaluationAsync([FromBody] RequestReevaluationRequest req, CancellationToken ct)

        => (await service.RequestReevaluationAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/exams/reevaluations/{requestId:guid}/decision")]

    public async Task<IResult> DecideReevaluationAsync([FromRoute] Guid requestId, [FromBody] DecideReevaluationRequest req, CancellationToken ct)

        => (await service.DecideReevaluationAsync(requestId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/exams/questions")]

    public async Task<IResult> ListQuestionsAsync([FromQuery] string? subjectCode, CancellationToken ct)

        => (await service.ListQuestionsAsync(subjectCode, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/exams/questions")]

    public async Task<IResult> CreateQuestionAsync([FromBody] CreateQuestionRequest req, CancellationToken ct)

        => (await service.CreateQuestionAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/exams/blueprints")]

    public async Task<IResult> ListBlueprintsAsync(CancellationToken ct)

        => (await service.ListBlueprintsAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/exams/blueprints")]

    public async Task<IResult> CreateBlueprintAsync([FromBody] CreateBlueprintRequest req, CancellationToken ct)

        => (await service.CreateBlueprintAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/exams/{examId:guid}/online-attempts")]

    public async Task<IResult> StartOnlineAttemptAsync([FromRoute] Guid examId, CancellationToken ct)

        => (await service.StartOnlineAttemptAsync(examId, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/exams/online-attempts/{attemptId:guid}/submit")]

    public async Task<IResult> SubmitOnlineAttemptAsync([FromRoute] Guid attemptId, [FromBody] SubmitOnlineAttemptRequest req, CancellationToken ct)

        => (await service.SubmitOnlineAttemptAsync(attemptId, req, ct)).ToHttpResult(HttpContext);



}

