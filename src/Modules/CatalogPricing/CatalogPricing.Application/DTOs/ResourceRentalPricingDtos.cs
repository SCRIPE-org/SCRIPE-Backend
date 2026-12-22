namespace CatalogPricing.Application.DTOs;

/// <summary>
/// Represents the ConfigureResourceRentalPriceRequest type.
/// </summary>
public sealed record ConfigureResourceRentalPriceRequest(
    string SchedulableResourceId,
    string DisplayName,
    string CurrencyCode,
    decimal UnitPrice,
    DateTime EffectiveFromUtc,
    int? MinDurationMinutes,
    int? MaxDurationMinutes,
    int? IncrementMinutes,
    string? TaxCategoryId
);

/// <summary>Authoritative, current standard-rate configuration for one schedulable resource.</summary>
/// <summary>
/// Represents the ResourceRentalPriceConfigurationResponse type.
/// </summary>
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
    bool WasIdempotentReplay
);

/// <summary>Authoritative scoped read of a resource's standard-rate configuration state.</summary>
/// <remarks>
/// Returns <c>Configured = true</c> with non-null pricing fields when an active published price entry
/// exists, or <c>Configured = false</c> with nullable pricing fields when the authorized resource exists
/// but has no rental price configured yet (never fabricating <c>0</c> or a fallback currency).
/// </remarks>
public sealed record ResourceRentalPriceConfigurationDetailResponse(
    bool Configured,
    string? ResourceRentalOfferingId,
    string SchedulableResourceId,
    string? OfferingId,
    string? PriceBookId,
    string? PriceBookVersionId,
    string? DisplayName,
    string? CurrencyCode,
    decimal? UnitPrice,
    DateTime? EffectiveFromUtc,
    int? MinDurationMinutes,
    int? MaxDurationMinutes,
    int? IncrementMinutes,
    string? TaxCategoryId
)
{
    /// <summary>Creates a typed unconfigured state payload for an existing, authorized resource.</summary>
    public static ResourceRentalPriceConfigurationDetailResponse Unconfigured(
        string encryptedSchedulableResourceId
    ) =>
        new(
            Configured: false,
            ResourceRentalOfferingId: null,
            SchedulableResourceId: encryptedSchedulableResourceId,
            OfferingId: null,
            PriceBookId: null,
            PriceBookVersionId: null,
            DisplayName: null,
            CurrencyCode: null,
            UnitPrice: null,
            EffectiveFromUtc: null,
            MinDurationMinutes: null,
            MaxDurationMinutes: null,
            IncrementMinutes: null,
            TaxCategoryId: null
        );
}
