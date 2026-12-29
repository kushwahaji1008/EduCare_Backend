using EduCore.BuildingBlocks.Abstractions.Entitlements;
using EduCore.BuildingBlocks.Security;
using EduCore.Modules.Learning.Models;
using EduCore.Modules.Learning.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EduCore.Modules.Learning.Controllers.V1;

[ApiController]
[Route("")]
public sealed class LearningController([FromServices] LearningAppService service) : ControllerBase
{
    [HttpGet("/api/v1/lms/courses")]
    [RequireEntitlement(EntitlementKeys.LearningLms)]
    public async Task<IResult> ListCoursesAsync(CancellationToken ct)
        => (await service.ListCoursesAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/lms/courses")]
    [RequireEntitlement(EntitlementKeys.LearningLms)]
    public async Task<IResult> CreateCourseAsync([FromBody] CreateLmsCourseRequest req, CancellationToken ct)
        => (await service.CreateCourseAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/lms/courses/{courseId:guid}/modules")]
    [RequireEntitlement(EntitlementKeys.LearningLms)]
    public async Task<IResult> CreateModuleAsync([FromRoute] Guid courseId, [FromBody] CreateModuleRequest req, CancellationToken ct)
        => (await service.CreateModuleAsync(courseId, req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/lms/modules/{moduleId:guid}/lessons")]
    [RequireEntitlement(EntitlementKeys.LearningLms)]
    public async Task<IResult> CreateLessonAsync([FromRoute] Guid moduleId, [FromBody] CreateLessonRequest req, CancellationToken ct)
        => (await service.CreateLessonAsync(moduleId, req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/lms/lessons/{lessonId:guid}/complete")]
    [RequireEntitlement(EntitlementKeys.LearningLms)]
    public async Task<IResult> CompleteLessonAsync([FromRoute] Guid lessonId, [FromBody] CompleteLessonRequest req, CancellationToken ct)
        => (await service.CompleteLessonAsync(lessonId, req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/lms/courses/{courseId:guid}/progress/{studentId:guid}")]
    [RequireEntitlement(EntitlementKeys.LearningLms)]
    public async Task<IResult> GetCourseProgressAsync([FromRoute] Guid courseId, [FromRoute] Guid studentId, CancellationToken ct)
        => (await service.GetCourseProgressAsync(courseId, studentId, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/lms/assignments")]
    [RequireEntitlement(EntitlementKeys.LearningLms)]
    public async Task<IResult> ListAssignmentsAsync(CancellationToken ct)
        => (await service.ListAssignmentsAsync(ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/lms/assignments/{assignmentId:guid}")]
    [HttpGet("/api/v1/homework/{assignmentId:guid}")]
    [RequireEntitlement(EntitlementKeys.LearningLms)]
    public async Task<IResult> GetAssignmentAsync([FromRoute] Guid assignmentId, CancellationToken ct)
        => (await service.GetAssignmentAsync(assignmentId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/lms/assignments")]
    [RequireEntitlement(EntitlementKeys.LearningLms)]
    public async Task<IResult> CreateAssignmentAsync([FromBody] CreateAssignmentRequest req, CancellationToken ct)
        => (await service.CreateAssignmentAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/lms/assignments/{assignmentId:guid}/submissions")]
    [RequireEntitlement(EntitlementKeys.LearningLms)]
    public async Task<IResult> SubmitAssignmentAsync([FromRoute] Guid assignmentId, [FromBody] SubmitAssignmentRequest req, CancellationToken ct)
        => (await service.SubmitAssignmentAsync(assignmentId, req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/lms/submissions/{submissionId:guid}/grade")]
    [RequireEntitlement(EntitlementKeys.LearningLms)]
    public async Task<IResult> GradeSubmissionAsync([FromRoute] Guid submissionId, [FromBody] GradeSubmissionRequest req, CancellationToken ct)
        => (await service.GradeSubmissionAsync(submissionId, req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/lms/doubts")]
    [RequireEntitlement(EntitlementKeys.LearningLms)]
    public async Task<IResult> ListDoubtsAsync(CancellationToken ct)
        => (await service.ListDoubtsAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/lms/doubts")]
    [RequireEntitlement(EntitlementKeys.LearningLms)]
    public async Task<IResult> CreateDoubtAsync([FromBody] CreateDoubtRequest req, CancellationToken ct)
        => (await service.CreateDoubtAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/lms/doubts/{doubtId:guid}/answer")]
    [RequireEntitlement(EntitlementKeys.LearningLms)]
    public async Task<IResult> AnswerDoubtAsync([FromRoute] Guid doubtId, [FromBody] AnswerDoubtRequest req, CancellationToken ct)
        => (await service.AnswerDoubtAsync(doubtId, req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/coaching/batches")]
    [RequireEntitlement(EntitlementKeys.AcademicCoaching)]
    public async Task<IResult> ListCoachingBatchesAsync(CancellationToken ct)
        => (await service.ListCoachingBatchesAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/coaching/batches")]
    [RequireEntitlement(EntitlementKeys.AcademicCoaching)]
    public async Task<IResult> CreateCoachingBatchAsync([FromBody] CreateCoachingBatchRequest req, CancellationToken ct)
        => (await service.CreateCoachingBatchAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/coaching/batches/{batchId:guid}/trials")]
    [RequireEntitlement(EntitlementKeys.AcademicCoaching)]
    public async Task<IResult> BookTrialClassAsync([FromRoute] Guid batchId, [FromBody] BookTrialClassRequest req, CancellationToken ct)
        => (await service.BookTrialClassAsync(batchId, req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/coaching/batches/transfer")]
    [RequireEntitlement(EntitlementKeys.AcademicCoaching)]
    public async Task<IResult> TransferBatchAsync([FromBody] TransferBatchRequest req, CancellationToken ct)
        => (await service.TransferBatchAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/school/houses")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> ListHousesAsync(CancellationToken ct)
        => (await service.ListHousesAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/school/houses")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> CreateHouseAsync([FromBody] CreateSchoolHouseRequest req, CancellationToken ct)
        => (await service.CreateHouseAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/school/activities")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> ListActivitiesAsync(CancellationToken ct)
        => (await service.ListActivitiesAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/school/activities")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> CreateActivityAsync([FromBody] CreateSchoolActivityRequest req, CancellationToken ct)
        => (await service.CreateActivityAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/school/diary")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> ListDiaryAsync(CancellationToken ct)
        => (await service.ListDiaryAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/school/diary")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> CreateDiaryAsync([FromBody] CreateDiaryEntryRequest req, CancellationToken ct)
        => (await service.CreateDiaryAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/school/ptm")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> ListPtmAsync(CancellationToken ct)
        => (await service.ListPtmAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/school/ptm")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> BookPtmAsync([FromBody] BookPtmRequest req, CancellationToken ct)
        => (await service.BookPtmAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/school/certificates")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> ListCertificatesAsync(CancellationToken ct)
        => (await service.ListCertificatesAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/school/certificates")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> IssueCertificateAsync([FromBody] IssueCertificateRequest req, CancellationToken ct)
        => (await service.IssueCertificateAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/school/promotions")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> ListPromotionsAsync(CancellationToken ct)
        => (await service.ListPromotionsAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/school/promotions")]
    [RequireEntitlement(EntitlementKeys.AcademicSchool)]
    public async Task<IResult> RecordPromotionAsync([FromBody] RecordPromotionRequest req, CancellationToken ct)
        => (await service.RecordPromotionAsync(req, ct)).ToHttpResult(HttpContext);

}
