using Core.Domain.Abstractions;
using Marketplace.Domain.Entities;

namespace Marketplace.Domain.Interfaces;

/// <summary>
/// Repository contract for <see cref="DeveloperProfile"/> persistence operations.
/// Provides tenant-scoped lookup and paginated search for admin management.
/// </summary>
public interface IDeveloperProfileRepository : IRepository<DeveloperProfile, Guid>
{
    /// <summary>
    /// Retrieves the developer profile for a specific tenant.
    /// Each tenant can have at most one developer profile.
    /// </summary>
    /// <param name="tenantId">The tenant ID to look up.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The developer profile, or null if the tenant hasn't registered.</returns>
    Task<DeveloperProfile?> GetByTenantIdAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Returns a paginated list of developer profiles with optional text search.
    /// </summary>
    /// <param name="page">1-based page number.</param>
    /// <param name="pageSize">Maximum items per page.</param>
    /// <param name="search">Optional search across developer name and email.</param>
    /// <param name="tenantId">Optional tenant filter for tenant-scoped queries.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A tuple of matching profiles and total count for pagination.</returns>
    Task<(List<DeveloperProfile> Items, int Total)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        CancellationToken ct = default,
        Guid? tenantId = null
    );
}
