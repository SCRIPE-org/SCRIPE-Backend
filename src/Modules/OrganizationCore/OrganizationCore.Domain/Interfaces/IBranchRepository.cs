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

    /// <summary>
    /// True if any non-deleted Department or Site still references this branch. Soft-deleting a
    /// parent is an UPDATE (not a real DELETE), so the FK's OnDelete(Restrict) never fires and a
    /// child would otherwise be silently orphaned. Used to reject the delete instead.
    /// </summary>
    Task<bool> HasChildrenAsync(Guid branchId, CancellationToken ct = default);
}