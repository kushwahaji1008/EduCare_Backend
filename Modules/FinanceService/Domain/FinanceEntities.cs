using EduCore.BuildingBlocks.Domain.Exceptions;
using EduCore.Modules.Finance.Contracts;

namespace EduCore.Modules.Finance.Domain;

public sealed class FeeCategory { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public string Code { get; set; } = string.Empty; public string Name { get; set; } = string.Empty; public bool IsActive { get; set; } = true; }
public sealed class FeeStructure { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public string Code { get; set; } = string.Empty; public string Name { get; set; } = string.Empty; public string Currency { get; set; } = "INR"; public bool IsActive { get; set; } = true; public ICollection<FeeStructureItem> Items { get; init; } = []; }
public sealed class FeeStructureItem { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public Guid FeeStructureId { get; set; } public Guid FeeCategoryId { get; set; } public string Label { get; set; } = string.Empty; public decimal Amount { get; set; } public int InstalmentNumber { get; set; } = 1; public DateOnly? DueDate { get; set; } }
public sealed class FeeInvoice { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public Guid BranchId { get; set; } public Guid StudentId { get; set; } public string InvoiceNumber { get; set; } = string.Empty; public string Currency { get; set; } = "INR"; public DateOnly IssueDate { get; set; } public DateOnly DueDate { get; set; } public bool IsVoided { get; set; } public string? VoidReason { get; set; } public DateTimeOffset CreatedAtUtc { get; set; } public ICollection<FeeInvoiceItem> Items { get; init; } = []; public ICollection<PaymentAllocation> Allocations { get; init; } = []; public ICollection<FeeConcession> Concessions { get; init; } = []; }
public sealed class FeeInvoiceItem { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public Guid FeeInvoiceId { get; set; } public string Description { get; set; } = string.Empty; public decimal Amount { get; set; } }
public sealed class FeeConcession { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public Guid FeeInvoiceId { get; set; } public string ConcessionType { get; set; } = "Scholarship"; public decimal Amount { get; set; } public string Reason { get; set; } = string.Empty; public string Status { get; set; } = "Pending"; public Guid RequestedByUserId { get; set; } public Guid? ApprovedByUserId { get; set; } public DateTimeOffset RequestedAtUtc { get; set; } public DateTimeOffset? DecidedAtUtc { get; set; } }
public sealed class Payment { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public Guid BranchId { get; set; } public Guid StudentId { get; set; } public PaymentMethod Method { get; set; } public string Currency { get; set; } = "INR"; public decimal Amount { get; set; } public string IdempotencyKey { get; set; } = string.Empty; public string? ProviderName { get; set; } public string? ProviderReference { get; set; } public string? ExternalReference { get; set; } public string Status { get; set; } = "Posted"; public Guid CollectorUserId { get; set; } public DateTimeOffset ReceivedAtUtc { get; set; } public ICollection<PaymentAllocation> Allocations { get; init; } = []; }
public sealed class PaymentAllocation { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public Guid PaymentId { get; set; } public Guid FeeInvoiceId { get; set; } public decimal AllocatedAmount { get; set; } public bool IsReversal { get; set; } public DateTimeOffset AllocatedAtUtc { get; set; } }
public sealed class PaymentGatewayEvent { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid? TenantId { get; set; } public string ProviderName { get; set; } = string.Empty; public string ProviderEventId { get; set; } = string.Empty; public string EventType { get; set; } = string.Empty; public string PayloadJson { get; set; } = "{}"; public DateTimeOffset ReceivedAtUtc { get; set; } public DateTimeOffset? ProcessedAtUtc { get; set; } }
public sealed class FeeReceipt { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public Guid PaymentId { get; set; } public string ReceiptNumber { get; set; } = string.Empty; public string Status { get; set; } = "Issued"; public string? CancellationReason { get; set; } public Guid? ReissuedFromReceiptId { get; set; } public DateTimeOffset IssuedAtUtc { get; set; } }
public sealed class FeeRefund { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public Guid PaymentId { get; set; } public Guid? FeeInvoiceId { get; set; } public decimal Amount { get; set; } public string Currency { get; set; } = "INR"; public string Reason { get; set; } = string.Empty; public string Status { get; set; } = "PendingApproval"; public Guid RequestedByUserId { get; set; } public Guid? ApprovedByUserId { get; set; } public Guid? ReversalJournalEntryId { get; set; } public string? ProviderRefundReference { get; set; } public DateTimeOffset RequestedAtUtc { get; set; } public DateTimeOffset? DecidedAtUtc { get; set; } }
public sealed class FeeLedgerEntry { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public Guid StudentId { get; set; } public string EntryType { get; set; } = string.Empty; public string ReferenceId { get; set; } = string.Empty; public string Currency { get; set; } = "INR"; public decimal DebitAmount { get; set; } public decimal CreditAmount { get; set; } public DateTimeOffset OccurredAtUtc { get; set; } }
public sealed class Account { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public string Code { get; set; } = string.Empty; public string Name { get; set; } = string.Empty; public AccountType AccountType { get; set; } public bool IsActive { get; set; } = true; }
public sealed class JournalEntry { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public string EntryNumber { get; set; } = string.Empty; public DateOnly EntryDate { get; set; } public string Description { get; set; } = string.Empty; public string Currency { get; set; } = "INR"; public string ReferenceType { get; set; } = string.Empty; public string ReferenceId { get; set; } = string.Empty; public Guid? ReversalOfJournalEntryId { get; set; } public Guid PostedByUserId { get; set; } public DateTimeOffset PostedAtUtc { get; set; } public ICollection<JournalEntryLine> Lines { get; init; } = []; }
public sealed class JournalEntryLine { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public Guid JournalEntryId { get; set; } public Guid AccountId { get; set; } public decimal DebitAmount { get; set; } public decimal CreditAmount { get; set; } public string? Memo { get; set; } }
public sealed class Vendor { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public string Name { get; set; } = string.Empty; public string? ContactEmail { get; set; } public string? TaxIdentifier { get; set; } public bool IsActive { get; set; } = true; }
public sealed class Expense { public Guid Id { get; init; } = Guid.CreateVersion7(); public Guid TenantId { get; set; } public Guid BranchId { get; set; } public Guid? VendorId { get; set; } public string Category { get; set; } = string.Empty; public string Description { get; set; } = string.Empty; public string Currency { get; set; } = "INR"; public decimal Amount { get; set; } public DateOnly ExpenseDate { get; set; } public Guid? JournalEntryId { get; set; } public Guid RecordedByUserId { get; set; } public DateTimeOffset RecordedAtUtc { get; set; } }

