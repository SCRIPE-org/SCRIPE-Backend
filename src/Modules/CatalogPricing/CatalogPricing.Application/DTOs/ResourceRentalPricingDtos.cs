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
    string? TaxCategoryId,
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
    string? TaxCategoryId,
    bool WasIdempotentReplay);

/// <summary>Authoritative scoped read of a resource's one active standard-rate configuration.</summary>
public sealed record ResourceRentalPriceConfigurationDetailResponse(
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
    string? TaxCategoryId);
