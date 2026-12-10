using CatalogPricing.Domain.Entities;
using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Interfaces;

using Entity = Entities.PriceQuote;

/// <summary>Lightweight scope candidate coordinates for a PriceQuote row.</summary>
public sealed record PriceQuoteScopeCandidate(
    Guid Id,
    Guid? BranchId,
    Guid? SiteId,
    Guid? DepartmentId,
    Guid? FacilityResourceProfileId,
    Guid? SchedulableResourceId
);

/// <summary>PriceQuote repository interface.</summary>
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

    /// <summary>Lightweight scope coordinate candidates for authorization pre-resolution.</summary>
    Task<IReadOnlyList<PriceQuoteScopeCandidate>> GetScopeCandidatesAsync(
        PriceQuoteStatus? status,
        Guid? branchFilterId,
        CancellationToken ct = default
    );

    /// <summary>Returns a SQL-filtered, paged slice of non-deleted quotes within caller scope.</summary>
    Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetScopedPagedAsync(
        PriceQuoteStatus? status,
        Guid? branchFilterId,
        bool isTenantWide,
        IReadOnlyCollection<Guid> allowedBranchIds,
        IReadOnlyCollection<Guid> allowedDepartmentIds,
        IReadOnlyCollection<Guid> allowedSiteIds,
        IReadOnlyCollection<Guid> allowedProfileIds,
        IReadOnlyCollection<Guid> allowedResourceIds,
        int page,
        int pageSize,
        CancellationToken ct = default
    );
}
