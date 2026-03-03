using Core.Domain.Enums;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for multi-currency edition prices.
/// </summary>
public interface IEditionPriceRepository
{
    /// <summary>Get all prices for an edition (all currencies and billing cycles).</summary>
    Task<List<Entities.EditionPrice>> GetByEditionAsync(
        Guid editionId,
        CancellationToken ct = default
    );

    /// <summary>Get a specific price: edition × currency × billing cycle.</summary>
    Task<Entities.EditionPrice?> GetAsync(
        Guid editionId,
        Currency currency,
        Entities.BillingCycle cycle,
        CancellationToken ct = default
    );

    /// <summary>Upsert a price (create or update).</summary>
    Task UpsertAsync(Entities.EditionPrice price, CancellationToken ct = default);

    /// <summary>Delete all prices for an edition (used when retiring).</summary>
    Task DeleteByEditionAsync(Guid editionId, CancellationToken ct = default);
}
