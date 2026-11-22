using CatalogPricing.Domain.Entities;
using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Interfaces;

using Entity = Entities.PriceBookVersion;

/// <summary>PriceBookVersion repository interface.</summary>
/// <summary>
/// Represents the IPriceBookVersionRepository type.
/// </summary>
public interface IPriceBookVersionRepository : IRepository<Entity, Guid>
{
    /// <summary>All versions of a given price book, newest <see cref="Entity.VersionNumber"/> first.</summary>
    Task<IReadOnlyList<Entity>> GetByPriceBookIdAsync(
        Guid priceBookId,
        CancellationToken ct = default
    );

    /// <summary>The highest <see cref="Entity.VersionNumber"/> already assigned under
    /// <paramref name="priceBookId"/>, or 0 when none exist — used to assign the next version
    /// number.</summary>
    Task<int> GetMaxVersionNumberAsync(Guid priceBookId, CancellationToken ct = default);

    /// <summary>The published version of <paramref name="priceBookId"/> whose effective window
    /// contains <paramref name="asOfUtc"/>, or null when none is effective. A future Application
    /// handler maps this into a <c>CandidatePriceBook</c> for the pricing engine.</summary>
    Task<Entity?> GetEffectiveVersionAsync(
        Guid priceBookId,
        DateTime asOfUtc,
        CancellationToken ct = default
    );

    /// <summary>Reads a prior explicit resource-price configuration replay key in the ambient
    /// tenant. This is not a general-purpose version lookup.</summary>
    Task<Entity?> GetByConfigurationIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken ct = default
    );
}
