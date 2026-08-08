using Core.Domain.Abstractions;
using CatalogPricing.Domain.Entities;

namespace CatalogPricing.Domain.Interfaces;

using Entity = Entities.PriceQuote;

/// <summary>PriceQuote repository interface.</summary>
public interface IPriceQuoteRepository : IRepository<Entity, Guid>
{
    /// <summary>True when <paramref name="quoteNumber"/> is already used by a non-deleted quote for
    /// the tenant (ambient query filter scopes this).</summary>
    Task<bool> QuoteNumberExistsAsync(string quoteNumber, CancellationToken ct = default);

    /// <summary>Quotes still <see cref="PriceQuoteStatus.Active"/> whose <c>ExpiresAtUtc</c> is at or
    /// before <paramref name="asOfUtc"/> — the input set for a future expiry sweep job, mirroring
    /// <c>ResourceSchedulingBooking</c>'s own <c>BookingHoldExpiryJob</c> pattern. Not itself invoked
    /// by any job in this work package (no commands/jobs are built here).</summary>
    Task<IReadOnlyList<Entity>> GetExpiredActiveQuotesAsync(DateTime asOfUtc, CancellationToken ct = default);
}
