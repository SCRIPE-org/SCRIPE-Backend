using Core.Domain.Abstractions;

namespace CatalogPricing.Application.Abstractions;

/// <summary>
/// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
/// Ensures that CatalogPricing module handlers strictly commit transactions to the CatalogPricingDbContext.
/// </summary>
public interface ICatalogPricingUnitOfWork : IUnitOfWork
{
    /// <summary>
    /// Returns true when <paramref name="exception"/> represents an optimistic concurrency conflict
    /// raised while persisting changes.
    /// </summary>
    bool IsConcurrencyConflict(Exception exception);

    /// <summary>
    /// Returns true when <paramref name="exception"/> represents a persistence write failure
    /// (such as a unique-constraint race or update conflict).
    /// </summary>
    bool IsWriteConflict(Exception exception);
}
