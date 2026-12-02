using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using WorkManagement.Domain.Interfaces;
using WorkManagement.Domain.Specifications;
using WorkManagement.Infrastructure.Persistence;

namespace WorkManagement.Infrastructure.Persistence.Repositories;

using Entity = WorkManagement.Domain.Entities.WorkItem;

/// <summary>
/// WorkItem repository implementation. All queries run under the
/// WorkManagementDbContext global tenant filter, so results are scoped to the
/// active tenant automatically.
/// </summary>
public class WorkItemRepository : Repository<Entity, Guid>, IWorkItemRepository
{
    public WorkItemRepository(WorkManagementDbContext context)
        : base(context) { }

    public Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        string? ownerEntityTypeKey = null,
        CancellationToken ct = default,
        Guid? scopedActorId = null
    ) =>
        GetPagedAsync(
            page,
            pageSize,
            search,
            ownerEntityTypeKey,
            ct,
            scopedActorId,
            sortBy: null,
            sortDirection: null
        );

    public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        string? ownerEntityTypeKey,
        CancellationToken ct,
        Guid? scopedActorId,
        string? sortBy,
        string? sortDirection
    )
    {
        // Clamp paging before Skip/Take. The controller only caps the upper bound of
        // pageSize; an unclamped page<=0 (negative OFFSET) or pageSize<=0 (invalid Take)
        // is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;
        if (pageSize > 100)
            pageSize = 100;

        var query = AsNoTracking().Where(new NotDeletedSpec<Entity>());

        if (!string.IsNullOrEmpty(ownerEntityTypeKey))
        {
            query = query.Where(e => e.OwnerEntityTypeKey == ownerEntityTypeKey);
        }

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new WorkItemSearchSpec(search));
        }

        if (scopedActorId.HasValue)
        {
            var actorId = scopedActorId.Value;
            if (actorId == Guid.Empty)
            {
                return ([], 0);
            }

            query = query.Where(e => e.AssignedToId == actorId || e.CreatedBy == actorId);
        }

        var totalCount = await query.CountAsync(ct);

        // Tasks surface most-urgent first by default: highest priority, then soonest due, then oldest.
        var items = await ApplySort(query, sortBy, sortDirection)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    private static IOrderedQueryable<Entity> ApplySort(
        IQueryable<Entity> query,
        string? sortBy,
        string? sortDirection
    )
    {
        var descending = !string.Equals(
            sortDirection?.Trim(),
            "asc",
            StringComparison.OrdinalIgnoreCase
        );

        return (sortBy?.Trim().ToLowerInvariant()) switch
        {
            "title" => descending
                ? query.OrderByDescending(e => e.Title).ThenBy(e => e.Id)
                : query.OrderBy(e => e.Title).ThenBy(e => e.Id),
            "status" => descending
                ? query.OrderByDescending(e => e.Status).ThenBy(e => e.Id)
                : query.OrderBy(e => e.Status).ThenBy(e => e.Id),
            "priority" => descending
                ? query.OrderByDescending(e => e.Priority).ThenBy(e => e.Id)
                : query.OrderBy(e => e.Priority).ThenBy(e => e.Id),
            "dueat" => descending
                ? query.OrderByDescending(e => e.DueAt).ThenBy(e => e.Id)
                : query.OrderBy(e => e.DueAt).ThenBy(e => e.Id),
            "ownerentitytypekey" => descending
                ? query.OrderByDescending(e => e.OwnerEntityTypeKey).ThenBy(e => e.Id)
                : query.OrderBy(e => e.OwnerEntityTypeKey).ThenBy(e => e.Id),
            "assignedtoid" => descending
                ? query.OrderByDescending(e => e.AssignedToId).ThenBy(e => e.Id)
                : query.OrderBy(e => e.AssignedToId).ThenBy(e => e.Id),
            "isactive" => descending
                ? query.OrderByDescending(e => e.IsActive).ThenBy(e => e.Id)
                : query.OrderBy(e => e.IsActive).ThenBy(e => e.Id),
            "completedat" => descending
                ? query.OrderByDescending(e => e.CompletedAt).ThenBy(e => e.Id)
                : query.OrderBy(e => e.CompletedAt).ThenBy(e => e.Id),
            "createdat" => descending
                ? query.OrderByDescending(e => e.CreatedAt).ThenBy(e => e.Id)
                : query.OrderBy(e => e.CreatedAt).ThenBy(e => e.Id),
            _ => query
                .OrderByDescending(e => e.Priority)
                .ThenBy(e => e.DueAt)
                .ThenBy(e => e.CreatedAt)
                .ThenBy(e => e.Id),
        };
    }
}
