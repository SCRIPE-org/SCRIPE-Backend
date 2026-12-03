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
