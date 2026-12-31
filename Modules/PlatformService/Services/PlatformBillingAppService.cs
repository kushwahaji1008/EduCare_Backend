using System.Globalization;
using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Pagination;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.Modules.Platform.Contracts;
using EduCare.Modules.Platform.Domain;
using EduCare.Modules.Platform.Models;
using EduCare.Modules.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace EduCare.Modules.Platform.Services;

/// <summary>
/// Manages SaaS subscription invoices, append-only immutable payment/refund/credit-note
/// transactions (no UPDATE/DELETE on financial ledger rows), maker-checker refunds,
/// and live MRR/ARR/GST summaries computed from PostgreSQL.
/// </summary>
public sealed class PlatformBillingAppService(
    PlatformDbContext db,
    IAuthorizationPolicyContext authz,
    IAuditEventRecorder audit,
    IClock clock)
{
    private (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) Authorize(params string[] anyOfPermissions)
    {
        var session = authz.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA required", "Enroll TOTP MFA before accessing SaaS billing.")); }
        if (!session.IsPlatformMode) { return (null, ServiceOutcome.Fail(403, "PLATFORM_SCOPE_REQUIRED", "Platform scope required", "This endpoint requires a Platform Admin session.")); }
        if (!anyOfPermissions.Any(authz.HasPermission))
        {
            return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission ({string.Join(" or ", anyOfPermissions)})."));
        }

        return (session, null);
    }

    private async Task<string> NextInvoiceNumberAsync(CancellationToken cancellationToken)
    {
        var conn = db.Database.GetDbConnection();
        if (conn.State != global::System.Data.ConnectionState.Open)
        {
            await conn.OpenAsync(cancellationToken);
        }

        await using var cmd = conn.CreateCommand();
        cmd.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        cmd.CommandText = "SELECT nextval('public.saas_invoice_seq');";
        long seq = Convert.ToInt64(await cmd.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
        return $"SAAS-{clock.UtcNow.Year}-{seq.ToString("D6", CultureInfo.InvariantCulture)}";
    }

    private static (decimal GrossPaid, decimal Refunded, decimal CreditNotes, decimal NetPaid, decimal BalanceDue, int PendingRefundCount, string DerivedStatus)
        ComputeBalance(SubscriptionInvoice invoice, IReadOnlyCollection<SubscriptionInvoiceTransaction> txns, DateTimeOffset now)
    {
        var decidedIds = txns
            .Where(t => t.RelatedTransactionId.HasValue && t.TransactionType is "Refund" or "CreditNote" or "RefundRejected")
            .Select(t => t.RelatedTransactionId!.Value)
            .ToHashSet();

        decimal grossPaid = txns.Where(t => t.TransactionType == "Payment" && t.Status == "Posted").Sum(t => t.Amount);
        decimal refunded = txns.Where(t => t.TransactionType == "Refund" && t.Status == "Posted").Sum(t => t.Amount);
        decimal creditNotes = txns.Where(t => t.TransactionType == "CreditNote" && t.Status == "Posted").Sum(t => t.Amount);
        decimal netPaid = grossPaid - refunded;
        decimal balanceDue = Math.Max(0m, invoice.TotalAmount - creditNotes - netPaid);
        int pendingRefunds = txns.Count(t => t.TransactionType is "RefundRequest" or "CreditNoteRequest" && !decidedIds.Contains(t.Id));

        string derivedStatus;
        if (string.Equals(invoice.Status, "Void", StringComparison.OrdinalIgnoreCase))
        {
            derivedStatus = "Void";
        }
        else if (invoice.TotalAmount > 0m && netPaid <= 0m && refunded > 0m)
        {
            derivedStatus = "Refunded";
        }
        else if (balanceDue == 0m)
        {
            derivedStatus = "Paid";
        }
        else if (invoice.DueAtUtc < now)
        {
            derivedStatus = "Overdue";
        }
        else if (netPaid > 0m || creditNotes > 0m)
        {
            derivedStatus = "PartiallyPaid";
        }
        else
        {
            derivedStatus = "Issued";
        }

        return (grossPaid, refunded, creditNotes, netPaid, balanceDue, pendingRefunds, derivedStatus);
    }

    public async Task<ServiceOutcome> ListInvoicesAsync(int? page, int? pageSize, Guid? tenantId, CancellationToken cancellationToken)
    {
        var (_, err) = Authorize(PermissionCodes.PlatformBillingInvoicesManage, PermissionCodes.PlatformBillingReportsRead);
        if (err is not null) { return err; }

        var paging = PageRequest.CreateClamped(page, pageSize);
        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        var query = db.SubscriptionInvoices.AsNoTracking();
        if (tenantId.HasValue) { query = query.Where(i => i.TenantId == tenantId.Value); }

        long total = await query.LongCountAsync(cancellationToken);
        var invoices = await query
            .OrderByDescending(i => i.IssuedAtUtc)
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .ToListAsync(cancellationToken);

        var invIds = invoices.Select(i => i.Id).ToList();
        var tenantIds = invoices.Select(i => i.TenantId).Distinct().ToList();
        var tenantMap = await db.Tenants.AsNoTracking().Where(t => tenantIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => new { t.Name, t.Slug }, cancellationToken);
        var txnsByInv = (await db.SubscriptionInvoiceTransactions.AsNoTracking()
            .Where(t => invIds.Contains(t.InvoiceId))
            .ToListAsync(cancellationToken))
            .GroupBy(t => t.InvoiceId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var items = invoices.Select(inv =>
        {
            var invTxns = txnsByInv.GetValueOrDefault(inv.Id, []);
            var b = ComputeBalance(inv, invTxns, now);
            return new
            {
                inv.Id,
                inv.InvoiceNumber,
                inv.TenantId,
                tenantName = tenantMap.TryGetValue(inv.TenantId, out var tm) ? tm.Name : "Unknown",
                tenantSlug = tenantMap.TryGetValue(inv.TenantId, out var ts) ? ts.Slug : "",
                inv.SubscriptionId,
                inv.Currency,
                inv.SubtotalAmount,
                inv.TaxAmount,
                inv.TotalAmount,
                grossPaid = b.GrossPaid,
                refundedAmount = b.Refunded,
                creditNoteAmount = b.CreditNotes,
                netPaid = b.NetPaid,
                balanceDue = b.BalanceDue,
                pendingRefundCount = b.PendingRefundCount,
                derivedStatus = b.DerivedStatus,
                inv.PeriodStartUtc,
                inv.PeriodEndUtc,
                inv.IssuedAtUtc,
                inv.DueAtUtc
            };
        }).ToList<object>();

        return ServiceOutcome.Ok(new PagedResponse<object>(items, paging.Page, paging.PageSize, total));
    }

    public async Task<ServiceOutcome> GetInvoiceAsync(Guid invoiceId, CancellationToken cancellationToken)
    {
        var (_, err) = Authorize(PermissionCodes.PlatformBillingInvoicesManage, PermissionCodes.PlatformBillingReportsRead);
        if (err is not null) { return err; }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var inv = await db.SubscriptionInvoices.AsNoTracking().FirstOrDefaultAsync(i => i.Id == invoiceId, cancellationToken);
        if (inv is null) { return ServiceOutcome.Fail(404, "INVOICE_NOT_FOUND", "Not found", "SaaS invoice not found."); }

        var tenant = await db.Tenants.AsNoTracking().Where(t => t.Id == inv.TenantId).Select(t => new { t.Name, t.Slug }).FirstOrDefaultAsync(cancellationToken);
        var txns = await db.SubscriptionInvoiceTransactions.AsNoTracking()
            .Where(t => t.InvoiceId == inv.Id)
            .OrderBy(t => t.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var decidedIds = txns
            .Where(t => t.RelatedTransactionId.HasValue && t.TransactionType is "Refund" or "CreditNote" or "RefundRejected")
            .Select(t => t.RelatedTransactionId!.Value)
            .ToHashSet();

        var b = ComputeBalance(inv, txns, clock.UtcNow);
        return ServiceOutcome.Ok(new
        {
            inv.Id,
            inv.InvoiceNumber,
            inv.TenantId,
            tenantName = tenant?.Name ?? "Unknown",
            tenantSlug = tenant?.Slug ?? "",
            inv.SubscriptionId,
            inv.Currency,
            inv.SubtotalAmount,
            inv.TaxAmount,
            inv.TotalAmount,
            grossPaid = b.GrossPaid,
            refundedAmount = b.Refunded,
            creditNoteAmount = b.CreditNotes,
            netPaid = b.NetPaid,
            balanceDue = b.BalanceDue,
            pendingRefundCount = b.PendingRefundCount,
            derivedStatus = b.DerivedStatus,
            inv.PeriodStartUtc,
            inv.PeriodEndUtc,
            inv.IssuedAtUtc,
            inv.DueAtUtc,
            transactions = txns.Select(t => new
            {
                t.Id,
                t.TransactionType,
                t.Status,
                t.Amount,
                t.Currency,
                t.PaymentReference,
                t.Notes,
                t.RelatedTransactionId,
                t.RequestedByUserId,
                t.ApprovedByUserId,
                isPendingDecision = t.TransactionType is "RefundRequest" or "CreditNoteRequest" && !decidedIds.Contains(t.Id),
                t.CreatedAtUtc,
                t.DecidedAtUtc
            })
        });
    }

    public async Task<ServiceOutcome> CreateInvoiceAsync(CreateSaasInvoiceRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = Authorize(PermissionCodes.PlatformBillingInvoicesManage);
        if (err is not null || session is null) { return err!; }

        decimal taxRate = Math.Clamp(request.TaxRatePercent ?? 18m, 0m, 40m);
        int dueDays = Math.Clamp(request.DueDays, 1, 90);
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var tenant = await db.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken);
        if (tenant is null) { return ServiceOutcome.Fail(404, "TENANT_NOT_FOUND", "Not found", "Tenant not found."); }

        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT set_config('app.tenant_id', {request.TenantId.ToString("D")}, true);", cancellationToken);
        var sub = await db.TenantSubscriptions.AsNoTracking()
            .Include(s => s.Plan)
            .Where(s => s.TenantId == request.TenantId)
            .OrderByDescending(s => s.StartedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
        if (sub?.Plan is null) { return ServiceOutcome.Fail(404, "SUBSCRIPTION_NOT_FOUND", "Not found", "Tenant does not have an active subscription plan."); }

        bool isYearlyPeriod = (sub.CurrentPeriodEndUtc - sub.CurrentPeriodStartUtc).TotalDays >= 300
            || string.Equals(sub.Plan.BillingInterval, "yearly", StringComparison.OrdinalIgnoreCase);
        decimal unitPrice = isYearlyPeriod
            ? (sub.Plan.AnnualPrice > 0m ? sub.Plan.AnnualPrice : sub.Plan.PriceAmount)
            : (sub.Plan.MonthlyPrice > 0m ? sub.Plan.MonthlyPrice : sub.Plan.PriceAmount);
        decimal subtotal = decimal.Round(unitPrice, 2, MidpointRounding.AwayFromZero);
        decimal tax = decimal.Round(subtotal * (taxRate / 100m), 2, MidpointRounding.AwayFromZero);
        decimal total = subtotal + tax;
        string invoiceNumber = await NextInvoiceNumberAsync(cancellationToken);

        var invoice = new SubscriptionInvoice
        {
            TenantId = request.TenantId,
            SubscriptionId = sub.Id,
            InvoiceNumber = invoiceNumber,
            Currency = sub.Plan.Currency,
            SubtotalAmount = subtotal,
            TaxAmount = tax,
            TotalAmount = total,
            Status = "Issued",
            PeriodStartUtc = sub.CurrentPeriodStartUtc,
            PeriodEndUtc = sub.CurrentPeriodEndUtc,
            IssuedAtUtc = now,
            DueAtUtc = now.AddDays(dueDays)
        };
        db.SubscriptionInvoices.Add(invoice);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(request.TenantId, null, session.UserId, "platform-admin",
            "platform.saas_invoice_issued", "subscription_invoice", invoice.Id.ToString("D"),
            "succeeded", invoice.InvoiceNumber, correlationId, null,
            JsonSerializer.Serialize(new { invoice.SubtotalAmount, invoice.TaxAmount, invoice.TotalAmount, invoice.Currency }),
            cancellationToken: cancellationToken);

        return ServiceOutcome.Created($"/api/v1/platform/billing/invoices/{invoice.Id}", invoice);
    }

    public async Task<ServiceOutcome> RecordPaymentAsync(Guid invoiceId, RecordSaasPaymentRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = Authorize(PermissionCodes.PlatformBillingInvoicesManage);
        if (err is not null || session is null) { return err!; }

        decimal amount = decimal.Round(request.Amount, 2, MidpointRounding.AwayFromZero);
        string reference = (request.PaymentReference ?? string.Empty).Trim();
        if (amount <= 0m) { return ServiceOutcome.Fail(400, "INVALID_AMOUNT", "Invalid amount", "Payment amount must be greater than zero."); }
        if (reference.Length is < 3 or > 160) { return ServiceOutcome.Fail(400, "INVALID_REFERENCE", "Reference required", "Provide a 3-160 character payment reference."); }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var inv = await db.SubscriptionInvoices.AsNoTracking().FirstOrDefaultAsync(i => i.Id == invoiceId, cancellationToken);
        if (inv is null) { return ServiceOutcome.Fail(404, "INVOICE_NOT_FOUND", "Not found", "SaaS invoice not found."); }
        if (inv.Status == "Void") { return ServiceOutcome.Fail(409, "INVOICE_VOID", "Invoice void", "Payments cannot be posted to a voided invoice."); }

        var existingTxns = await db.SubscriptionInvoiceTransactions.AsNoTracking().Where(t => t.InvoiceId == invoiceId).ToListAsync(cancellationToken);
        var bal = ComputeBalance(inv, existingTxns, clock.UtcNow);
        if (amount > bal.BalanceDue)
        {
            return ServiceOutcome.Fail(409, "OVERPAYMENT_NOT_ALLOWED", "Exceeds balance", $"Payment ({amount:F2}) exceeds derived balance due ({bal.BalanceDue:F2}).");
        }

        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT set_config('app.tenant_id', {inv.TenantId.ToString("D")}, true);", cancellationToken);
        var txn = new SubscriptionInvoiceTransaction
        {
            TenantId = inv.TenantId,
            InvoiceId = inv.Id,
            TransactionType = "Payment",
            Status = "Posted",
            Amount = amount,
            Currency = inv.Currency,
            PaymentReference = reference,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            RequestedByUserId = session.UserId,
            ApprovedByUserId = session.UserId,
            CreatedAtUtc = clock.UtcNow,
            DecidedAtUtc = clock.UtcNow
        };
        db.SubscriptionInvoiceTransactions.Add(txn);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(inv.TenantId, null, session.UserId, "platform-admin",
            "platform.saas_payment_recorded", "subscription_invoice", inv.Id.ToString("D"),
            "succeeded", reference, correlationId, null,
            JsonSerializer.Serialize(new { txn.Id, txn.Amount, txn.Currency }),
            cancellationToken: cancellationToken);

        return ServiceOutcome.Created($"/api/v1/platform/billing/invoices/{inv.Id}", txn);
    }

    public async Task<ServiceOutcome> RequestRefundAsync(Guid invoiceId, RequestSaasRefundRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = Authorize(PermissionCodes.PlatformBillingInvoicesManage, PermissionCodes.PlatformBillingRefundsApprove);
        if (err is not null || session is null) { return err!; }

        decimal amount = decimal.Round(request.Amount, 2, MidpointRounding.AwayFromZero);
        string reason = (request.Reason ?? string.Empty).Trim();
        if (amount <= 0m) { return ServiceOutcome.Fail(400, "INVALID_AMOUNT", "Invalid amount", "Amount must be greater than zero."); }
        if (reason.Length is < 8 or > 500) { return ServiceOutcome.Fail(400, "INVALID_REASON", "Reason required", "Provide an 8-500 character refund/credit-note reason."); }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var inv = await db.SubscriptionInvoices.AsNoTracking().FirstOrDefaultAsync(i => i.Id == invoiceId, cancellationToken);
        if (inv is null) { return ServiceOutcome.Fail(404, "INVOICE_NOT_FOUND", "Not found", "SaaS invoice not found."); }

        var existingTxns = await db.SubscriptionInvoiceTransactions.AsNoTracking().Where(t => t.InvoiceId == invoiceId).ToListAsync(cancellationToken);
        var bal = ComputeBalance(inv, existingTxns, clock.UtcNow);
        var decidedIds = existingTxns
            .Where(t => t.RelatedTransactionId.HasValue && t.TransactionType is "Refund" or "CreditNote" or "RefundRejected")
            .Select(t => t.RelatedTransactionId!.Value)
            .ToHashSet();

        if (!request.IsCreditNote)
        {
            decimal pendingRefundTotal = existingTxns.Where(t => t.TransactionType == "RefundRequest" && !decidedIds.Contains(t.Id)).Sum(t => t.Amount);
            if (amount + pendingRefundTotal > bal.NetPaid)
            {
                return ServiceOutcome.Fail(409, "REFUND_EXCEEDS_PAID", "Exceeds refundable amount", $"Refund ({amount:F2}) plus pending refunds ({pendingRefundTotal:F2}) exceeds net paid ({bal.NetPaid:F2}).");
            }
        }
        else if (amount > bal.BalanceDue)
        {
            return ServiceOutcome.Fail(409, "CREDIT_EXCEEDS_BALANCE", "Exceeds balance due", $"Credit note ({amount:F2}) exceeds balance due ({bal.BalanceDue:F2}).");
        }

        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT set_config('app.tenant_id', {inv.TenantId.ToString("D")}, true);", cancellationToken);
        var reqTxn = new SubscriptionInvoiceTransaction
        {
            TenantId = inv.TenantId,
            InvoiceId = inv.Id,
            TransactionType = request.IsCreditNote ? "CreditNoteRequest" : "RefundRequest",
            Status = "PendingApproval",
            Amount = amount,
            Currency = inv.Currency,
            Notes = reason,
            RequestedByUserId = session.UserId,
            CreatedAtUtc = clock.UtcNow
        };
        db.SubscriptionInvoiceTransactions.Add(reqTxn);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(inv.TenantId, null, session.UserId, "platform-admin",
            request.IsCreditNote ? "platform.saas_credit_note_requested" : "platform.saas_refund_requested",
            "subscription_invoice_transaction", reqTxn.Id.ToString("D"),
            "succeeded", reason, correlationId, null,
            JsonSerializer.Serialize(new { reqTxn.InvoiceId, reqTxn.Amount, reqTxn.Currency }),
            cancellationToken: cancellationToken);

        return ServiceOutcome.Created($"/api/v1/platform/billing/invoices/{inv.Id}", reqTxn);
    }

    public async Task<ServiceOutcome> DecideRefundAsync(Guid requestTransactionId, DecideSaasRefundRequest request, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = Authorize(PermissionCodes.PlatformBillingRefundsApprove);
        if (err is not null || session is null) { return err!; }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var orig = await db.SubscriptionInvoiceTransactions.AsNoTracking().FirstOrDefaultAsync(t => t.Id == requestTransactionId, cancellationToken);
        if (orig is null || orig.TransactionType is not ("RefundRequest" or "CreditNoteRequest"))
        {
            return ServiceOutcome.Fail(404, "REFUND_REQUEST_NOT_FOUND", "Not found", "Pending refund or credit-note request not found.");
        }

        bool alreadyDecided = await db.SubscriptionInvoiceTransactions.AsNoTracking()
            .AnyAsync(t => t.RelatedTransactionId == orig.Id && t.TransactionType != "Payment", cancellationToken);
        if (alreadyDecided)
        {
            return ServiceOutcome.Fail(409, "ALREADY_DECIDED", "Already decided", "This refund or credit-note request already has a final decision.");
        }

        if (request.Approve && orig.RequestedByUserId == session.UserId)
        {
            return ServiceOutcome.Fail(403, "MAKER_CHECKER_REQUIRED", "Separate checker required", "You cannot approve your own refund or credit-note request.");
        }

        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT set_config('app.tenant_id', {orig.TenantId.ToString("D")}, true);", cancellationToken);
        DateTimeOffset now = clock.UtcNow;
        string postedType = !request.Approve
            ? "RefundRejected"
            : orig.TransactionType == "CreditNoteRequest" ? "CreditNote" : "Refund";

        var decision = new SubscriptionInvoiceTransaction
        {
            TenantId = orig.TenantId,
            InvoiceId = orig.InvoiceId,
            TransactionType = postedType,
            Status = request.Approve ? "Posted" : "Rejected",
            Amount = orig.Amount,
            Currency = orig.Currency,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? orig.Notes : request.Notes.Trim(),
            RelatedTransactionId = orig.Id,
            RequestedByUserId = orig.RequestedByUserId,
            ApprovedByUserId = session.UserId,
            CreatedAtUtc = now,
            DecidedAtUtc = now
        };
        db.SubscriptionInvoiceTransactions.Add(decision);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(orig.TenantId, null, session.UserId, "platform-admin",
            request.Approve ? "platform.saas_refund_approved" : "platform.saas_refund_rejected",
            "subscription_invoice_transaction", decision.Id.ToString("D"),
            "succeeded", decision.Notes, correlationId, null,
            JsonSerializer.Serialize(new { decision.InvoiceId, decision.Amount, decision.Currency, decision.TransactionType }),
            cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(decision);
    }

    public async Task<ServiceOutcome> VoidInvoiceAsync(Guid invoiceId, string correlationId, CancellationToken cancellationToken)
    {
        var (session, err) = Authorize(PermissionCodes.PlatformBillingInvoicesManage);
        if (err is not null || session is null) { return err!; }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var inv = await db.SubscriptionInvoices.FirstOrDefaultAsync(i => i.Id == invoiceId, cancellationToken);
        if (inv is null) { return ServiceOutcome.Fail(404, "INVOICE_NOT_FOUND", "Not found", "SaaS invoice not found."); }

        var existingTxns = await db.SubscriptionInvoiceTransactions.AsNoTracking().Where(t => t.InvoiceId == invoiceId).ToListAsync(cancellationToken);
        var bal = ComputeBalance(inv, existingTxns, clock.UtcNow);
        if (bal.GrossPaid > 0m || bal.CreditNotes > 0m)
        {
            return ServiceOutcome.Fail(409, "INVOICE_HAS_TRANSACTIONS", "Cannot void", "Invoices with posted payments, refunds, or credit notes cannot be voided; issue an adjustment instead.");
        }

        inv.Status = "Void";
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        await audit.RecordAsync(inv.TenantId, null, session.UserId, "platform-admin",
            "platform.saas_invoice_voided", "subscription_invoice", inv.Id.ToString("D"),
            "succeeded", inv.InvoiceNumber, correlationId, null, cancellationToken: cancellationToken);

        return ServiceOutcome.Ok(new { inv.Id, inv.InvoiceNumber, inv.Status });
    }

    public async Task<ServiceOutcome> GetSummaryReportAsync(CancellationToken cancellationToken)
    {
        var (_, err) = Authorize(PermissionCodes.PlatformBillingReportsRead);
        if (err is not null) { return err; }

        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        var subs = await db.TenantSubscriptions.AsNoTracking().Include(s => s.Plan).ToListAsync(cancellationToken);
        decimal mrr = 0m;
        foreach (var sub in subs.Where(s => s.Status == SubscriptionStatus.Active && s.Plan is not null))
        {
            decimal price = sub.Plan!.PriceAmount;
            mrr += string.Equals(sub.Plan.BillingInterval, "yearly", StringComparison.OrdinalIgnoreCase)
                ? decimal.Round(price / 12m, 2, MidpointRounding.AwayFromZero)
                : price;
        }

        var invoices = await db.SubscriptionInvoices.AsNoTracking().Where(i => i.Status != "Void").ToListAsync(cancellationToken);
        var txns = await db.SubscriptionInvoiceTransactions.AsNoTracking().ToListAsync(cancellationToken);
        var txnsByInv = txns.GroupBy(t => t.InvoiceId).ToDictionary(g => g.Key, g => g.ToList());

        decimal invoicedTotal = invoices.Sum(i => i.TotalAmount);
        decimal taxTotal = invoices.Sum(i => i.TaxAmount);
        decimal collectedTotal = txns.Where(t => t.TransactionType == "Payment" && t.Status == "Posted").Sum(t => t.Amount);
        decimal refundedTotal = txns.Where(t => t.TransactionType == "Refund" && t.Status == "Posted").Sum(t => t.Amount);
        decimal overdueBalance = 0m;
        int pendingRefundCount = 0;

        foreach (var inv in invoices)
        {
            var b = ComputeBalance(inv, txnsByInv.GetValueOrDefault(inv.Id, []), now);
            if (b.DerivedStatus == "Overdue") { overdueBalance += b.BalanceDue; }
            pendingRefundCount += b.PendingRefundCount;
        }

        return ServiceOutcome.Ok(new
        {
            currency = "INR",
            mrrAmount = mrr,
            arrAmount = mrr * 12m,
            activeSubscriptions = subs.Count(s => s.Status == SubscriptionStatus.Active),
            trialingSubscriptions = subs.Count(s => s.Status == SubscriptionStatus.Trialing),
            graceSubscriptions = subs.Count(s => s.Status == SubscriptionStatus.GracePeriod),
            suspendedSubscriptions = subs.Count(s => s.Status == SubscriptionStatus.Suspended),
            invoicedTotal,
            taxTotal,
            collectedTotal,
            refundedTotal,
            netRevenue = collectedTotal - refundedTotal,
            overdueBalance,
            pendingRefundCount
        });
    }
}
