using Core.Domain.Abstractions;
using Marketplace.Domain.Entities;

namespace Marketplace.Domain.Interfaces;

/// <summary>
/// Repository contract for <see cref="AppPurchase"/> persistence operations.
/// Supports duplicate purchase detection and tenant-filtered purchase history.
/// </summary>
public interface IAppPurchaseRepository : IRepository<AppPurchase, Guid>
{
    /// <summary>
    /// Checks if a tenant has already purchased a specific listing (prevents double-purchase).
    /// </summary>
    /// <param name="tenantId">The purchasing tenant.</param>
    /// <param name="appListingId">The listing being checked.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The existing purchase record, or null if not purchased.</returns>
    Task<AppPurchase?> GetByTenantAndListingAsync(
        Guid tenantId,
        Guid appListingId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns a paginated list of purchase records, optionally filtered by tenant.
    /// </summary>
    /// <param name="page">1-based page number.</param>
    /// <param name="pageSize">Maximum items per page.</param>
    /// <param name="tenantId">Optional tenant filter (null = all tenants).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A tuple of matching purchases and total count for pagination.</returns>
    Task<(List<AppPurchase> Items, int Total)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? tenantId,
        CancellationToken ct = default
    );
}