public sealed record JournalLineInput(Guid AccountId, decimal DebitAmount, decimal CreditAmount, string? Memo = null);
public sealed record DerivedInvoiceBalance(decimal GrossTotal, decimal ApprovedConcessions, decimal ActiveAllocations, decimal ReversedAllocations, decimal OutstandingBalance, string DerivedStatus);

public static class DoubleEntryJournalValidator
{
    public static (decimal TotalDebit, decimal TotalCredit) ValidateBalanced(IReadOnlyCollection<JournalLineInput> lines)
    {
        if (lines is null || lines.Count < 2) { throw new DomainException("JOURNAL_TOO_FEW_LINES", "A journal entry must contain at least 2 lines."); }
        decimal totalDebit = 0m; decimal totalCredit = 0m;
        foreach (var line in lines)
        {
            if (line.DebitAmount < 0m || line.CreditAmount < 0m) { throw new DomainException("JOURNAL_NEGATIVE_LINE", "Journal line amounts cannot be negative."); }
            if (line.DebitAmount > 0m && line.CreditAmount > 0m) { throw new DomainException("JOURNAL_BOTH_SIDES", "A single journal line cannot carry both debit and credit amounts."); }
            totalDebit += line.DebitAmount; totalCredit += line.CreditAmount;
        }
        if (totalDebit <= 0m) { throw new DomainException("JOURNAL_ZERO_TOTAL", "Journal entry total must be greater than zero."); }
        if (decimal.Round(totalDebit, 4) != decimal.Round(totalCredit, 4))
        {
            throw new DomainException("UNBALANCED_JOURNAL", $"Journal entry is unbalanced: Total Debit ({totalDebit:0.0000}) != Total Credit ({totalCredit:0.0000}).");
        }
        return (totalDebit, totalCredit);
    }
}

public static class InvoiceBalanceCalculator
{
    public static DerivedInvoiceBalance Derive(FeeInvoice invoice)
    {
        decimal gross = invoice.Items.Sum(i => i.Amount);
        decimal concessions = invoice.Concessions.Where(c => c.Status == "Approved").Sum(c => c.Amount);
        decimal activeAlloc = invoice.Allocations.Where(a => !a.IsReversal).Sum(a => a.AllocatedAmount);
        decimal reversedAlloc = invoice.Allocations.Where(a => a.IsReversal).Sum(a => a.AllocatedAmount);
        decimal outstanding = decimal.Round(gross - concessions - activeAlloc + reversedAlloc, 4);
        string status = invoice.IsVoided ? "Void" : outstanding <= 0m ? "Paid" : (activeAlloc - reversedAlloc) > 0m || concessions > 0m ? "PartiallyPaid" : "Issued";
        return new DerivedInvoiceBalance(gross, concessions, activeAlloc, reversedAlloc, outstanding, status);
    }
}
