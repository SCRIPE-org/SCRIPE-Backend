using Core.Domain.Abstractions;

namespace CatalogPricing.Application.Abstractions;

/// <summary>
      /// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
      /// Ensures that CatalogPricing module handlers strictly commit transactions to the CatalogPricingDbContext.
      /// </summary>
public interface ICatalogPricingUnitOfWork : IUnitOfWork
{
}