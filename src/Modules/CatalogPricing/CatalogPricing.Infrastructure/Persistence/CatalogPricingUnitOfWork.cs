using CatalogPricing.Application.Abstractions;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CatalogPricing.Infrastructure.Persistence;

/// <summary>
/// CatalogPricing-specific Unit of Work.
/// Extends the core UnitOfWork to strictly inject and wrap CatalogPricingDbContext.
/// </summary>
public sealed class CatalogPricingUnitOfWork : UnitOfWork, ICatalogPricingUnitOfWork
{
    public CatalogPricingUnitOfWork(CatalogPricingDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public bool IsConcurrencyConflict(Exception exception) =>
        exception is DbUpdateConcurrencyException;

    /// <inheritdoc />
    public bool IsWriteConflict(Exception exception) => exception is DbUpdateException;
}
