using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.BuildingBlocks.Domain.Exceptions;
using EduCore.BuildingBlocks.Infrastructure.Context;
using EduCore.Modules.Finance.Contracts;
using EduCore.Modules.Finance.Domain;
using EduCore.Modules.Finance.Persistence;
using Npgsql;

namespace EduCore.Modules.Finance.Models;

public sealed record CreateFeeCategoryRequest(string Code, string Name);

public sealed record FeeStructureItemInput(Guid FeeCategoryId, string Label, decimal Amount, int InstalmentNumber, DateOnly? DueDate);

public sealed record CreateFeeStructureRequest(string Code, string Name, string Currency, IReadOnlyList<FeeStructureItemInput> Items);

public sealed record CreateVendorRequest(string Name, string? ContactEmail, string? TaxIdentifier);

public sealed record InvoiceItemInput(string Description, decimal Amount);

public sealed record CreateInvoiceRequest(Guid BranchId, Guid StudentId, string Currency, DateOnly DueDate, IReadOnlyList<InvoiceItemInput> Items);

public sealed record RequestConcessionRequest(Guid FeeInvoiceId, string ConcessionType, decimal Amount, string Reason);

public sealed record DecideApprovalRequest(bool Approve, string? Remarks);

public sealed record PaymentAllocationInput(Guid FeeInvoiceId, decimal Amount);

public sealed record RecordPaymentRequest(Guid BranchId, Guid StudentId, PaymentMethod Method, string Currency, decimal Amount, string IdempotencyKey, string? ExternalReference, IReadOnlyList<PaymentAllocationInput> Allocations);

public sealed record CreateGatewayOrderRequest(decimal Amount, string Currency, string ReceiptNumber, string IdempotencyKey, Guid? FeeInvoiceId = null);

public sealed record AllocatePaymentRequest(IReadOnlyList<PaymentAllocationInput> Allocations);

public sealed record CancelReissueReceiptRequest(string Reason);

public sealed record RequestRefundRequest(Guid PaymentId, Guid? FeeInvoiceId, decimal Amount, string Currency, string Reason);

public sealed record CreateAccountRequest(string Code, string Name, AccountType AccountType);

public sealed record PostJournalRequest(DateOnly EntryDate, string Description, string Currency, string ReferenceType, string ReferenceId, IReadOnlyList<JournalLineInput> Lines);

public sealed record CreateExpenseRequest(Guid BranchId, Guid? VendorId, string Category, string Description, string Currency, decimal Amount, DateOnly ExpenseDate);
