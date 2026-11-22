namespace Identity.Application.DTOs.Auth;

/// <summary>A single supported currency with display metadata and real-time exchange rate.</summary>
public sealed record SupportedCurrencyDto(
    string Code,
    string Symbol,
    string NameEn,
    string NameAr,
    decimal RateFromUsd
);
