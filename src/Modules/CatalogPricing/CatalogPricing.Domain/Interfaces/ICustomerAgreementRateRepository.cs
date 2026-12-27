using CatalogPricing.Domain.Entities;
using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Interfaces;

using Entity = Entities.CustomerAgreementRate;

/// <summary>CustomerAgreementRate repository interface.</summary>
/// <summary>
/// Represents the ICustomerAgreementRateRepository type.
/// </summary>
public interface ICustomerAgreementRateRepository : IRepository<Entity, Guid>
{
    /// <summary>Negotiated rates for a given contact and offering (there may be more than one across
    /// different effective windows — the caller resolves which is effective as of a given instant).</summary>
    Task<IReadOnlyList<Entity>> GetByContactAndOfferingAsync(
        Guid contactId,
        Guid offeringId,
        CancellationToken ct = default
    );
}
