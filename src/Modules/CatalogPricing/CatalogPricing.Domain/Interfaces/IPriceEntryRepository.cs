using CatalogPricing.Domain.Entities;
using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Interfaces;

using Entity = Entities.PriceEntry;

/// <summary>
/// A fully resolved same-module price-book candidate. It intentionally contains scalar pricing
/// facts rather than EF entities so the Application layer can feed the pure evaluator without
/// reimplementing effective-date or active-book filtering.
/// </summary>
public sealed record EffectivePriceBookEntry(
    Guid PriceBookId,
    Guid PriceBookVersionId,
    Guid OfferingId,
    int Priority,
    decimal UnitPrice,
    string CurrencyCode,
    DateTime EffectiveFromUtc,
    DateTime? EffectiveToUtc
);

/// <summary>PriceEntry repository interface.</summary>
/// <summary>
/// Represents the IPriceEntryRepository type.
/// </summary>
public interface IPriceEntryRepository : IRepository<Entity, Guid>
{
    /// <summary>All price entries within a given price book version.</summary>
    Task<IReadOnlyList<Entity>> GetByPriceBookVersionIdAsync(
        Guid priceBookVersionId,
        CancellationToken ct = default
    );

    /// <summary>The entry for a given offering within a given price book version, or null when the
    /// version carries no price for that offering.</summary>
    Task<Entity?> GetByVersionAndOfferingAsync(
        Guid priceBookVersionId,
        Guid offeringId,
        CancellationToken ct = default
    );

    /// <summary>Active, published, effective default-price candidates for an offering at the
    /// supplied UTC instant. Conditional rules are deliberately not folded into this query.</summary>
    Task<IReadOnlyList<EffectivePriceBookEntry>> GetEffectiveByOfferingAsync(
        Guid offeringId,
        DateTime asOfUtc,
        CancellationToken ct = default
    );

    /// <summary>Batch-resolves effective default-price candidates for a collection of offerings.</summary>
    Task<IReadOnlyList<EffectivePriceBookEntry>> GetEffectiveByOfferingIdsAsync(
        IReadOnlyCollection<Guid> offeringIds,
        DateTime asOfUtc,
        CancellationToken ct = default
    );
}
