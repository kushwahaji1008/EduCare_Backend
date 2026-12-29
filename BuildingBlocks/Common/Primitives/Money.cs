using System.Globalization;
using EduCore.BuildingBlocks.Domain.Exceptions;

namespace EduCore.BuildingBlocks.Domain.Primitives;

/// <summary>
/// Fixed-precision monetary value object backed strictly by decimal (PostgreSQL numeric(19,4)).
/// Floating-point types (float/double) are strictly prohibited for money across EduCore.
/// </summary>
public readonly record struct Money
{
    public const int MaxScale = 4;

    public decimal Amount { get; }

    public string Currency { get; }

    public Money(decimal amount, string currency)
    {
        if (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length != 3 || !currency.Trim().All(char.IsLetter))
        {
            throw new DomainException("MONEY_INVALID_CURRENCY", "Currency must be a 3-letter ISO 4217 code.");
        }

        if (decimal.Round(amount, MaxScale) != amount)
        {
            throw new DomainException("MONEY_INVALID_PRECISION", $"Monetary amount cannot exceed {MaxScale} decimal places.");
        }

        Amount = decimal.Round(amount, MaxScale, MidpointRounding.ToEven);
        Currency = currency.Trim().ToUpperInvariant();
    }

    public static Money Zero(string currency) => new(0m, currency);

    public static Money FromMinorUnits(long minorUnits, string currency, int minorUnitDecimals = 2)
    {
        if (minorUnitDecimals is < 0 or > MaxScale)
        {
            throw new DomainException("MONEY_INVALID_SCALE", $"Minor unit decimals must be between 0 and {MaxScale}.");
        }

        decimal divisor = 1m;
        for (int i = 0; i < minorUnitDecimals; i++)
        {
            divisor *= 10m;
        }

        return new Money(minorUnits / divisor, currency);
    }

    public long ToMinorUnits(int minorUnitDecimals = 2)
    {
        if (minorUnitDecimals is < 0 or > MaxScale)
        {
            throw new DomainException("MONEY_INVALID_SCALE", $"Minor unit decimals must be between 0 and {MaxScale}.");
        }

        decimal factor = 1m;
        for (int i = 0; i < minorUnitDecimals; i++)
        {
            factor *= 10m;
        }

        decimal scaled = Amount * factor;
        if (decimal.Truncate(scaled) != scaled)
        {
            throw new DomainException("MONEY_PRECISION_LOSS", "Converting to minor units would truncate fractional precision.");
        }

        return checked((long)scaled);
    }

    public Money Add(Money other)
    {
        EnsureSameCurrency(other);
        return new Money(Amount + other.Amount, Currency);
    }

    public Money Subtract(Money other)
    {
        EnsureSameCurrency(other);
        return new Money(Amount - other.Amount, Currency);
    }

    public Money Negate() => new(-Amount, Currency);

    public bool IsZero => Amount == 0m;

    public bool IsNegative => Amount < 0m;

    public static Money operator +(Money left, Money right) => left.Add(right);

    public static Money operator -(Money left, Money right) => left.Subtract(right);

    public override string ToString() => $"{Currency} {Amount.ToString("0.00##", CultureInfo.InvariantCulture)}";

    private void EnsureSameCurrency(Money other)
    {
        if (!string.Equals(Currency, other.Currency, StringComparison.Ordinal))
        {
            throw new DomainException("MONEY_CURRENCY_MISMATCH", $"Cannot combine amounts in '{Currency}' and '{other.Currency}'.");
        }
    }
}
