using Core.Domain.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Domain.Interfaces;

/// <summary>
/// Team repository interface
/// </summary>
public interface ITeamRepository : IRepository<Team, Guid>
{
    /// <summary>
    /// Get paginated list of teams with optional search
    /// </summary>
    Task<(IReadOnlyList<Team> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    );

    Task<(IReadOnlyList<Team> Items, int TotalCount)> GetPagedSortedAsync(
        int page,
        int pageSize,
        string? search,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, ct);

    Task<IReadOnlyList<Guid>?> GetDistinctBranchIdsAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Guid>?>(null);

    Task<(IReadOnlyList<Team> Items, int TotalCount)> GetPagedByBranchesAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyCollection<Guid> allowedBranchIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) => GetPagedSortedAsync(page, pageSize, search, sortBy, sortDirection, ct);

    Task<IReadOnlyList<(Guid TenantId, Guid BranchId)>> GetLookupDistinctBranchPairsAsync(
        IReadOnlyList<Guid> tenantIds,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<(Guid TenantId, Guid BranchId)>>([]);

    Task<(IReadOnlyList<Team> Items, int TotalCount)> GetLookupPagedOperationalScopedAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyCollection<Guid> tenantWideIds,
        IReadOnlyCollection<Guid> restrictedTenantIds,
        IReadOnlyCollection<Guid> allowedBranchIds,
        bool includePlatformRows,
        CancellationToken ct = default
    ) =>
        GetLookupPagedAsync(
            page,
            pageSize,
            search,
            tenantWideIds.Concat(restrictedTenantIds).Distinct().ToArray(),
            includePlatformRows,
            ct
        );

    /// <summary>Lookup-specific page whose tenant predicate is applied before count and pagination.</summary>
    Task<(IReadOnlyList<Team> Items, int TotalCount)> GetLookupPagedAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyList<Guid>? tenantIds,
        bool includePlatformRows,
        CancellationToken ct = default
    );

    /// <summary>
    /// Resolve a team only within the tenant set authorized by the entity lookup registry.
    /// </summary>
    Task<Team?> GetLookupByIdAsync(
        Guid teamId,
        IReadOnlyList<Guid>? tenantIds,
        CancellationToken ct = default
    );
}
