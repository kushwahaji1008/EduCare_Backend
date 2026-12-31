using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Platform.Models;
using EduCare.Modules.Platform.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EduCare.Modules.Platform.Controllers.V1;

[ApiController]
[Route("/api/v1/platform/billing")]
public sealed class PlatformBillingController([FromServices] PlatformBillingAppService service) : ControllerBase
{
    [HttpGet("invoices")]
    public async Task<IResult> ListInvoicesAsync([FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] Guid? tenantId, CancellationToken cancellationToken)
        => (await service.ListInvoicesAsync(page, pageSize, tenantId, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("invoices")]
    public async Task<IResult> CreateInvoiceAsync([FromBody] CreateSaasInvoiceRequest request, CancellationToken cancellationToken)
        => (await service.CreateInvoiceAsync(request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("invoices/{invoiceId:guid}")]
    public async Task<IResult> GetInvoiceAsync([FromRoute] Guid invoiceId, CancellationToken cancellationToken)
        => (await service.GetInvoiceAsync(invoiceId, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("invoices/{invoiceId:guid}/payments")]
    public async Task<IResult> RecordPaymentAsync([FromRoute] Guid invoiceId, [FromBody] RecordSaasPaymentRequest request, CancellationToken cancellationToken)
        => (await service.RecordPaymentAsync(invoiceId, request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("invoices/{invoiceId:guid}/refunds")]
    public async Task<IResult> RequestRefundAsync([FromRoute] Guid invoiceId, [FromBody] RequestSaasRefundRequest request, CancellationToken cancellationToken)
        => (await service.RequestRefundAsync(invoiceId, request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("refunds/{transactionId:guid}/decision")]
    public async Task<IResult> DecideRefundAsync([FromRoute] Guid transactionId, [FromBody] DecideSaasRefundRequest request, CancellationToken cancellationToken)
        => (await service.DecideRefundAsync(transactionId, request, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpPost("invoices/{invoiceId:guid}/void")]
    public async Task<IResult> VoidInvoiceAsync([FromRoute] Guid invoiceId, CancellationToken cancellationToken)
        => (await service.VoidInvoiceAsync(invoiceId, HttpContext.TraceIdentifier, cancellationToken)).ToHttpResult(HttpContext);

    [HttpGet("reports/summary")]
    public async Task<IResult> GetSummaryReportAsync(CancellationToken cancellationToken)
        => (await service.GetSummaryReportAsync(cancellationToken)).ToHttpResult(HttpContext);
}
