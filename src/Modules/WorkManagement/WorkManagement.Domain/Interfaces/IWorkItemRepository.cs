using Core.Domain.Abstractions;
using WorkManagement.Domain.Entities;

namespace WorkManagement.Domain.Interfaces;

using Entity = Entities.WorkItem;

/// <summary>
/// WorkItem repository interface.
/// </summary>
public interface IWorkItemRepository : IRepository<Entity, Guid>
{
    /// <summary>
    /// Get a paginated list of work items with optional search and optional
    /// filtering by the owning entity-type key they are attached to.
    /// </summary>
    Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        string? ownerEntityTypeKey = null,
        CancellationToken ct = default,
        Guid? scopedActorId = null
    );

    /// <summary>
    /// Get a paginated, server-sorted list of work items using allowlisted column keys.
    /// </summary>
    Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        string? ownerEntityTypeKey,
        CancellationToken ct,
        Guid? scopedActorId,
        string? sortBy,
        string? sortDirection
    ) => GetPagedAsync(page, pageSize, search, ownerEntityTypeKey, ct, scopedActorId);
}
