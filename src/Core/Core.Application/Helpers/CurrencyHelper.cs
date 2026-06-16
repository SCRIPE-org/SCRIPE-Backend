namespace Core.Application.Helpers;

/// <summary>
/// Provides currency-related utilities for payment processing.
/// Handles zero-decimal currencies per Stripe's specification:
/// https://stripe.com/docs/currencies#zero-decimal
/// </summary>
public static class CurrencyHelper
{
    /// <summary>
    /// ISO 4217 currencies that do NOT use decimal subunits.
    /// For these currencies, the smallest unit IS the main unit (e.g., ¥1000 = 1000 in Stripe).
    /// </summary>
    private static readonly HashSet<string> ZeroDecimalCurrencies = new(StringComparer.OrdinalIgnoreCase)
    {
        "BIF", // Burundian Franc
        "CLP", // Chilean Peso
        "DJF", // Djiboutian Franc
        "GNF", // Guinean Franc
        "JPY", // Japanese Yen
        "KMF", // Comorian Franc
        "KRW", // South Korean Won
        "MGA", // Malagasy Ariary
        "PYG", // Paraguayan Guaraní
        "RWF", // Rwandan Franc
        "UGX", // Ugandan Shilling
        "VND", // Vietnamese Đồng
        "VUV", // Vanuatu Vatu
        "XAF", // Central African CFA Franc
        "XOF", // West African CFA Franc
        "XPF", // CFP Franc
    };

    /// <summary>
    /// Converts a decimal amount to the smallest currency unit for payment gateway APIs.
    /// For most currencies this means multiplying by 100 (e.g., $10.50 → 1050 cents).
    /// For zero-decimal currencies (JPY, KRW, etc.) the amount is used as-is.
    /// </summary>
    /// <param name="amount">The decimal amount (e.g., 49.99 or 1000).</param>
    /// <param name="currencyCode">ISO 4217 currency code (e.g., "usd", "jpy").</param>
    /// <returns>Amount in the smallest unit suitable for payment gateway APIs.</returns>
    public static long ToSmallestUnit(decimal amount, string currencyCode)
    {
        if (string.IsNullOrWhiteSpace(currencyCode))
            throw new ArgumentException("Currency code is required.", nameof(currencyCode));

        if (ZeroDecimalCurrencies.Contains(currencyCode.Trim()))
        {
            // Zero-decimal: ¥1000 → 1000 (no multiplication)
            return (long)Math.Round(amount);
        }

        // Standard: $49.99 → 4999 cents
        return (long)Math.Round(amount * 100);
    }

    /// <summary>
    /// Returns whether the given currency code is a zero-decimal currency.
    /// </summary>
    public static bool IsZeroDecimal(string currencyCode)
    {
        return !string.IsNullOrWhiteSpace(currencyCode) &&
               ZeroDecimalCurrencies.Contains(currencyCode.Trim());
    }

    /// <summary>
    /// Converts a gateway smallest-unit amount back to major currency units.
    /// </summary>
    public static decimal FromSmallestUnit(long amountInSmallestUnit, string currencyCode)
    {
        if (string.IsNullOrWhiteSpace(currencyCode))
            throw new ArgumentException("Currency code is required.", nameof(currencyCode));

        return IsZeroDecimal(currencyCode)
            ? amountInSmallestUnit
            : amountInSmallestUnit / 100m;
    }
}
