namespace CatalogPricing.Application.DTOs;

public sealed record ConfigureResourceRentalPriceRequest(
    string SchedulableResourceId,
    string DisplayName,
    string CurrencyCode,
    decimal UnitPrice,
    DateTime EffectiveFromUtc,
    int? MinDurationMinutes,
    int? MaxDurationMinutes,
    int? IncrementMinutes,
    string IdempotencyKey);

/// <summary>Authoritative, current standard-rate configuration for one schedulable resource.</summary>
public sealed record ResourceRentalPriceConfigurationResponse(
    string ResourceRentalOfferingId,
    string SchedulableResourceId,
    string OfferingId,
    string PriceBookId,
    string PriceBookVersionId,
    string DisplayName,
    string CurrencyCode,
    decimal UnitPrice,
    DateTime EffectiveFromUtc,
    int? MinDurationMinutes,
    int? MaxDurationMinutes,
    int? IncrementMinutes,
    bool WasIdempotentReplay);
