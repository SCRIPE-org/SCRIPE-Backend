using CatalogPricing.Domain.Entities;
using CatalogPricing.Infrastructure.Persistence;
using Core.Application.Abstractions.Crm;
using Microsoft.EntityFrameworkCore;

namespace CatalogPricing.Infrastructure.Services;

/// <summary>
/// Live CatalogPricing provider implementing <see cref="ICatalogQuoteLookupReader"/>.
/// Queries <c>PriceQuotes</c> for active, unexpired quotations bound to the CRM entity or customer contact.
/// </summary>
public sealed class CatalogQuoteLookupReader : ICatalogQuoteLookupReader
{
    private readonly CatalogPricingDbContext _context;

    public CatalogQuoteLookupReader(CatalogPricingDbContext context)
    {
        _context = context;
    }

    public async Task<bool> HasActiveQuoteAsync(
        Guid tenantId,
        Guid? contactId,
        Guid? sourceEntityId,
        DateTime asOfUtc,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || (!sourceEntityId.HasValue && !contactId.HasValue))
        {
            return false;
        }

        var hasSource = sourceEntityId.HasValue && sourceEntityId.Value != Guid.Empty;
        var hasContact = contactId.HasValue && contactId.Value != Guid.Empty;
        if (!hasSource && !hasContact)
        {
            return false;
        }

        var sourceVal = sourceEntityId.GetValueOrDefault();
        var contactVal = contactId.GetValueOrDefault();

        return await _context
            .PriceQuotes.AsNoTracking()
            .AnyAsync(
                q =>
                    !q.IsDeleted
                    && q.TenantId == tenantId
                    && q.Status == PriceQuoteStatus.Active
                    && q.ExpiresAtUtc > asOfUtc
                    && (
                        (hasSource && q.SourceEntityId == sourceVal)
                        || (hasContact && q.ContactId == contactVal)
                    ),
                ct
            );
    }
}
