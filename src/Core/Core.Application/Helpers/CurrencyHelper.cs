namespace Core.Application.Helpers;

/// <summary>
/// Provides currency-related utilities for payment processing.
/// Uses ISO 4217 minor-unit precision for gateway amount conversion.
/// </summary>
public static class CurrencyHelper
{
    /// <summary>
    /// ISO 4217 currencies that do NOT use decimal subunits.
    /// For these currencies, the smallest unit IS the main unit (e.g., ¥1000 = 1000 in Stripe).
    /// </summary>
    private static readonly HashSet<string> ZeroDecimalCurrencies = new(
        StringComparer.OrdinalIgnoreCase
    )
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
    /// ISO 4217 currencies whose minor unit has three decimal places.
    /// These currencies are common in MENA and must be converted to fils rather than cents.
    /// </summary>
    private static readonly HashSet<string> ThreeDecimalCurrencies = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "BHD", // Bahraini Dinar
        "IQD", // Iraqi Dinar
        "JOD", // Jordanian Dinar
        "KWD", // Kuwaiti Dinar
        "LYD", // Libyan Dinar
        "OMR", // Omani Rial
        "TND", // Tunisian Dinar
    };

    /// <summary>
    /// Converts a decimal amount to the smallest currency unit for payment gateway APIs.
    /// Uses the currency's ISO minor-unit precision: zero, two, or three decimal places.
    /// </summary>
    /// <param name="amount">The decimal amount (e.g., 49.99 or 1000).</param>
    /// <param name="currencyCode">ISO 4217 currency code (e.g., "usd", "jpy").</param>
    /// <returns>Amount in the smallest unit suitable for payment gateway APIs.</returns>
    public static long ToSmallestUnit(decimal amount, string currencyCode)
    {
        if (string.IsNullOrWhiteSpace(currencyCode))
            throw new ArgumentException("Currency code is required.", nameof(currencyCode));

        var factor = GetMinorUnitDigits(currencyCode) switch
        {
            0 => 1m,
            3 => 1000m,
            _ => 100m,
        };

        return checked((long)decimal.Round(amount * factor, 0, MidpointRounding.AwayFromZero));
    }

    /// <summary>
    /// Returns whether the given currency code is a zero-decimal currency.
    /// </summary>
    public static bool IsZeroDecimal(string currencyCode)
    {
        return !string.IsNullOrWhiteSpace(currencyCode)
            && ZeroDecimalCurrencies.Contains(currencyCode.Trim());
    }

    /// <summary>
    /// Returns ISO 4217 minor-unit decimal digits used by payment gateways.
    /// Unknown currencies conservatively use the common two-decimal convention.
    /// </summary>
    public static int GetMinorUnitDigits(string currencyCode)
    {
        if (string.IsNullOrWhiteSpace(currencyCode))
            throw new ArgumentException("Currency code is required.", nameof(currencyCode));

        var normalized = currencyCode.Trim();
        if (ZeroDecimalCurrencies.Contains(normalized))
            return 0;
        return ThreeDecimalCurrencies.Contains(normalized) ? 3 : 2;
    }

    /// <summary>
    /// Converts a gateway smallest-unit amount back to major currency units.
    /// </summary>
    public static decimal FromSmallestUnit(long amountInSmallestUnit, string currencyCode)
    {
        if (string.IsNullOrWhiteSpace(currencyCode))
            throw new ArgumentException("Currency code is required.", nameof(currencyCode));

        var divisor = GetMinorUnitDigits(currencyCode) switch
        {
            0 => 1m,
            3 => 1000m,
            _ => 100m,
        };

        return amountInSmallestUnit / divisor;
    }
}
