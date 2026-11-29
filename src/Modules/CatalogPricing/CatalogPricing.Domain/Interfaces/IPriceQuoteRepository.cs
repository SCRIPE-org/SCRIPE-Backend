using CatalogPricing.Domain.Entities;
using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Interfaces;

using Entity = Entities.PriceQuote;

/// <summary>PriceQuote repository interface.</summary>
/// <summary>
/// Represents the IPriceQuoteRepository type.
/// </summary>
public interface IPriceQuoteRepository : IRepository<Entity, Guid>
{
    /// <summary>True when <paramref name="quoteNumber"/> is already used by a non-deleted quote for
    /// the tenant (ambient query filter scopes this).</summary>
    Task<bool> QuoteNumberExistsAsync(string quoteNumber, CancellationToken ct = default);

    /// <summary>Tenant discovery for the quote-expiry sweep. The sweep runs with no ambient tenant,
    /// so the repository deliberately bypasses its query filter and returns only explicit tenants.</summary>
    Task<IReadOnlyList<Guid>> GetDistinctTenantIdsWithExpiredActiveQuotesAsync(
        DateTime asOfUtc,
        CancellationToken ct = default
    );

    /// <summary>Expiry candidates for one explicit tenant. The job must advance each candidate with
    /// <see cref="TryExpireAsync"/> rather than trusting this read against a concurrent bind.</summary>
    Task<IReadOnlyList<Entity>> GetExpiredActiveQuotesForTenantAsync(
        Guid tenantId,
        DateTime asOfUtc,
        CancellationToken ct = default
    );

    /// <summary>Active-to-expired compare-and-set. Zero rows means a competing confirmation/bind
    /// or another job instance already won and must not be overwritten.</summary>
    Task<int> TryExpireAsync(
        Guid tenantId,
        Guid quoteId,
        DateTime asOfUtc,
        CancellationToken ct = default
    );

    /// <summary>Returns the persisted calculation for a client idempotency key within the ambient
    /// tenant boundary. Historic quotes without a key are never returned.</summary>
    Task<Entity?> GetByCalculationIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken ct = default
    );
}
