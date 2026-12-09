using Core.Domain.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Domain.Interfaces;

/// <summary>
/// Site repository interface
/// </summary>
public interface ISiteRepository : IRepository<Site, Guid>
{
    /// <summary>
    /// Get paginated list of sites with optional search
    /// </summary>
    Task<(IReadOnlyList<Site> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    );

    Task<(IReadOnlyList<Site> Items, int TotalCount)> GetPagedSortedAsync(
        int page,
        int pageSize,
        string? search,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, ct);

    Task<IReadOnlyList<Guid>?> GetDistinctBranchIdsAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Guid>?>(null);

    Task<(IReadOnlyList<Site> Items, int TotalCount)> GetPagedByBranchesAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyCollection<Guid> allowedBranchIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) => GetPagedSortedAsync(page, pageSize, search, sortBy, sortDirection, ct);
}
