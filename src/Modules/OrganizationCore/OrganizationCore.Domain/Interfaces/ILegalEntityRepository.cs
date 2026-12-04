using Core.Domain.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Domain.Interfaces;

/// <summary>
/// LegalEntity repository interface
/// </summary>
public interface ILegalEntityRepository : IRepository<LegalEntity, Guid>
{
    /// <summary>
    /// Get paginated list of legalEntities with optional search
    /// </summary>
    Task<(IReadOnlyList<LegalEntity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    );

    Task<(IReadOnlyList<LegalEntity> Items, int TotalCount)> GetPagedSortedAsync(
        int page,
        int pageSize,
        string? search,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, ct);

    /// <summary>
    /// True if any non-deleted BusinessUnit still references this legal entity. Soft-deleting a
    /// parent is an UPDATE (not a real DELETE), so the FK's OnDelete(Restrict) never fires and a
    /// child would otherwise be silently orphaned. Used to reject the delete instead.
    /// </summary>
    Task<bool> HasChildrenAsync(Guid legalEntityId, CancellationToken ct = default);
}
