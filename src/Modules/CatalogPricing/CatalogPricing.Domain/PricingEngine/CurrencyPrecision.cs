namespace CatalogPricing.Domain.PricingEngine;

/// <summary>
/// Currency minor-unit precision and deterministic rounding for the pricing engine.
///
/// <b>Rounding rule (work-package judgment call — see the work-package report):</b> neither the
/// Architecture Map §8 nor the Decision Register names a specific midpoint-rounding mode; both
/// only require "decimal + explicit ISO currency, deterministic rounding". This codebase already
/// has a real, twice-repeated convention for monetary midpoint rounding —
/// <c>Core.Application.Helpers.CurrencyHelper.ToSmallestUnit</c> (payment-gateway minor-unit
/// conversion) and <c>Marketplace.Domain.Services.CommissionMath.Split</c> (commission/net split)
/// both use <see cref="MidpointRounding.AwayFromZero"/> at the currency's ISO 4217 minor-unit
/// precision. This engine follows that established repository convention rather than introducing
/// banker's rounding (<see cref="MidpointRounding.ToEven"/>) as a second, inconsistent monetary
/// rounding rule in the same codebase — a tenant should never see $10.005 round differently in a
/// CatalogPricing quote than in a Marketplace commission split. Rounding is applied exactly once,
/// to the final resolved amount, never to intermediate discount steps (so a chain of stacked
/// discounts computes on full decimal precision and only the last step rounds).
///
/// <b>Minor-unit digits</b> mirror <c>CurrencyHelper</c>'s own ISO 4217 tables (zero-decimal,
/// three-decimal, default-two-decimal), duplicated here — not referenced — because
/// <c>CatalogPricing.Domain</c> must not reference <c>Core.Application</c> (the same dependency
/// direction <c>ConflictReasonCode</c> documents for <c>Venue.Domain</c>).
/// Keeping the same three currency lists numerically consistent tenant-wide is a deliberate
/// choice; keeping them in one physical class is not possible across the architecture boundary.
/// </summary>
public static class CurrencyPrecision
{
    private static readonly HashSet<string> ZeroDecimalCurrencies = new(StringComparer.Ordinal)
    {
        "BIF",
        "CLP",
        "DJF",
        "GNF",
        "JPY",
        "KMF",
        "KRW",
        "MGA",
        "PYG",
        "RWF",
        "UGX",
        "VND",
        "VUV",
        "XAF",
        "XOF",
        "XPF",
    };

    private static readonly HashSet<string> ThreeDecimalCurrencies = new(StringComparer.Ordinal)
    {
        // ISO 4217 assigns three minor units to exactly these seven active currencies.
        // IQD and LYD were missing until this was found while vendoring the standard, so
        // Iraqi and Libyan dinar prices rounded to two decimals and lost their fils/dirhams.
        //
        // NOT sourced from the vendored ISO 4217 data in Core.Domain.ReferenceData, and that
        // is deliberate: the vendored set carries CLDR *formatting* digits, which diverge from
        // the standard's minor units on purpose -- it reports 0 for IQD. Wiring it in here
        // would turn a rounding bug into a truncation bug. Its own field is named for display
        // and documented as unsafe for money for exactly this reason.
        "BHD",
        "IQD",
        "JOD",
        "KWD",
        "LYD",
        "OMR",
        "TND",
    };

    /// <summary>ISO 4217 minor-unit decimal digits for <paramref name="currencyCode"/>. Unknown
    /// (but structurally valid) currency codes conservatively use the common two-decimal
    /// convention, matching <c>CurrencyHelper.GetMinorUnitDigits</c>.</summary>
    public static int MinorUnitDigits(string currencyCode)
    {
        var normalized = ValidateCurrencyCode(currencyCode, nameof(currencyCode));
        if (ZeroDecimalCurrencies.Contains(normalized))
            return 0;
        return ThreeDecimalCurrencies.Contains(normalized) ? 3 : 2;
    }

    /// <summary>Rounds <paramref name="amount"/> to <paramref name="currencyCode"/>'s minor-unit
    /// precision using round-half-away-from-zero (see the class doc comment for why).</summary>
    public static decimal Round(decimal amount, string currencyCode) =>
        Math.Round(amount, MinorUnitDigits(currencyCode), MidpointRounding.AwayFromZero);

    /// <summary>
    /// Validates an ISO 4217 alpha-3 currency code shape (exactly three uppercase ASCII letters)
    /// and returns it unchanged. This engine never guesses or normalizes case-insensitively past
    /// this point — "decimal + explicit ISO currency" (Architecture Map §8) means a currency code
    /// is either an exact, valid alpha-3 code or the value is rejected at construction, the same
    /// way <see cref="Core.Domain.Primitives.TimeInterval"/> rejects a non-UTC
    /// <see cref="DateTime"/> at construction rather than silently coercing it.
    /// </summary>
    public static string ValidateCurrencyCode(string currencyCode, string paramName)
    {
        if (string.IsNullOrWhiteSpace(currencyCode))
            throw new ArgumentException("Currency code is required.", paramName);

        if (currencyCode.Length != 3 || !currencyCode.All(c => c is >= 'A' and <= 'Z'))
            throw new ArgumentException(
                $"Currency code '{currencyCode}' must be a 3-letter uppercase ISO 4217 code.",
                paramName
            );

        return currencyCode;
    }
}
