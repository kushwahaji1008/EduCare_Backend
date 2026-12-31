using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Finance.Models;
using EduCare.Modules.Finance.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EduCare.Modules.Finance.Controllers.V1;

[ApiController]
[Route("")]
public sealed class FinanceController(
    [FromServices] FinanceAppService service,
    [FromServices] FinanceAccountingService accounting) : ControllerBase
{
    // ─── DASHBOARD & PORTAL ─────────────────────────────────────────────────

    [HttpGet("/api/v1/finance/dashboard")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> GetDashboardAsync(
        [FromQuery] Guid? branchId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct)
        => (await service.GetDashboardAsync(branchId, from, to, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/finance/portal/my-fees")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> GetPortalMyFeesAsync([FromQuery] Guid? studentId, CancellationToken ct)
        => (await service.GetPortalMyFeesAsync(studentId, ct)).ToHttpResult(HttpContext);

    // ─── FEE CATEGORIES & STRUCTURES ────────────────────────────────────────

    [HttpGet("/api/v1/finance/fee-categories")]
    [HttpGet("/api/v1/fees/categories")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> ListFeeCategoriesAsync(CancellationToken ct)
        => (await service.ListFeeCategoriesAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/fee-categories")]
    [HttpPost("/api/v1/fees/categories")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> CreateFeeCategoryAsync([FromBody] CreateFeeCategoryRequest req, CancellationToken ct)
        => (await service.CreateFeeCategoryAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/finance/fee-structures")]
    [HttpGet("/api/v1/fees/structures")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> ListFeeStructuresAsync(CancellationToken ct)
        => (await service.ListFeeStructuresAsync(ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/finance/fee-structures/{id:guid}")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> GetFeeStructureAsync([FromRoute] Guid id, CancellationToken ct)
        => (await service.GetFeeStructureAsync(id, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/fee-structures")]
    [HttpPost("/api/v1/fees/structures")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> CreateFeeStructureAsync([FromBody] CreateFeeStructureRequest req, CancellationToken ct)
        => (await service.CreateFeeStructureAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/finance/fee-structures/{id:guid}")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> UpdateFeeStructureAsync([FromRoute] Guid id, [FromBody] UpdateFeeStructureRequest req, CancellationToken ct)
        => (await service.UpdateFeeStructureAsync(id, req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/fee-structures/{id:guid}/assign-students")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> AssignStudentsToStructureAsync([FromRoute] Guid id, [FromBody] AssignStudentsToStructureRequest req, CancellationToken ct)
        => (await service.AssignStudentsToStructureAsync(id, req, ct)).ToHttpResult(HttpContext);

    // ─── INVOICES ───────────────────────────────────────────────────────────

    [HttpGet("/api/v1/finance/invoices")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> ListFinanceInvoicesAsync(
        [FromQuery] Guid? studentId, [FromQuery] Guid? branchId, [FromQuery] string? status,
        [FromQuery] bool overdueOnly = false, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
        => (await service.ListInvoicesAsync(studentId, branchId, status, overdueOnly, search, page, pageSize, pagedShape: true, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/fees/invoices")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> ListInvoicesLegacyAsync([FromQuery] Guid? studentId, CancellationToken ct)
        => (await service.ListInvoicesAsync(studentId, null, null, false, null, 1, 100, pagedShape: false, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/finance/invoices/{invoiceId:guid}")]
    [HttpGet("/api/v1/fees/invoices/{invoiceId:guid}")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> GetInvoiceAsync([FromRoute] Guid invoiceId, CancellationToken ct)
        => (await service.GetInvoiceAsync(invoiceId, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/finance/invoices/{invoiceId:guid}/pdf")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> GetInvoicePdfAsync([FromRoute] Guid invoiceId, CancellationToken ct)
        => (await service.GetInvoicePdfAsync(invoiceId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/invoices/generate")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> GenerateInvoicesAsync([FromBody] GenerateInvoicesRequest req, CancellationToken ct)
        => (await service.GenerateInvoicesAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/invoices")]
    [HttpPost("/api/v1/fees/invoices")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> CreateInvoiceAsync([FromBody] CreateInvoiceRequest req, CancellationToken ct)
        => (await service.CreateInvoiceAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/invoices/{invoiceId:guid}/fines")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> ApplyFineAsync([FromRoute] Guid invoiceId, [FromBody] ApplyFineRequest req, CancellationToken ct)
        => (await service.ApplyFineAsync(invoiceId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/invoices/{invoiceId:guid}/void")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> VoidInvoiceAsync([FromRoute] Guid invoiceId, [FromBody] VoidInvoiceRequest req, CancellationToken ct)
        => (await service.VoidInvoiceAsync(invoiceId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    // ─── CONCESSIONS ────────────────────────────────────────────────────────

    [HttpGet("/api/v1/finance/concessions")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> ListConcessionsAsync([FromQuery] string? status, CancellationToken ct)
        => (await service.ListConcessionsAsync(status, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/invoices/{invoiceId:guid}/concessions")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> RequestInvoiceConcessionAsync([FromRoute] Guid invoiceId, [FromBody] RequestConcessionRequest req, CancellationToken ct)
        => (await service.RequestConcessionAsync(req with { FeeInvoiceId = invoiceId }, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/fees/concessions")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> RequestConcessionAsync([FromBody] RequestConcessionRequest req, CancellationToken ct)
        => (await service.RequestConcessionAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/concessions/{concessionId:guid}/decision")]
    [HttpPost("/api/v1/fees/concessions/{concessionId:guid}/decision")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> DecideConcessionAsync([FromRoute] Guid concessionId, [FromBody] DecideApprovalRequest req, CancellationToken ct)
        => (await service.DecideConcessionAsync(concessionId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    // ─── PAYMENTS & RECEIPTS ────────────────────────────────────────────────

    [HttpGet("/api/v1/finance/payments")]
    [HttpGet("/api/v1/payments")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> ListPaymentsAsync([FromQuery] Guid? studentId, [FromQuery] Guid? branchId, CancellationToken ct)
        => (await service.ListPaymentsAsync(studentId, branchId, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/finance/payments/{paymentId:guid}")]
    [HttpGet("/api/v1/payments/{paymentId:guid}")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> GetPaymentAsync([FromRoute] Guid paymentId, CancellationToken ct)
        => (await service.GetPaymentAsync(paymentId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/payments/offline")]
    [HttpPost("/api/v1/payments")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> RecordPaymentAsync([FromBody] RecordPaymentRequest req, CancellationToken ct)
        => (await service.RecordPaymentAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/payments/{paymentId:guid}/allocate")]
    [HttpPost("/api/v1/payments/{paymentId:guid}/allocate")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> AllocatePaymentAsync([FromRoute] Guid paymentId, [FromBody] AllocatePaymentRequest req, CancellationToken ct)
        => (await service.AllocatePaymentAsync(paymentId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/finance/payments/{paymentId:guid}/receipt")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> GetPaymentReceiptPdfAsync([FromRoute] Guid paymentId, CancellationToken ct)
        => (await service.GetReceiptPdfAsync(paymentId, byPaymentId: true, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/receipts/{receiptId:guid}/pdf")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> GetReceiptPdfAsync([FromRoute] Guid receiptId, CancellationToken ct)
        => (await service.GetReceiptPdfAsync(receiptId, byPaymentId: false, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/payments/receipts/{receiptId:guid}/reissue")]
    [HttpPost("/api/v1/payments/receipts/{receiptId:guid}/reissue")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> ReissueReceiptAsync([FromRoute] Guid receiptId, [FromBody] CancelReissueReceiptRequest req, CancellationToken ct)
        => (await service.ReissueReceiptAsync(receiptId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    // ─── ONLINE PAYMENTS & WEBHOOKS ─────────────────────────────────────────

    [HttpPost("/api/v1/finance/payments/online/create-order")]
    [HttpPost("/api/v1/payments/gateway/order")]
    [RequireEntitlement(EntitlementKeys.FinanceOnlinePayments)]
    public async Task<IResult> CreateGatewayOrderAsync([FromBody] CreateGatewayOrderRequest req, CancellationToken ct)
        => (await service.CreateGatewayOrderAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/payments/online/verify")]
    [RequireEntitlement(EntitlementKeys.FinanceOnlinePayments)]
    public async Task<IResult> VerifyGatewayPaymentAsync([FromBody] VerifyGatewayPaymentRequest req, CancellationToken ct)
        => (await service.VerifyGatewayPaymentAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/webhooks/{provider}")]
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

    // ─── REFUNDS ────────────────────────────────────────────────────────────

    [HttpGet("/api/v1/finance/refunds")]
    [HttpGet("/api/v1/refunds")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> ListRefundsAsync(CancellationToken ct)
        => (await service.ListRefundsAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/refunds")]
    [HttpPost("/api/v1/refunds")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> RequestRefundAsync([FromBody] RequestRefundRequest req, CancellationToken ct)
        => (await service.RequestRefundAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/refunds/{refundId:guid}/approve")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> ApproveRefundAsync([FromRoute] Guid refundId, [FromBody] DecideApprovalRequest? req, CancellationToken ct)
        => (await service.DecideRefundAsync(refundId, new DecideApprovalRequest(true, req?.Remarks), HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/refunds/{refundId:guid}/reject")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> RejectRefundAsync([FromRoute] Guid refundId, [FromBody] DecideApprovalRequest? req, CancellationToken ct)
        => (await service.DecideRefundAsync(refundId, new DecideApprovalRequest(false, req?.Remarks), HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/refunds/{refundId:guid}/decision")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> DecideRefundAsync([FromRoute] Guid refundId, [FromBody] DecideApprovalRequest req, CancellationToken ct)
        => (await service.DecideRefundAsync(refundId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    // ─── ACCOUNTING (ACCOUNTS, JOURNALS, VENDORS, EXPENSES, REPORTS) ────────

    [HttpGet("/api/v1/finance/accounting/accounts")]
    [HttpGet("/api/v1/accounting/accounts")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]
    public async Task<IResult> ListAccountsAsync(CancellationToken ct)
        => (await accounting.ListAccountsAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/accounting/accounts")]
    [HttpPost("/api/v1/accounting/accounts")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]
    public async Task<IResult> CreateAccountAsync([FromBody] CreateAccountRequest req, CancellationToken ct)
        => (await accounting.CreateAccountAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/accounting/accounts/seed-defaults")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]
    public async Task<IResult> SeedDefaultAccountsAsync(CancellationToken ct)
        => (await accounting.SeedDefaultAccountsAsync(ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/finance/accounting/journals")]
    [HttpGet("/api/v1/accounting/journals")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]
    public async Task<IResult> ListJournalsAsync(CancellationToken ct)
        => (await accounting.ListJournalsAsync(ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/finance/accounting/journals/{id:guid}")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]
    public async Task<IResult> GetJournalAsync([FromRoute] Guid id, CancellationToken ct)
        => (await accounting.GetJournalAsync(id, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/accounting/journals")]
    [HttpPost("/api/v1/accounting/journals")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]
    public async Task<IResult> PostJournalAsync([FromBody] PostJournalRequest req, CancellationToken ct)
        => (await accounting.CreateOrPostJournalAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/accounting/journals/{id:guid}/post")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]
    public async Task<IResult> PostDraftJournalAsync([FromRoute] Guid id, CancellationToken ct)
        => (await accounting.PostDraftJournalAsync(id, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/accounting/journals/{journalId:guid}/reverse")]
    [HttpPost("/api/v1/accounting/journals/{journalId:guid}/reverse")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]
    public async Task<IResult> ReverseJournalAsync([FromRoute] Guid journalId, CancellationToken ct)
        => (await accounting.ReverseJournalAsync(journalId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/finance/accounting/vendors")]
    [HttpGet("/api/v1/accounting/vendors")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]
    public async Task<IResult> ListVendorsAsync(CancellationToken ct)
        => (await accounting.ListVendorsAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/accounting/vendors")]
    [HttpPost("/api/v1/accounting/vendors")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]
    public async Task<IResult> CreateVendorAsync([FromBody] CreateVendorRequest req, CancellationToken ct)
        => (await accounting.CreateVendorAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/finance/accounting/expenses")]
    [HttpGet("/api/v1/accounting/expenses")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]
    public async Task<IResult> ListExpensesAsync([FromQuery] string? status, CancellationToken ct)
        => (await accounting.ListExpensesAsync(status, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/accounting/expenses")]
    [HttpPost("/api/v1/accounting/expenses")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]
    public async Task<IResult> CreateExpenseAsync([FromBody] CreateExpenseRequest req, CancellationToken ct)
        => (await accounting.CreateExpenseAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/accounting/expenses/{id:guid}/approve")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]
    public async Task<IResult> ApproveExpenseAsync([FromRoute] Guid id, [FromBody] DecideApprovalRequest? req, CancellationToken ct)
        => (await accounting.ApproveExpenseAsync(id, new DecideApprovalRequest(req?.Approve ?? true, req?.Remarks), HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/finance/accounting/expenses/{id:guid}/pay")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]
    public async Task<IResult> PayExpenseAsync([FromRoute] Guid id, [FromBody] PayExpenseRequest req, CancellationToken ct)
        => (await accounting.PayExpenseAsync(id, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    // ─── REPORTS ────────────────────────────────────────────────────────────

    [HttpGet("/api/v1/finance/accounting/reports/trial-balance")]
    [HttpGet("/api/v1/accounting/reports/trial-balance")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]
    public async Task<IResult> GetTrialBalanceAsync([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? format, CancellationToken ct)
        => (await accounting.GetTrialBalanceAsync(from, to, format, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/finance/accounting/reports/pnl")]
    [HttpGet("/api/v1/accounting/reports/income-expenditure")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]
    public async Task<IResult> GetIncomeExpenditureAsync([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? format, CancellationToken ct)
        => (await accounting.GetIncomeExpenditureAsync(from, to, format, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/finance/accounting/reports/balance-sheet")]
    [HttpGet("/api/v1/accounting/reports/balance-sheet")]
    [RequireEntitlement(EntitlementKeys.FinanceAccounting)]
    public async Task<IResult> GetBalanceSheetAsync([FromQuery] DateOnly? asOf, CancellationToken ct)
        => (await accounting.GetBalanceSheetAsync(asOf, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/finance/reports/outstanding-dues")]
    [RequireEntitlement(EntitlementKeys.FinanceFees)]
    public async Task<IResult> GetOutstandingDuesReportAsync([FromQuery] Guid? branchId, CancellationToken ct)
        => (await accounting.GetOutstandingDuesReportAsync(branchId, ct)).ToHttpResult(HttpContext);
}
