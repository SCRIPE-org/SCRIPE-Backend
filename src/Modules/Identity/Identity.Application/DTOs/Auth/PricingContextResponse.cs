namespace Identity.Application.DTOs.Auth;

/// <summary>Full response from the pricing-context endpoint.</summary>
public sealed record PricingContextResponse(
    string? DetectedCountry,
    string RecommendedCurrency,
    IReadOnlyList<SupportedCurrencyDto> SupportedCurrencies
);
