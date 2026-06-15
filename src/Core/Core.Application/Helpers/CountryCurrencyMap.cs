using Core.Domain.Enums;

namespace Core.Application.Helpers;

/// <summary>
/// Maps ISO 3166-1 alpha-2 country codes to the most-used local currency.
/// Used exclusively for the signup plan-picker UX — the detected currency is
/// a hint, not a financial decision. The backend always validates on checkout.
/// Default fallback: USD.
/// </summary>
public static class CountryCurrencyMap
{
    private static readonly Dictionary<string, Currency> _map = new(StringComparer.OrdinalIgnoreCase)
    {
        // ── Middle East / Gulf ─────────────────────────────────────────────
        ["EG"] = Currency.EGP,   // Egypt
        ["SA"] = Currency.SAR,   // Saudi Arabia
        ["AE"] = Currency.AED,   // UAE
        ["KW"] = Currency.KWD,   // Kuwait
        ["QA"] = Currency.QAR,   // Qatar
        ["BH"] = Currency.BHD,   // Bahrain
        ["OM"] = Currency.OMR,   // Oman
        ["JO"] = Currency.USD,   // Jordan (uses USD widely)
        ["LB"] = Currency.USD,   // Lebanon (USD dominant)
        ["IQ"] = Currency.USD,   // Iraq
        ["YE"] = Currency.USD,   // Yemen

        // ── Europe ────────────────────────────────────────────────────────
        ["GB"] = Currency.GBP,   // United Kingdom
        ["DE"] = Currency.EUR,   // Germany
        ["FR"] = Currency.EUR,   // France
        ["IT"] = Currency.EUR,   // Italy
        ["ES"] = Currency.EUR,   // Spain
        ["NL"] = Currency.EUR,   // Netherlands
        ["BE"] = Currency.EUR,   // Belgium
        ["AT"] = Currency.EUR,   // Austria
        ["PT"] = Currency.EUR,   // Portugal
        ["FI"] = Currency.EUR,   // Finland
        ["GR"] = Currency.EUR,   // Greece
        ["IE"] = Currency.EUR,   // Ireland
        ["SK"] = Currency.EUR,   // Slovakia
        ["SI"] = Currency.EUR,   // Slovenia
        ["LU"] = Currency.EUR,   // Luxembourg
        ["MT"] = Currency.EUR,   // Malta
        ["CY"] = Currency.EUR,   // Cyprus
        ["EE"] = Currency.EUR,   // Estonia
        ["LV"] = Currency.EUR,   // Latvia
        ["LT"] = Currency.EUR,   // Lithuania
        ["HR"] = Currency.EUR,   // Croatia

        // ── Asia ──────────────────────────────────────────────────────────
        ["JP"] = Currency.JPY,   // Japan
        ["CN"] = Currency.CNY,   // China
        ["IN"] = Currency.INR,   // India
        ["TR"] = Currency.TRY,   // Turkey

        // ── Americas ──────────────────────────────────────────────────────
        ["BR"] = Currency.BRL,   // Brazil
    };

    /// <summary>
    /// Resolves a country code to a currency.
    /// Returns USD if the country is unknown or not in the map.
    /// </summary>
    public static Currency Resolve(string? countryCode)
        => !string.IsNullOrEmpty(countryCode)
           && _map.TryGetValue(countryCode, out var c)
             ? c
             : Currency.USD;
}
