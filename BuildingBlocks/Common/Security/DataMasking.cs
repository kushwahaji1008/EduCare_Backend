namespace EduCore.BuildingBlocks.Application.Security;

/// <summary>
/// Masks personally identifiable and financial fields before logging, UI rendering,
/// or ordinary API responses (SEC-DATA-004, SEC-AUD-002).
/// </summary>
public static class DataMasking
{
    public static string MaskEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return string.Empty;
        }

        int at = email.IndexOf('@', StringComparison.Ordinal);
        if (at <= 1)
        {
            return at > 0 ? $"*{email[at..]}" : "***";
        }

        return $"{email[0]}***{email[at - 1]}{email[at..]}";
    }

    public static string MaskPhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            return string.Empty;
        }

        string trimmed = phone.Trim();
        return trimmed.Length <= 4
            ? new string('*', trimmed.Length)
            : $"{new string('*', trimmed.Length - 4)}{trimmed[^4..]}";
    }

    public static string MaskSecret(string? secret) =>
        string.IsNullOrEmpty(secret) ? string.Empty : "[REDACTED]";

    public static string MaskBankAccount(string? accountNumber)
    {
        if (string.IsNullOrWhiteSpace(accountNumber))
        {
            return string.Empty;
        }

        string trimmed = accountNumber.Trim();
        return trimmed.Length <= 4
            ? new string('X', trimmed.Length)
            : $"{new string('X', trimmed.Length - 4)}{trimmed[^4..]}";
    }

    public static bool IsSensitiveKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        string normalized = key.ToLowerInvariant();
        return normalized.Contains("password", StringComparison.Ordinal)
            || normalized.Contains("secret", StringComparison.Ordinal)
            || normalized.Contains("token", StringComparison.Ordinal)
            || normalized.Contains("apikey", StringComparison.Ordinal)
            || normalized.Contains("api_key", StringComparison.Ordinal)
            || normalized.Contains("authorization", StringComparison.Ordinal)
            || normalized.Contains("cookie", StringComparison.Ordinal)
            || normalized.Contains("otp", StringComparison.Ordinal)
            || normalized.Contains("cvv", StringComparison.Ordinal)
            || normalized.Contains("pin", StringComparison.Ordinal)
            || normalized.Contains("credential", StringComparison.Ordinal);
    }
}
