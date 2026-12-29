namespace EduCore.Modules.Finance.Contracts;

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

public sealed record GatewayOrderResult(string ProviderName, string ProviderOrderId, long AmountMinorUnits, string Currency);

public interface IPaymentGatewayAdapter
{
    string ProviderName { get; }
    Task<GatewayOrderResult> CreateOrderAsync(decimal amount, string currency, string receiptNumber, string idempotencyKey, CancellationToken ct = default);
    bool VerifyWebhookSignature(string rawPayload, string providedSignature);
}

public static class FinanceModuleInfo
{
    public const string Name = "FinanceService";
}
