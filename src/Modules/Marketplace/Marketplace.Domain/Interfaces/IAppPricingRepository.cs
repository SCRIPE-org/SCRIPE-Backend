using Core.Domain.Abstractions;
using Marketplace.Domain.Entities;

namespace Marketplace.Domain.Interfaces;

/// <summary>
/// Repository contract for <see cref="AppPricing"/> persistence operations.
/// Provides listing-scoped pricing lookup for the storefront.
/// </summary>
public interface IAppPricingRepository : IRepository<AppPricing, Guid>
{
    /// <summary>
    /// Retrieves the pricing configuration for a specific app listing.
    /// </summary>
    /// <param name="appListingId">The listing to get pricing for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The pricing entity, or null if no pricing has been configured.</returns>
    Task<AppPricing?> GetByListingIdAsync(Guid appListingId, CancellationToken ct = default);
}
