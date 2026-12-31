using EduCare.Modules.Finance.Contracts;
using EduCare.Modules.Finance.Domain;
using FluentValidation;

namespace EduCare.Modules.Finance.Models;

public sealed record CreateFeeCategoryRequest(string Code, string Name, string? Description = null);

public sealed record FeeStructureItemInput(Guid FeeCategoryId, string Label, decimal Amount, int InstalmentNumber, DateOnly? DueDate, bool IsOptional = false);

public sealed record CreateFeeStructureRequest(
    string Code,
    string Name,
    string Currency,
    IReadOnlyList<FeeStructureItemInput> Items,
    Guid? BranchId = null,
    Guid? AcademicSessionId = null,
    string? ScopeType = null,
    Guid? ScopeId = null,
    string? Description = null);

public sealed record UpdateFeeStructureRequest(
    string Name,
    string Currency,
    bool IsActive,
    IReadOnlyList<FeeStructureItemInput> Items,
    Guid? BranchId = null,
    Guid? AcademicSessionId = null,
    string? ScopeType = null,
    Guid? ScopeId = null,
    string? Description = null);

public sealed record AssignStudentsToStructureRequest(
    IReadOnlyList<Guid> StudentIds,
    Guid? AcademicSessionId = null,
    string? Notes = null);

public sealed record InvoiceItemInput(string Description, decimal Amount);

public sealed record CreateInvoiceRequest(
    Guid BranchId,
    Guid StudentId,
    string Currency,
    DateOnly DueDate,
    IReadOnlyList<InvoiceItemInput> Items,
    Guid? AcademicSessionId = null,
    Guid? FeeStructureId = null,
    int? InstalmentNumber = null);

public sealed record GenerateInvoicesRequest(
    Guid BranchId,
    Guid FeeStructureId,
    Guid? AcademicSessionId,
    string? ScopeType,
    Guid? ScopeId,
    IReadOnlyList<Guid>? StudentIds,
    DateOnly DueDate,
    bool Preview = false);

public sealed record ApplyFineRequest(decimal Amount, string Reason);

public sealed record VoidInvoiceRequest(string Reason);

public sealed record RequestConcessionRequest(Guid FeeInvoiceId, string ConcessionType, decimal Amount, string Reason);

public sealed record DecideApprovalRequest(bool Approve, string? Remarks);

public sealed record PaymentAllocationInput(Guid FeeInvoiceId, decimal Amount);

public sealed record RecordPaymentRequest(
    Guid BranchId,
    Guid StudentId,
    PaymentMethod Method,
    string Currency,
    decimal Amount,
    string IdempotencyKey,
    string? ExternalReference,
    IReadOnlyList<PaymentAllocationInput> Allocations,
    string? Notes = null);

public sealed record CreateGatewayOrderRequest(
    decimal Amount,
    string Currency,
    string ReceiptNumber,
    string IdempotencyKey,
    Guid? FeeInvoiceId = null);

public sealed record VerifyGatewayPaymentRequest(
    Guid PaymentId,
    string ProviderOrderId,
    string ProviderPaymentId,
    string Signature);

public sealed record AllocatePaymentRequest(IReadOnlyList<PaymentAllocationInput> Allocations);

public sealed record CancelReissueReceiptRequest(string Reason);

public sealed record RequestRefundRequest(Guid PaymentId, Guid? FeeInvoiceId, decimal Amount, string Currency, string Reason);

public sealed record CreateAccountRequest(string Code, string Name, AccountType AccountType, Guid? ParentAccountId = null, string? Description = null);

public sealed record UpdateAccountRequest(string Name, bool IsActive, string? Description = null);

public sealed record PostJournalRequest(
    DateOnly EntryDate,
    string Description,
    string Currency,
    string ReferenceType,
    string ReferenceId,
    IReadOnlyList<JournalLineInput> Lines,
    bool SaveAsDraft = false);

public sealed record CreateVendorRequest(
    string Name,
    string? ContactEmail,
    string? TaxIdentifier,
    string? Phone = null,
    string? Address = null,
    string? Notes = null);

public sealed record UpdateVendorRequest(
    string Name,
    string? ContactEmail,
    string? TaxIdentifier,
    string? Phone,
    string? Address,
    string? Notes,
    bool IsActive);

public sealed record CreateExpenseRequest(
    Guid BranchId,
    Guid? VendorId,
    string Category,
    string Description,
    string Currency,
    decimal Amount,
    DateOnly ExpenseDate,
    Guid? ExpenseAccountId = null,
    string? BillObjectKey = null);

public sealed record PayExpenseRequest(Guid? PaymentAccountId, string? PaymentReference, DateOnly? PaidDate = null);

public sealed class CreateFeeStructureValidator : AbstractValidator<CreateFeeStructureRequest>
{
    public CreateFeeStructureValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.Items).NotEmpty();
        RuleForEach(x => x.Items).ChildRules(i =>
        {
            i.RuleFor(a => a.Label).NotEmpty().MaximumLength(160);
            i.RuleFor(a => a.Amount).GreaterThan(0m);
            i.RuleFor(a => a.InstalmentNumber).GreaterThanOrEqualTo(1);
        });
    }
}

public sealed class RecordPaymentValidator : AbstractValidator<RecordPaymentRequest>
{
    public RecordPaymentValidator()
    {
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(128);
        RuleForEach(x => x.Allocations).ChildRules(a => a.RuleFor(p => p.Amount).GreaterThan(0m));
    }
}

public sealed class CreateExpenseValidator : AbstractValidator<CreateExpenseRequest>
{
    public CreateExpenseValidator()
    {
        RuleFor(x => x.Category).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(500);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.Amount).GreaterThan(0m);
    }
}
