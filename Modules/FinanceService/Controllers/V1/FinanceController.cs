using EduCore.BuildingBlocks.Abstractions.Entitlements;
using EduCore.BuildingBlocks.Security;

using EduCore.Modules.Finance.Models;

using EduCore.Modules.Finance.Services;

using Microsoft.AspNetCore.Http;

using Microsoft.AspNetCore.Mvc;

using Microsoft.AspNetCore.RateLimiting;



namespace EduCore.Modules.Finance.Controllers.V1;



[ApiController]

[Route("")]

public sealed class FinanceController([FromServices] FinanceAppService service) : ControllerBase

{

    [HttpGet("/api/v1/fees/categories")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]

    public async Task<IResult> ListFeeCategoriesAsync(CancellationToken ct)

        => (await service.ListFeeCategoriesAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/fees/categories")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]

    public async Task<IResult> CreateFeeCategoryAsync([FromBody] CreateFeeCategoryRequest req, CancellationToken ct)

        => (await service.CreateFeeCategoryAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/fees/structures")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]

    public async Task<IResult> ListFeeStructuresAsync(CancellationToken ct)

        => (await service.ListFeeStructuresAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/fees/structures")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]

    public async Task<IResult> CreateFeeStructureAsync([FromBody] CreateFeeStructureRequest req, CancellationToken ct)

        => (await service.CreateFeeStructureAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/fees/invoices")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]

    public async Task<IResult> ListInvoicesAsync([FromQuery] Guid? studentId, CancellationToken ct)

        => (await service.ListInvoicesAsync(studentId, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/fees/invoices/{invoiceId:guid}")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]

    public async Task<IResult> GetInvoiceAsync([FromRoute] Guid invoiceId, CancellationToken ct)

        => (await service.GetInvoiceAsync(invoiceId, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/fees/invoices")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]

    public async Task<IResult> CreateInvoiceAsync([FromBody] CreateInvoiceRequest req, CancellationToken ct)

        => (await service.CreateInvoiceAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/fees/concessions")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]

    public async Task<IResult> RequestConcessionAsync([FromBody] RequestConcessionRequest req, CancellationToken ct)

        => (await service.RequestConcessionAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/fees/concessions/{concessionId:guid}/decision")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]

    public async Task<IResult> DecideConcessionAsync([FromRoute] Guid concessionId, [FromBody] DecideApprovalRequest req, CancellationToken ct)

        => (await service.DecideConcessionAsync(concessionId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/payments")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]

    public async Task<IResult> ListPaymentsAsync(CancellationToken ct)

        => (await service.ListPaymentsAsync(ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/payments/{paymentId:guid}")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> GetPaymentAsync([FromRoute] Guid paymentId, CancellationToken ct)
        => (await service.GetPaymentAsync(paymentId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/payments/{paymentId:guid}/allocate")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> AllocatePaymentAsync([FromRoute] Guid paymentId, [FromBody] AllocatePaymentRequest req, CancellationToken ct)
        => (await service.AllocatePaymentAsync(paymentId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/receipts/{receiptId:guid}/pdf")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> GetReceiptPdfAsync([FromRoute] Guid receiptId, CancellationToken ct)
        => (await service.GetReceiptPdfAsync(receiptId, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/accounting/reports/balance-sheet")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]
    public async Task<IResult> GetBalanceSheetAsync(CancellationToken ct)
        => (await service.GetBalanceSheetAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/payments")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]

    public async Task<IResult> RecordPaymentAsync([FromBody] RecordPaymentRequest req, CancellationToken ct)

        => (await service.RecordPaymentAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/payments/gateway/order")]
    [RequireEntitlement(EntitlementKeys.FinanceOnlinePayments)]

    public async Task<IResult> CreateGatewayOrderAsync([FromBody] CreateGatewayOrderRequest req, CancellationToken ct)

        => (await service.CreateGatewayOrderAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/payments/webhooks/razorpay")]
    [SkipEntitlement]
    public async Task<IResult> HandleRazorpayWebhookAsync(
        [FromHeader(Name = "X-Razorpay-Signature")] string? signatureHeader,
        [FromHeader(Name = "X-Razorpay-Event-Id")] string? eventIdHeader,
        CancellationToken ct)
    {
        using var reader = new StreamReader(HttpContext.Request.Body);
        string rawBody = await reader.ReadToEndAsync(ct);
        return (await service.HandleRazorpayWebhookAsync(rawBody, signatureHeader, eventIdHeader, ct)).ToHttpResult(HttpContext);
    }



    [HttpPost("/api/v1/payments/receipts/{receiptId:guid}/reissue")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]

    public async Task<IResult> ReissueReceiptAsync([FromRoute] Guid receiptId, [FromBody] CancelReissueReceiptRequest req, CancellationToken ct)

        => (await service.ReissueReceiptAsync(receiptId, req, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/refunds")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]

    public async Task<IResult> ListRefundsAsync(CancellationToken ct)

        => (await service.ListRefundsAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/refunds")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]

    public async Task<IResult> RequestRefundAsync([FromBody] RequestRefundRequest req, CancellationToken ct)

        => (await service.RequestRefundAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/refunds/{refundId:guid}/decision")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]

    public async Task<IResult> DecideRefundAsync([FromRoute] Guid refundId, [FromBody] DecideApprovalRequest req, CancellationToken ct)

        => (await service.DecideRefundAsync(refundId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/accounting/accounts")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]

    public async Task<IResult> ListAccountsAsync(CancellationToken ct)

        => (await service.ListAccountsAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/accounting/accounts")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]

    public async Task<IResult> CreateAccountAsync([FromBody] CreateAccountRequest req, CancellationToken ct)

        => (await service.CreateAccountAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/accounting/journals")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]

    public async Task<IResult> ListJournalsAsync(CancellationToken ct)

        => (await service.ListJournalsAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/accounting/journals")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]

    public async Task<IResult> PostJournalAsync([FromBody] PostJournalRequest req, CancellationToken ct)

        => (await service.PostJournalAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/accounting/journals/{journalId:guid}/reverse")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]

    public async Task<IResult> ReverseJournalAsync([FromRoute] Guid journalId, CancellationToken ct)

        => (await service.ReverseJournalAsync(journalId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/accounting/vendors")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]

    public async Task<IResult> ListVendorsAsync(CancellationToken ct)

        => (await service.ListVendorsAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/accounting/vendors")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]

    public async Task<IResult> CreateVendorAsync([FromBody] CreateVendorRequest req, CancellationToken ct)

        => (await service.CreateVendorAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/accounting/expenses")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]

    public async Task<IResult> ListExpensesAsync(CancellationToken ct)

        => (await service.ListExpensesAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/accounting/expenses")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]

    public async Task<IResult> CreateExpenseAsync([FromBody] CreateExpenseRequest req, CancellationToken ct)

        => (await service.CreateExpenseAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/accounting/reports/trial-balance")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]

    public async Task<IResult> GetTrialBalanceAsync(CancellationToken ct)

        => (await service.GetTrialBalanceAsync(ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/accounting/reports/income-expenditure")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]

    public async Task<IResult> GetIncomeExpenditureAsync(CancellationToken ct)

        => (await service.GetIncomeExpenditureAsync(ct)).ToHttpResult(HttpContext);



}

