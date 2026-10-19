using Core.Domain.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Domain.Interfaces;

/// <summary>
/// Branch repository interface
/// </summary>
public interface IBranchRepository : IRepository<Branch, Guid>
{
    /// <summary>
    /// Get paginated list of branches with optional search
    /// </summary>
    Task<(IReadOnlyList<Branch> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search = null,
          CancellationToken ct = default);

    /// <summary>Lookup-specific page whose tenant predicate is applied before count and pagination.</summary>
    Task<(IReadOnlyList<Branch> Items, int TotalCount)> GetLookupPagedAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyList<Guid>? tenantIds,
        bool includePlatformRows,
        CancellationToken ct = default);

    /// <summary>
    /// Resolve a branch only within the tenant set authorized by the entity lookup registry.
    /// This allows hierarchy-scoped lookup without widening the ambient tenant filter.
    /// </summary>
    Task<Branch?> GetLookupByIdAsync(
        Guid branchId,
        IReadOnlyList<Guid>? tenantIds,
        CancellationToken ct = default);

    /// <summary>
    /// Returns a ranked page from a bounded candidate set. Tenant predicates are applied before
    /// candidate matching and ranking. Search totals are capped at the candidate budget.
    /// </summary>
    Task<(IReadOnlyList<Branch> Items, int TotalCount)> GetFuzzyLookupPagedAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyList<Guid>? tenantIds,
        bool includePlatformRows,
        CancellationToken ct = default);

    /// <summary>Backfills one bounded batch of missing or stale versioned branch search keys.</summary>
    Task<int> BackfillNormalizedSearchNamesAsync(int batchSize, CancellationToken ct = default);

    /// <summary>
    /// True if any non-deleted Department or Site still references this branch. Soft-deleting a
    /// parent is an UPDATE (not a real DELETE), so the FK's OnDelete(Restrict) never fires and a
    /// child would otherwise be silently orphaned. Used to reject the delete instead.
    /// </summary>
    Task<bool> HasChildrenAsync(Guid branchId, CancellationToken ct = default);
}
