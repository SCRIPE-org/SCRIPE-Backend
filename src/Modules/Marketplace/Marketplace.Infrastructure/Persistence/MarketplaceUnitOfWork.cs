using Core.Infrastructure.Persistence;
using Marketplace.Application.Abstractions;

namespace Marketplace.Infrastructure.Persistence;

/// <summary>
/// Marketplace-specific Unit of Work implementation.
/// Extends the core <see cref="UnitOfWork"/> to strictly inject and wrap
/// <see cref="MarketplaceDbContext"/>, ensuring transactional isolation for
/// all Marketplace write operations.
/// </summary>
public sealed class MarketplaceUnitOfWork : UnitOfWork, IMarketplaceUnitOfWork
{
    /// <summary>Initializes the unit of work with the Marketplace database context.</summary>
    public MarketplaceUnitOfWork(MarketplaceDbContext context)
        : base(context) { }
}
