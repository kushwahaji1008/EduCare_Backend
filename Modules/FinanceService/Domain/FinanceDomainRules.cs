using EduCare.Modules.Finance.Contracts;

namespace EduCare.Modules.Finance.Domain;

public sealed record DefaultAccountSpec(string Code, string Name, AccountType AccountType, string Description);

public static class FinanceDomainRules
{
    public static readonly IReadOnlyList<DefaultAccountSpec> DefaultChartOfAccounts =
    [
        new("1000", "Cash in Hand", AccountType.Asset, "Physical cash collected at fee counter"),
        new("1010", "Bank Account", AccountType.Asset, "Primary operating bank and gateway settlements"),
        new("1100", "Accounts Receivable - Fees", AccountType.Asset, "Student fee dues receivable"),
        new("2000", "Advance Fee Deposits", AccountType.Liability, "Unallocated student fee advances"),
        new("3000", "Institution General Fund", AccountType.Equity, "Retained equity and opening corpus"),
        new("4000", "Tuition & Fee Income", AccountType.Income, "Recognized student tuition and academic fee revenue"),
        new("4100", "Late Fine Income", AccountType.Income, "Late fee penalties collected"),
        new("5000", "Operating Expenses", AccountType.Expense, "General institutional operating expenses"),
        new("5100", "Fee Refunds & Waivers", AccountType.Expense, "Approved fee refunds and concessions")
    ];

    public static bool IsMakerCheckerViolation(Guid requestedByUserId, Guid actorUserId) =>
        requestedByUserId == actorUserId;

    public static decimal ComputeRefundableRemaining(decimal paymentAmount, decimal alreadyCommittedRefunds) =>
        Math.Max(0m, decimal.Round(paymentAmount - alreadyCommittedRefunds, 4));

    public static bool IsValidRefundAmount(decimal requestedAmount, decimal paymentAmount, decimal alreadyCommittedRefunds) =>
        requestedAmount > 0m && decimal.Round(requestedAmount, 4) <= ComputeRefundableRemaining(paymentAmount, alreadyCommittedRefunds);

    public static bool IsBalanced(decimal totalDebit, decimal totalCredit) =>
        totalDebit > 0m && decimal.Round(totalDebit, 4) == decimal.Round(totalCredit, 4);

    public static string BuildIdempotencyCacheKey(Guid tenantId, string idempotencyKey) =>
        $"finance:idempotency:{tenantId:D}:{idempotencyKey.Trim()}";

    public static string BuildWebhookCacheKey(string providerEventId) =>
        $"finance:webhook:{providerEventId.Trim()}";

    public static string BuildDashboardCacheKey(Guid tenantId, Guid? branchId, string rangeKey) =>
        $"finance:dashboard:{tenantId:D}:{(branchId.HasValue ? branchId.Value.ToString("D") : "all")}:{rangeKey}";

    public static string CsvEscape(string? value)
    {
        if (string.IsNullOrEmpty(value)) { return string.Empty; }
        string safe = value.Trim();
        // Neutralize CSV formula injection for spreadsheet exports
        if (safe.Length > 0 && (safe[0] == '=' || safe[0] == '+' || safe[0] == '-' || safe[0] == '@'))
        {
            safe = "'" + safe;
        }
        return safe.Contains(',') || safe.Contains('"') || safe.Contains('\n') || safe.Contains('\r')
            ? $"\"{safe.Replace("\"", "\"\"")}\""
            : safe;
    }
}
