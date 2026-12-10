using Core.Application.Abstractions;

namespace CatalogPricing.Application;

/// <summary>
/// Registers CatalogPricing bounded entity types with <see cref="IEntityTypeRegistry"/> so
/// cross-module commercial provenance (<c>SourceEntityTypeKey</c>), existence verification, and
/// audit/lookup integrations share canonical module-owned type keys.
/// </summary>
public sealed class CatalogPricingEntityTypeCatalog : IEntityTypeCatalog
{
    public const string OfferingKey = "catalog-pricing.offering";
    public const string PriceQuoteKey = "catalog-pricing.price-quote";
    public const string PriceSnapshotKey = "catalog-pricing.price-snapshot";

    /// <inheritdoc />
    public void Register(IEntityTypeRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);

        registry.Register(
            OfferingKey,
            "CatalogPricing",
            "Offering",
            "العرض التجاري",
            "catalog-pricing.publish-offering",
            hasFrontendScreen: false
        );
        registry.Register(
            PriceQuoteKey,
            "CatalogPricing",
            "Price Quote",
            "عرض السعر",
            "catalog-pricing.calculate-quote",
            hasFrontendScreen: false
        );
        registry.Register(
            PriceSnapshotKey,
            "CatalogPricing",
            "Price Snapshot",
            "لقطة السعر",
            "catalog-pricing.snapshot-price",
            hasFrontendScreen: false
        );
    }
}
