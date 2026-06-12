namespace API.Helpers;

// ── Pricing Context DTOs ──────────────────────────────────────────────────────
// These are HOST-layer only DTOs used by GET /api/v1/auth/signup/pricing-context.
// They are never returned from application layer handlers.

/// <summary>Full response from the pricing-context endpoint.</summary>
public sealed record PricingContextResponse(
    string? DetectedCountry,
    string RecommendedCurrency,
    IReadOnlyList<SupportedCurrencyDto> SupportedCurrencies
);

/// <summary>A single supported currency with display metadata and real-time exchange rate.</summary>
/// <param name="Code">ISO 4217 currency code (e.g. "EGP").</param>
/// <param name="Symbol">Display symbol (e.g. "£").</param>
/// <param name="NameEn">English display name (e.g. "Egyptian Pound").</param>
/// <param name="NameAr">Arabic display name (e.g. "جنيه مصري").</param>
/// <param name="RateFromUsd">
/// How many units of this currency equal 1 USD (from open.er-api.com, cached 24h).
/// Example: 50.85 means 1 USD = 50.85 EGP.
/// Used by the frontend to display approximate local prices when no custom price is set.
/// </param>
public sealed record SupportedCurrencyDto(
    string Code,
    string Symbol,
    string NameEn,
    string NameAr,
    decimal RateFromUsd
);
