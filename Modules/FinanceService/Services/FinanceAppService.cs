using Microsoft.AspNetCore.Http;

using EduCore.BuildingBlocks.Abstractions.Ports;

using System.Security.Cryptography;

using System.Text;

using System.Text.Json;

using EduCore.BuildingBlocks.Security;

using EduCore.BuildingBlocks.Domain.Abstractions;

using EduCore.BuildingBlocks.Domain.Exceptions;

using EduCore.BuildingBlocks.Infrastructure.Context;

using EduCore.Modules.Finance.Contracts;

using EduCore.Modules.Finance.Domain;

using EduCore.Modules.Finance.Persistence;

using EduCore.BuildingBlocks.Abstractions.Security;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using EduCore.BuildingBlocks.Application.Results;
using EduCore.BuildingBlocks.Common.Pdf;
using EduCore.Modules.Finance.Models;



namespace EduCore.Modules.Finance.Services;



public sealed class FinanceAppService(IAuthorizationPolicyContext authz, FinanceDbContext db, IAuditEventRecorder audit, IClock clock, IPaymentGatewayAdapter gateway, ScopedTenantContext tenantContext, IStudentEnrollmentPort studentPort)

{


    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckAuthenticated(IAuthorizationPolicyContext ctx, bool allowDuringMfaSetup = false)
    {
        var session = ctx.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired && !allowDuringMfaSetup) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA enrollment required", "Your role requires MFA enrollment before accessing this resource.")); }
        return (session, null);
    }

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckPermission(IAuthorizationPolicyContext ctx, string permissionCode, bool requireTenantScope = false, bool requirePlatformScope = false)
    {
        var (session, err) = CheckAuthenticated(ctx);
        if (err is not null || session is null) { return (null, err); }
        if (requirePlatformScope && !session.IsPlatformMode) { return (null, ServiceOutcome.Fail(403, "PLATFORM_SCOPE_REQUIRED", "Platform scope required", "Switch to Platform Control Plane context to perform this action.")); }
        if (requireTenantScope && !session.ActiveTenantId.HasValue) { return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant scope required", "Select an active institution tenant to perform this action.")); }
        if (!ctx.HasPermission(permissionCode)) { return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'.")); }
        return (session, null);
    }


    public async Task<ServiceOutcome> ListFeeCategoriesAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.FeeCategories.AsNoTracking().OrderBy(c => c.Name).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateFeeCategoryAsync(CreateFeeCategoryRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceAccountingManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        var cat = new FeeCategory { TenantId = session.ActiveTenantId!.Value, Code = req.Code.Trim().ToUpperInvariant(), Name = req.Name.Trim() };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.FeeCategories.Add(cat);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/fees/categories", cat);
    }



    public async Task<ServiceOutcome> ListFeeStructuresAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.FeeStructures.AsNoTracking().Include(s => s.Items).OrderBy(s => s.Code).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateFeeStructureAsync(CreateFeeStructureRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceAccountingManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        if (req.Items.Count == 0 || req.Items.Any(i => i.Amount <= 0m || i.InstalmentNumber < 1))
        {
            return ServiceOutcome.Fail( 400, "INVALID_STRUCTURE_ITEMS", "Invalid items", "Fee structures require positive item amounts and instalment numbers >= 1.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        var structure = new FeeStructure
        {
            TenantId = tenantId,
            Code = req.Code.Trim().ToUpperInvariant(),
            Name = req.Name.Trim(),
            Currency = req.Currency.Trim().ToUpperInvariant()
        };
        foreach (var item in req.Items)
        {
            structure.Items.Add(new FeeStructureItem
            {
                TenantId = tenantId,
                FeeStructureId = structure.Id,
                FeeCategoryId = item.FeeCategoryId,
                Label = item.Label.Trim(),
                Amount = decimal.Round(item.Amount, 4),
                InstalmentNumber = item.InstalmentNumber,
                DueDate = item.DueDate
            });
        }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.FeeStructures.Add(structure);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/fees/structures/{structure.Id}", structure);
    }



    public async Task<ServiceOutcome> ListInvoicesAsync(Guid? studentId, CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var q = db.FeeInvoices.AsNoTracking().Include(i => i.Items).Include(i => i.Allocations).Include(i => i.Concessions).AsQueryable();
        if (studentId.HasValue) { q = q.Where(i => i.StudentId == studentId.Value); }
        var invoices = await q.OrderByDescending(i => i.CreatedAtUtc).Take(100).ToListAsync(ct);
        return ServiceOutcome.Ok(invoices.Select(inv => new
        {
            inv.Id, inv.InvoiceNumber, inv.StudentId, inv.BranchId, inv.Currency, inv.IssueDate, inv.DueDate,
            balance = InvoiceBalanceCalculator.Derive(inv)
        }));
    }



    public async Task<ServiceOutcome> GetInvoiceAsync(Guid invoiceId, CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var inv = await db.FeeInvoices.AsNoTracking().Include(i => i.Items).Include(i => i.Allocations).Include(i => i.Concessions)
            .FirstOrDefaultAsync(i => i.Id == invoiceId, ct);
        return inv is null
            ? ServiceOutcome.Fail( 404, "INVOICE_NOT_FOUND", "Not found", "Invoice not found.")
            : ServiceOutcome.Ok(new { inv.Id, inv.InvoiceNumber, inv.StudentId, inv.Currency, inv.IssueDate, inv.DueDate, inv.Items, inv.Allocations, inv.Concessions, balance = InvoiceBalanceCalculator.Derive(inv) });
    }



    public async Task<ServiceOutcome> CreateInvoiceAsync(CreateInvoiceRequest req, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceCollect, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        if (req.Items.Count == 0 || req.Items.Any(i => i.Amount <= 0m))
        {
            return ServiceOutcome.Fail( 400, "INVALID_INVOICE_ITEMS", "Invalid items", "Invoices require at least one positive line item.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        var invoice = new FeeInvoice
        {
            TenantId = tenantId, BranchId = req.BranchId, StudentId = req.StudentId,
            InvoiceNumber = $"INV-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}",
            Currency = req.Currency.Trim().ToUpperInvariant(),
            IssueDate = DateOnly.FromDateTime(now.UtcDateTime), DueDate = req.DueDate, CreatedAtUtc = now
        };
        foreach (var item in req.Items)
        {
            invoice.Items.Add(new FeeInvoiceItem { TenantId = tenantId, FeeInvoiceId = invoice.Id, Description = item.Description.Trim(), Amount = decimal.Round(item.Amount, 4) });
        }

        decimal total = invoice.Items.Sum(i => i.Amount);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.FeeInvoices.Add(invoice);
        db.FeeLedgerEntries.Add(new FeeLedgerEntry
        {
            TenantId = tenantId, StudentId = req.StudentId, EntryType = "Invoice",
            ReferenceId = invoice.InvoiceNumber, Currency = invoice.Currency,
            DebitAmount = total, CreditAmount = 0m, OccurredAtUtc = now
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, req.BranchId, session.UserId, "user", "finance.invoice_created", "fee_invoice",
            invoice.Id.ToString("D"), "succeeded", invoice.InvoiceNumber, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/fees/invoices/{invoice.Id}", new { invoice.Id, invoice.InvoiceNumber, balance = InvoiceBalanceCalculator.Derive(invoice) });
    }



    public async Task<ServiceOutcome> RequestConcessionAsync(RequestConcessionRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceCollect, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        if (req.Amount <= 0m) { return ServiceOutcome.Fail( 400, "INVALID_AMOUNT", "Invalid amount", "Concession amount must be positive."); }

        var concession = new FeeConcession
        {
            TenantId = session.ActiveTenantId!.Value, FeeInvoiceId = req.FeeInvoiceId,
            ConcessionType = req.ConcessionType.Trim(), Amount = decimal.Round(req.Amount, 4),
            Reason = req.Reason.Trim(), Status = "Pending", RequestedByUserId = session.UserId, RequestedAtUtc = clock.UtcNow
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.FeeConcessions.Add(concession);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/fees/concessions", concession);
    }



    public async Task<ServiceOutcome> DecideConcessionAsync(Guid concessionId, DecideApprovalRequest req, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceApprove, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var conc = await db.FeeConcessions.FirstOrDefaultAsync(c => c.Id == concessionId, ct);
        if (conc is null) { return ServiceOutcome.Fail( 404, "CONCESSION_NOT_FOUND", "Not found", "Concession not found."); }
        if (conc.Status != "Pending") { return ServiceOutcome.Fail( 409, "CONCESSION_ALREADY_DECIDED", "Already decided", "This concession has already been decided."); }
        if (conc.RequestedByUserId == session.UserId) { return ServiceOutcome.Fail( 403, "SELF_APPROVAL_DENIED", "Denied", "Requestor cannot approve their own concession (SEC-FIN-002)."); }
        conc.Status = req.Approve ? "Approved" : "Rejected";
        conc.ApprovedByUserId = session.UserId;
        conc.DecidedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "finance.concession_decided", "fee_concession",
            concessionId.ToString("D"), "succeeded", conc.Status, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(conc);
    }



    public async Task<ServiceOutcome> ListPaymentsAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var items = await db.Payments.AsNoTracking().Include(p => p.Allocations).OrderByDescending(p => p.ReceivedAtUtc).Take(100).ToListAsync(ct);
        return ServiceOutcome.Ok(items);
    }



    public async Task<ServiceOutcome> RecordPaymentAsync(RecordPaymentRequest req, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceCollect, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        if (req.Amount <= 0m || string.IsNullOrWhiteSpace(req.IdempotencyKey))
        {
            return ServiceOutcome.Fail( 400, "INVALID_PAYMENT", "Invalid payment", "Positive amount and idempotencyKey are required.");
        }
        if (req.Allocations.Any(a => a.Amount <= 0m))
        {
            return ServiceOutcome.Fail( 400, "INVALID_ALLOCATION", "Invalid allocation", "Every allocation amount must be positive.");
        }
        if (req.Allocations.Sum(a => a.Amount) > req.Amount)
        {
            return ServiceOutcome.Fail( 400, "OVER_ALLOCATED", "Invalid allocation", "Allocated total cannot exceed payment amount.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        string idem = req.IdempotencyKey.Trim();
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var existing = await db.Payments.AsNoTracking().Include(p => p.Allocations)
            .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.IdempotencyKey == idem, ct);
        if (existing is not null)
        {
            // ACC-006 / FR-PAY-002: Idempotent repeat returns original payment without double-posting
            return ServiceOutcome.Ok(new { duplicate = true, payment = existing });
        }

        if (req.Allocations.Count > 0)
        {
            var requestedInvoiceIds = req.Allocations.Select(a => a.FeeInvoiceId).Distinct().ToList();
            var matchedInvoices = await db.FeeInvoices.AsNoTracking()
                .Where(i => requestedInvoiceIds.Contains(i.Id) && i.StudentId == req.StudentId && !i.IsVoided)
                .Select(i => i.Id)
                .ToListAsync(ct);
            if (matchedInvoices.Count != requestedInvoiceIds.Count)
            {
                return ServiceOutcome.Fail( 404, "INVOICE_NOT_FOUND", "Invalid allocation target", "One or more target invoices do not exist for this student or are voided.");
            }
        }

        var payment = new Payment
        {
            TenantId = tenantId, BranchId = req.BranchId, StudentId = req.StudentId,
            Method = req.Method, Currency = req.Currency.Trim().ToUpperInvariant(),
            Amount = decimal.Round(req.Amount, 4), IdempotencyKey = idem,
            ExternalReference = req.ExternalReference?.Trim(), Status = "Posted",
            CollectorUserId = session.UserId, ReceivedAtUtc = now
        };
        foreach (var alloc in req.Allocations)
        {
            payment.Allocations.Add(new PaymentAllocation
            {
                TenantId = tenantId, PaymentId = payment.Id, FeeInvoiceId = alloc.FeeInvoiceId,
                AllocatedAmount = decimal.Round(alloc.Amount, 4), IsReversal = false, AllocatedAtUtc = now
            });
        }
        var receipt = new FeeReceipt
        {
            TenantId = tenantId, PaymentId = payment.Id,
            ReceiptNumber = $"RCPT-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}",
            Status = "Issued", IssuedAtUtc = now
        };

        db.Payments.Add(payment);
        db.FeeReceipts.Add(receipt);
        db.FeeLedgerEntries.Add(new FeeLedgerEntry
        {
            TenantId = tenantId, StudentId = req.StudentId, EntryType = "Payment",
            ReferenceId = receipt.ReceiptNumber, Currency = payment.Currency,
            DebitAmount = 0m, CreditAmount = payment.Amount, OccurredAtUtc = now
        });

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            await tx.RollbackAsync(ct);
            await using var retryTx = await db.Database.BeginTransactionAsync(ct);
            var raceWinner = await db.Payments.AsNoTracking().Include(p => p.Allocations)
                .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.IdempotencyKey == idem, ct);
            return raceWinner is not null
                ? ServiceOutcome.Ok(new { duplicate = true, payment = raceWinner })
                : ServiceOutcome.Fail( 409, "PAYMENT_CONFLICT", "Conflict", "Concurrent duplicate payment detected.");
        }

        decimal unallocatedAdvance = payment.Amount - payment.Allocations.Sum(a => a.AllocatedAmount);
        await audit.RecordAsync(tenantId, req.BranchId, session.UserId, "user", "finance.payment_posted", "payment",
            payment.Id.ToString("D"), "succeeded", receipt.ReceiptNumber, correlationId, null,
            outboxEventType: "finance.payment.posted",
            outboxPayloadJson: JsonSerializer.Serialize(new { tenantId, payment.Id, payment.Amount, receipt.ReceiptNumber, unallocatedAdvance }),
            cancellationToken: ct);

        return ServiceOutcome.Created($"/api/v1/payments/{payment.Id}", new { duplicate = false, payment, receipt, unallocatedAdvance });
    }



    public async Task<ServiceOutcome> CreateGatewayOrderAsync(CreateGatewayOrderRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);

        if (authErr is not null || session is null || !session.ActiveTenantId.HasValue) { return authErr ?? ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }
        Guid tenantId = session.ActiveTenantId.Value;

        if (!req.FeeInvoiceId.HasValue)
        {
            return ServiceOutcome.Fail(400, "INVOICE_ID_REQUIRED", "Invoice required", "Gateway checkout orders must reference a valid tenant fee invoice.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var inv = await db.FeeInvoices.AsNoTracking()
            .Include(i => i.Items).Include(i => i.Allocations).Include(i => i.Concessions)
            .FirstOrDefaultAsync(i => i.Id == req.FeeInvoiceId.Value, ct);
        if (inv is null) { return ServiceOutcome.Fail(404, "INVOICE_NOT_FOUND", "Not found", "Fee invoice not found."); }

        if (!authz.HasPermission(PermissionCodes.FinanceCollect))
        {
            Guid? selfId = await studentPort.FindLinkedStudentIdAsync(tenantId, session.UserId, ct);
            bool allowed = selfId == inv.StudentId || await studentPort.CanUserAccessStudentAspectAsync(tenantId, session.UserId, inv.StudentId, "fees", ct);
            if (!allowed)
            {
                return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "You may only initiate payment for your own or linked child's fee invoice.");
            }
        }

        var balance = InvoiceBalanceCalculator.Derive(inv);
        if (balance.OutstandingBalance <= 0m)
        {
            return ServiceOutcome.Fail(409, "INVOICE_ALREADY_SETTLED", "Already settled", "This invoice has no remaining balance due.");
        }

        decimal payableAmount = req.Amount > 0m ? Math.Min(req.Amount, balance.OutstandingBalance) : balance.OutstandingBalance;
        var order = await gateway.CreateOrderAsync(payableAmount, inv.Currency, inv.InvoiceNumber, req.IdempotencyKey, ct);
        return ServiceOutcome.Ok(order);
    }



    public async Task<ServiceOutcome> HandleRazorpayWebhookAsync(string rawBody, string? signatureHeader, string? eventIdHeader, CancellationToken ct)

    {
        

        string signature = signatureHeader ?? string.Empty;
        if (!gateway.VerifyWebhookSignature(rawBody, signature))
        {
            return ServiceOutcome.Fail( 401, "WEBHOOK_SIGNATURE_INVALID", "Invalid signature", "Webhook signature verification failed.");
        }

        string eventId = eventIdHeader ?? string.Empty;
        string eventType = "unknown";
        try
        {
            using var doc = JsonDocument.Parse(rawBody);
            if (doc.RootElement.TryGetProperty("event", out var evProp)) { eventType = evProp.GetString() ?? "unknown"; }
            if (string.IsNullOrWhiteSpace(eventId))
            {
                string digest = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(rawBody)));
                string accountId = doc.RootElement.TryGetProperty("account_id", out var acct)
                    ? acct.GetString() ?? "unknown"
                    : "unknown";
                eventId = $"{accountId}:{digest}";
            }
        }
        catch (JsonException)
        {
            return ServiceOutcome.Fail( 400, "INVALID_WEBHOOK_PAYLOAD", "Invalid JSON", "Webhook body is not valid JSON.");
        }

        tenantContext.SetPlatformScope();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        bool exists = await db.PaymentGatewayEvents.AnyAsync(e => e.ProviderName == gateway.ProviderName && e.ProviderEventId == eventId, ct);
        if (exists)
        {
            return ServiceOutcome.Ok(new { duplicate = true, alreadyProcessed = true, providerEventId = eventId });
        }

        DateTimeOffset now = clock.UtcNow;
        db.PaymentGatewayEvents.Add(new PaymentGatewayEvent
        {
            ProviderName = gateway.ProviderName, ProviderEventId = eventId, EventType = eventType,
            PayloadJson = rawBody, ReceivedAtUtc = now, ProcessedAtUtc = now
        });
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            await tx.RollbackAsync(ct);
            return ServiceOutcome.Ok(new { duplicate = true, alreadyProcessed = true, providerEventId = eventId });
        }
        return ServiceOutcome.Ok(new { duplicate = false, accepted = true, providerEventId = eventId });
    }



    public async Task<ServiceOutcome> ReissueReceiptAsync(Guid receiptId, CancelReissueReceiptRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceApprove, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var original = await db.FeeReceipts.FirstOrDefaultAsync(r => r.Id == receiptId, ct);
        if (original is null) { return ServiceOutcome.Fail( 404, "RECEIPT_NOT_FOUND", "Not found", "Receipt not found."); }
        if (original.Status == "Cancelled") { return ServiceOutcome.Fail( 409, "RECEIPT_ALREADY_CANCELLED", "Already cancelled", "This receipt has already been cancelled and reissued."); }
        original.Status = "Cancelled";
        original.CancellationReason = req.Reason.Trim();
        var reissued = new FeeReceipt
        {
            TenantId = tenantId, PaymentId = original.PaymentId,
            ReceiptNumber = $"RCPT-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}",
            Status = "Reissued", ReissuedFromReceiptId = original.Id, IssuedAtUtc = now
        };
        db.FeeReceipts.Add(reissued);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(new { cancelledReceiptId = original.Id, reissuedReceipt = reissued });
    }



    public async Task<ServiceOutcome> ListRefundsAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.FeeRefunds.AsNoTracking().OrderByDescending(r => r.RequestedAtUtc).Take(100).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> RequestRefundAsync(RequestRefundRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceCollect, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        if (req.Amount <= 0m) { return ServiceOutcome.Fail( 400, "INVALID_AMOUNT", "Invalid amount", "Refund amount must be positive."); }

        var refund = new FeeRefund
        {
            TenantId = session.ActiveTenantId!.Value, PaymentId = req.PaymentId, FeeInvoiceId = req.FeeInvoiceId,
            Amount = decimal.Round(req.Amount, 4), Currency = req.Currency.Trim().ToUpperInvariant(),
            Reason = req.Reason.Trim(), Status = "PendingApproval", RequestedByUserId = session.UserId, RequestedAtUtc = clock.UtcNow
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.FeeRefunds.Add(refund);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/refunds", refund);
    }



    public async Task<ServiceOutcome> DecideRefundAsync(Guid refundId, DecideApprovalRequest req, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceApprove, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        if (!authz.HasRecentStepUp(TimeSpan.FromMinutes(10)))
        {
            return ServiceOutcome.Fail( 403, "STEP_UP_REQUIRED", "Step-up required",
                "Step-up authentication is required to approve or reject refunds (SEC-FIN-002 / ACC-008).");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var refund = await db.FeeRefunds.FirstOrDefaultAsync(r => r.Id == refundId, ct);
        if (refund is null) { return ServiceOutcome.Fail( 404, "REFUND_NOT_FOUND", "Not found", "Refund not found."); }
        if (refund.Status != "PendingApproval")
        {
            return ServiceOutcome.Fail( 409, "REFUND_ALREADY_DECIDED", "Already decided",
                "This refund request has already been decided.");
        }
        if (refund.RequestedByUserId == session.UserId)
        {
            return ServiceOutcome.Fail( 403, "SELF_APPROVAL_DENIED", "Independent approval required",
                "The refund requestor cannot approve their own refund (ACC-008).");
        }

        refund.Status = req.Approve ? "Approved" : "Rejected";
        refund.ApprovedByUserId = session.UserId;
        refund.DecidedAtUtc = now;

        if (req.Approve)
        {
            var payment = await db.Payments.FirstAsync(p => p.Id == refund.PaymentId, ct);
            payment.Status = refund.Amount >= payment.Amount ? "Refunded" : "PartiallyRefunded";
            if (refund.FeeInvoiceId.HasValue)
            {
                db.PaymentAllocations.Add(new PaymentAllocation
                {
                    TenantId = tenantId, PaymentId = refund.PaymentId, FeeInvoiceId = refund.FeeInvoiceId.Value,
                    AllocatedAmount = refund.Amount, IsReversal = true, AllocatedAtUtc = now
                });
            }
            db.FeeLedgerEntries.Add(new FeeLedgerEntry
            {
                TenantId = tenantId, StudentId = payment.StudentId, EntryType = "RefundReversal",
                ReferenceId = refund.Id.ToString("D"), Currency = refund.Currency,
                DebitAmount = refund.Amount, CreditAmount = 0m, OccurredAtUtc = now
            });
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "finance.refund_decided", "fee_refund",
            refundId.ToString("D"), "succeeded", refund.Status, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(refund);
    }



    public async Task<ServiceOutcome> ListAccountsAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.Accounts.AsNoTracking().OrderBy(a => a.Code).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateAccountAsync(CreateAccountRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceAccountingManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        var acct = new Account { TenantId = session.ActiveTenantId!.Value, Code = req.Code.Trim().ToUpperInvariant(), Name = req.Name.Trim(), AccountType = req.AccountType };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Accounts.Add(acct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/accounting/accounts", acct);
    }



    public async Task<ServiceOutcome> ListJournalsAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.JournalEntries.AsNoTracking().Include(j => j.Lines).OrderByDescending(j => j.PostedAtUtc).Take(100).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> PostJournalAsync(PostJournalRequest req, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceAccountingManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }

        try { DoubleEntryJournalValidator.ValidateBalanced(req.Lines); }
        catch (DomainException ex) { return ServiceOutcome.Fail( 400, ex.ErrorCode, "Invalid journal entry", ex.Message); }

        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        var entry = new JournalEntry
        {
            TenantId = tenantId, EntryNumber = $"JRN-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}",
            EntryDate = req.EntryDate, Description = req.Description.Trim(),
            Currency = req.Currency.Trim().ToUpperInvariant(), ReferenceType = req.ReferenceType.Trim(),
            ReferenceId = req.ReferenceId.Trim(), PostedByUserId = session.UserId, PostedAtUtc = now
        };
        foreach (var line in req.Lines)
        {
            entry.Lines.Add(new JournalEntryLine
            {
                TenantId = tenantId, JournalEntryId = entry.Id, AccountId = line.AccountId,
                DebitAmount = decimal.Round(line.DebitAmount, 4), CreditAmount = decimal.Round(line.CreditAmount, 4), Memo = line.Memo?.Trim()
            });
        }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.JournalEntries.Add(entry);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "accounting.journal_posted", "journal_entry",
            entry.Id.ToString("D"), "succeeded", entry.EntryNumber, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/accounting/journals/{entry.Id}", entry);
    }



    public async Task<ServiceOutcome> ReverseJournalAsync(Guid journalId, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceAccountingManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var original = await db.JournalEntries.AsNoTracking().Include(j => j.Lines).FirstOrDefaultAsync(j => j.Id == journalId, ct);
        if (original is null) { return ServiceOutcome.Fail( 404, "JOURNAL_NOT_FOUND", "Not found", "Journal entry not found."); }
        bool alreadyReversed = await db.JournalEntries.AsNoTracking().AnyAsync(j => j.ReversalOfJournalEntryId == journalId, ct);
        if (alreadyReversed) { return ServiceOutcome.Fail( 409, "JOURNAL_ALREADY_REVERSED", "Already reversed", "This journal entry already has a reversal entry."); }

        var reversal = new JournalEntry
        {
            TenantId = tenantId, EntryNumber = $"REV-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}",
            EntryDate = DateOnly.FromDateTime(now.UtcDateTime), Description = $"Reversal of {original.EntryNumber}",
            Currency = original.Currency, ReferenceType = "JournalReversal", ReferenceId = original.EntryNumber,
            ReversalOfJournalEntryId = original.Id, PostedByUserId = session.UserId, PostedAtUtc = now
        };
        foreach (var line in original.Lines)
        {
            reversal.Lines.Add(new JournalEntryLine
            {
                TenantId = tenantId, JournalEntryId = reversal.Id, AccountId = line.AccountId,
                DebitAmount = line.CreditAmount, CreditAmount = line.DebitAmount, Memo = $"Reversal: {line.Memo}"
            });
        }
        db.JournalEntries.Add(reversal);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, null, session.UserId, "user", "accounting.journal_reversed", "journal_entry",
            reversal.Id.ToString("D"), "succeeded", original.EntryNumber, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(reversal);
    }



    public async Task<ServiceOutcome> ListVendorsAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.Vendors.AsNoTracking().OrderBy(v => v.Name).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateVendorAsync(CreateVendorRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceCollect, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        var vendor = new Vendor
        {
            TenantId = session.ActiveTenantId!.Value,
            Name = req.Name.Trim(),
            ContactEmail = req.ContactEmail?.Trim(),
            TaxIdentifier = req.TaxIdentifier?.Trim()
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Vendors.Add(vendor);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/accounting/vendors/{vendor.Id}", vendor);
    }



    public async Task<ServiceOutcome> ListExpensesAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.Expenses.AsNoTracking().OrderByDescending(e => e.ExpenseDate).Take(100).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateExpenseAsync(CreateExpenseRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceCollect, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        if (req.Amount <= 0m) { return ServiceOutcome.Fail( 400, "INVALID_AMOUNT", "Invalid amount", "Expense amount must be positive."); }
        var expense = new Expense
        {
            TenantId = session.ActiveTenantId!.Value, BranchId = req.BranchId, VendorId = req.VendorId,
            Category = req.Category.Trim(), Description = req.Description.Trim(), Currency = req.Currency.Trim().ToUpperInvariant(),
            Amount = decimal.Round(req.Amount, 4), ExpenseDate = req.ExpenseDate,
            RecordedByUserId = session.UserId, RecordedAtUtc = clock.UtcNow
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Expenses.Add(expense);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/accounting/expenses", expense);
    }



    public async Task<ServiceOutcome> GetTrialBalanceAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var accounts = await db.Accounts.AsNoTracking().ToListAsync(ct);
        var lines = await db.JournalEntryLines.AsNoTracking().ToListAsync(ct);
        var rows = accounts.Select(a =>
        {
            decimal debit = lines.Where(l => l.AccountId == a.Id).Sum(l => l.DebitAmount);
            decimal credit = lines.Where(l => l.AccountId == a.Id).Sum(l => l.CreditAmount);
            return new { a.Id, a.Code, a.Name, accountType = a.AccountType.ToString(), totalDebit = debit, totalCredit = credit, net = debit - credit };
        }).ToList();
        return ServiceOutcome.Ok(new
        {
            totalDebits = rows.Sum(r => r.totalDebit),
            totalCredits = rows.Sum(r => r.totalCredit),
            isBalanced = rows.Sum(r => r.totalDebit) == rows.Sum(r => r.totalCredit),
            rows
        });
    }



    public async Task<ServiceOutcome> GetIncomeExpenditureAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        decimal collected = await db.Payments.AsNoTracking()
            .Where(p => p.Status == "Posted" || p.Status == "PartiallyRefunded" || p.Status == "Refunded")
            .SumAsync(p => p.Amount, ct);
        decimal refunded = await db.FeeRefunds.AsNoTracking().Where(r => r.Status == "Approved" || r.Status == "Executed").SumAsync(r => r.Amount, ct);
        decimal expenses = await db.Expenses.AsNoTracking().SumAsync(e => e.Amount, ct);
        return ServiceOutcome.Ok(new { grossFeeCollections = collected, approvedRefunds = refunded, netIncome = collected - refunded, totalExpenses = expenses, surplusOrDeficit = (collected - refunded) - expenses });
    }

    public async Task<ServiceOutcome> GetPaymentAsync(Guid paymentId, CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead, requireTenantScope: true);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var payment = await db.Payments.AsNoTracking().Include(p => p.Allocations).FirstOrDefaultAsync(p => p.Id == paymentId, ct);
        if (payment is null) { return ServiceOutcome.Fail(404, "PAYMENT_NOT_FOUND", "Not found", "Payment not found."); }
        var receipt = await db.FeeReceipts.AsNoTracking().FirstOrDefaultAsync(r => r.PaymentId == paymentId, ct);
        return ServiceOutcome.Ok(new { payment, receipt });
    }

    public async Task<ServiceOutcome> AllocatePaymentAsync(Guid paymentId, AllocatePaymentRequest req, string correlationId, CancellationToken ct)
    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.FinanceCollect, requireTenantScope: true);
        if (authErr is not null || session is null) { return authErr!; }
        if (req.Allocations is null || req.Allocations.Count == 0 || req.Allocations.Any(a => a.Amount <= 0m))
        {
            return ServiceOutcome.Fail(400, "INVALID_ALLOCATION", "Invalid allocation", "Provide one or more positive invoice allocation amounts.");
        }

        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var payment = await db.Payments.Include(p => p.Allocations).FirstOrDefaultAsync(p => p.Id == paymentId, ct);
        if (payment is null) { return ServiceOutcome.Fail(404, "PAYMENT_NOT_FOUND", "Not found", "Payment not found."); }
        decimal alreadyAllocated = payment.Allocations.Where(a => !a.IsReversal).Sum(a => a.AllocatedAmount) - payment.Allocations.Where(a => a.IsReversal).Sum(a => a.AllocatedAmount);
        decimal requestedTotal = req.Allocations.Sum(a => decimal.Round(a.Amount, 4));
        if (alreadyAllocated + requestedTotal > payment.Amount)
        {
            return ServiceOutcome.Fail(409, "OVER_ALLOCATION", "Exceeds payment", "Requested allocations exceed the remaining unallocated payment balance.");
        }

        foreach (var item in req.Allocations)
        {
            var inv = await db.FeeInvoices.AsNoTracking().Include(i => i.Items).Include(i => i.Allocations).Include(i => i.Concessions)
                .FirstOrDefaultAsync(i => i.Id == item.FeeInvoiceId, ct);
            if (inv is null) { return ServiceOutcome.Fail(404, "INVOICE_NOT_FOUND", "Not found", $"Invoice {item.FeeInvoiceId} not found."); }
            var bal = InvoiceBalanceCalculator.Derive(inv);
            if (item.Amount > bal.OutstandingBalance)
            {
                return ServiceOutcome.Fail(409, "EXCEEDS_INVOICE_BALANCE", "Exceeds due", $"Allocation exceeds remaining due balance on invoice {inv.InvoiceNumber}.");
            }
            db.PaymentAllocations.Add(new PaymentAllocation
            {
                TenantId = tenantId, PaymentId = payment.Id, FeeInvoiceId = inv.Id,
                AllocatedAmount = decimal.Round(item.Amount, 4), IsReversal = false, AllocatedAtUtc = clock.UtcNow
            });
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await audit.RecordAsync(tenantId, payment.BranchId, session.UserId, "user", "finance.payment_allocated", "payment", paymentId.ToString("D"), "succeeded", null, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(new { paymentId, allocated = requestedTotal, remainingUnallocated = payment.Amount - (alreadyAllocated + requestedTotal) });
    }

    public async Task<ServiceOutcome> GetReceiptPdfAsync(Guid receiptId, CancellationToken ct)
    {
        var (session, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);
        if (authErr is not null || session is null || !session.ActiveTenantId.HasValue) { return authErr ?? ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }
        Guid tenantId = session.ActiveTenantId.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var receipt = await db.FeeReceipts.AsNoTracking().FirstOrDefaultAsync(r => r.Id == receiptId, ct);
        if (receipt is null) { return ServiceOutcome.Fail(404, "RECEIPT_NOT_FOUND", "Not found", "Receipt not found."); }
        var payment = await db.Payments.AsNoTracking().FirstAsync(p => p.Id == receipt.PaymentId, ct);

        if (!authz.HasPermission(PermissionCodes.FinanceRead))
        {
            Guid? selfId = await studentPort.FindLinkedStudentIdAsync(tenantId, session.UserId, ct);
            bool allowed = selfId == payment.StudentId || await studentPort.CanUserAccessStudentAspectAsync(tenantId, session.UserId, payment.StudentId, "fees", ct);
            if (!allowed)
            {
                return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "You may only download receipts for your own or linked child's payments.");
            }
        }

        var lines = new List<string>
        {
            $"Receipt Number: {receipt.ReceiptNumber}",
            $"Status: {receipt.Status}",
            $"Issued At (UTC): {receipt.IssuedAtUtc:u}",
            $"Payment ID: {payment.Id:D}",
            $"Student ID: {payment.StudentId:D}",
            $"Method: {payment.Method}",
            $"Amount: {payment.Currency} {payment.Amount:F2}",
            $"Reference: {payment.ExternalReference ?? "N/A"}"
        };
        byte[] pdf = SimplePdfBuilder.BuildSinglePageTextPdf("EduCore Fee Receipt", lines);
        return ServiceOutcome.File(pdf, "application/pdf", $"receipt-{receipt.ReceiptNumber}.pdf");
    }

    public async Task<ServiceOutcome> GetBalanceSheetAsync(CancellationToken ct)
    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.FinanceRead, requireTenantScope: true);
        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var accounts = await db.Accounts.AsNoTracking().ToListAsync(ct);
        var lines = await db.JournalEntryLines.AsNoTracking().ToListAsync(ct);

        decimal SumType(AccountType type, bool debitNormal) => accounts
            .Where(a => a.AccountType == type)
            .Sum(a =>
            {
                decimal dr = lines.Where(l => l.AccountId == a.Id).Sum(l => l.DebitAmount);
                decimal cr = lines.Where(l => l.AccountId == a.Id).Sum(l => l.CreditAmount);
                return debitNormal ? dr - cr : cr - dr;
            });

        decimal assets = SumType(AccountType.Asset, true);
        decimal liabilities = SumType(AccountType.Liability, false);
        decimal equity = SumType(AccountType.Equity, false);
        decimal surplus = SumType(AccountType.Income, false) - SumType(AccountType.Expense, true);
        return ServiceOutcome.Ok(new
        {
            assets,
            liabilities,
            equity,
            retainedSurplus = surplus,
            totalLiabilitiesAndEquity = liabilities + equity + surplus,
            isBalanced = assets == (liabilities + equity + surplus)
        });
    }



    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };



}

