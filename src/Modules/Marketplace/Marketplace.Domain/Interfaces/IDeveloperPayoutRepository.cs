using Core.Domain.Abstractions;
using Marketplace.Domain.Entities;

namespace Marketplace.Domain.Interfaces;

/// <summary>
/// Repository contract for <see cref="DeveloperPayout"/> persistence operations.
/// Provides developer-scoped paginated payout history retrieval.
/// </summary>
public interface IDeveloperPayoutRepository : IRepository<DeveloperPayout, Guid>
{
    /// <summary>
    /// Returns a paginated list of payouts for a specific developer profile.
    /// </summary>
    /// <param name="developerProfileId">The developer to get payouts for.</param>
    /// <param name="page">1-based page number.</param>
    /// <param name="pageSize">Maximum items per page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A tuple of matching payouts and total count for pagination.</returns>
    Task<(List<DeveloperPayout> Items, int Total)> GetPagedByDeveloperAsync(
        Guid developerProfileId,
        int page,
        int pageSize,
        CancellationToken ct = default
    );
}
