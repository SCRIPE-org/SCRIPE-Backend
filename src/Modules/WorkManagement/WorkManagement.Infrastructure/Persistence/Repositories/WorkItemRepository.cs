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

    public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        string? ownerEntityTypeKey = null,
        CancellationToken ct = default,
        Guid? scopedActorId = null
    )
    {
        // Clamp paging before Skip/Take. The controller only caps the upper bound of
        // pageSize; an unclamped page<=0 (negative OFFSET) or pageSize<=0 (invalid Take)
        // is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;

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

        // Tasks surface most-urgent first: highest priority, then soonest due, then oldest.
        var items = await query
            .OrderByDescending(e => e.Priority)
            .ThenBy(e => e.DueAt)
            .ThenBy(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }
}
