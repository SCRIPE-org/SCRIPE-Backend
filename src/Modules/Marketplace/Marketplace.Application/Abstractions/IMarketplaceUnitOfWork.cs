using Core.Domain.Abstractions;

namespace Marketplace.Application.Abstractions;

/// <summary>
      /// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
      /// Ensures that Marketplace module handlers strictly commit transactions to the MarketplaceDbContext.
      /// </summary>
public interface IMarketplaceUnitOfWork : IUnitOfWork
{
}