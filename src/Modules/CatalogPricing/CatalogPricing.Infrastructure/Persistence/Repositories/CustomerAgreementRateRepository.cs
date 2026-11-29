using CatalogPricing.Domain.Interfaces;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CatalogPricing.Infrastructure.Persistence.Repositories;

using Entity = CatalogPricing.Domain.Entities.CustomerAgreementRate;

/// <summary>CustomerAgreementRate repository implementation.</summary>
/// <summary>
/// Represents the CustomerAgreementRateRepository type.
/// </summary>
public class CustomerAgreementRateRepository
    : Repository<Entity, Guid>,
        ICustomerAgreementRateRepository
{
    public CustomerAgreementRateRepository(CatalogPricingDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<Entity>> GetByPartyAndOfferingAsync(
        Guid partyId,
        Guid offeringId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e => e.PartyId == partyId && e.OfferingId == offeringId)
            .ToListAsync(ct);
}
