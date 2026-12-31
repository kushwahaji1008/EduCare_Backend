namespace EduCare.Modules.Finance.Contracts;

public enum PaymentMethod
{
    Cash = 1,
    Upi = 2,
    BankTransfer = 3,
    Cheque = 4,
    Gateway = 5
}

public enum AccountType
{
    Asset = 1,
    Liability = 2,
    Equity = 3,
    Income = 4,
    Expense = 5
}

public static class ExpenseStatuses
{
    public const string Draft = "Draft";
    public const string PendingApproval = "PendingApproval";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Paid = "Paid";
}

public static class PaymentStatuses
{
    public const string Pending = "Pending";
    public const string Processing = "Processing";
    public const string Posted = "Posted";
    public const string Failed = "Failed";
    public const string PartiallyRefunded = "PartiallyRefunded";
    public const string Refunded = "Refunded";
}

public static class RefundStatuses
{
    public const string PendingApproval = "PendingApproval";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Executed = "Executed";
}

public static class ConcessionStatuses
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
}

public sealed record GatewayOrderResult(string ProviderName, string ProviderOrderId, long AmountMinorUnits, string Currency);

public interface IPaymentGatewayAdapter
{
    string ProviderName { get; }
    Task<GatewayOrderResult> CreateOrderAsync(decimal amount, string currency, string receiptNumber, string idempotencyKey, CancellationToken ct = default);
    bool VerifyWebhookSignature(string rawPayload, string providedSignature);
    bool VerifyPaymentSignature(string providerOrderId, string providerPaymentId, string providedSignature);
}

public static class FinanceModuleInfo
{
    public const string Name = "FinanceService";
}
