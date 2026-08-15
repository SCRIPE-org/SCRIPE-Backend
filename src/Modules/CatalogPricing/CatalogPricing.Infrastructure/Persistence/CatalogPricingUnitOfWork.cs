using Core.Infrastructure.Persistence;
using CatalogPricing.Application.Abstractions;

namespace CatalogPricing.Infrastructure.Persistence;

/// <summary>
      /// CatalogPricing-specific Unit of Work.
      /// Extends the core UnitOfWork to strictly inject and wrap CatalogPricingDbContext.
      /// </summary>
public sealed class CatalogPricingUnitOfWork : UnitOfWork, ICatalogPricingUnitOfWork
{
public CatalogPricingUnitOfWork(CatalogPricingDbContext context) : base(context)
{
}
}