using System.Linq.Expressions;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of ICrmPersonContactRefRepository.
/// </summary>
public class CrmPersonContactRefRepository
    : Repository<CrmPersonContactRef, Guid>,
        ICrmPersonContactRefRepository
{
    private readonly CRMDbContext _context;

    public CrmPersonContactRefRepository(CRMDbContext context)
        : base(context)
    {
        _context = context;
    }

    public async Task<CrmPersonContactRef?> GetByPersonContactIdAsync(
        Guid personContactId,
        CancellationToken ct = default
    )
    {
        return await _context
            .PersonContactRefs.AsNoTracking()
            .Where(new NotDeletedSpec<CrmPersonContactRef>())
            .FirstOrDefaultAsync(x => x.PersonContactId == personContactId, ct);
    }

    public async Task<CrmPersonContactRef?> GetByIdWithTrackingAsync(
        Guid id,
        CancellationToken ct = default
    )
    {
        return await _context
            .PersonContactRefs.Where(new NotDeletedSpec<CrmPersonContactRef>())
            .FirstOrDefaultAsync(x => x.Id == id, ct);
    }

    public Task<(IReadOnlyList<CrmPersonContactRef> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmPersonContactRef, bool>>? visibilityFilter = null,
        string? search = null,
        Guid? primaryAccountId = null,
        CancellationToken ct = default
    ) =>
        GetPagedMatchingContactIdsAsync(
            page,
            pageSize,
            visibilityFilter,
            search,
            primaryAccountId,
            null,
            null,
            null,
            ct
        );

    public Task<(IReadOnlyList<CrmPersonContactRef> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmPersonContactRef, bool>>? visibilityFilter,
        string? search,
        Guid? primaryAccountId,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetPagedMatchingContactIdsAsync(
            page,
            pageSize,
            visibilityFilter,
            search,
            primaryAccountId,
            null,
            sortBy,
            sortDirection,
            ct
        );

    public Task<(
        IReadOnlyList<CrmPersonContactRef> Items,
        int TotalCount
    )> GetPagedMatchingContactIdsAsync(
        int page,
        int pageSize,
        Expression<Func<CrmPersonContactRef, bool>>? visibilityFilter,
        string? search,
        Guid? primaryAccountId,
        IReadOnlyCollection<Guid>? matchedPersonContactIds,
        CancellationToken ct = default
    ) =>
        GetPagedMatchingContactIdsAsync(
            page,
            pageSize,
            visibilityFilter,
            search,
            primaryAccountId,
            matchedPersonContactIds,
            null,
            null,
            ct
        );

    public async Task<(
        IReadOnlyList<CrmPersonContactRef> Items,
        int TotalCount
    )> GetPagedMatchingContactIdsAsync(
        int page,
        int pageSize,
        Expression<Func<CrmPersonContactRef, bool>>? visibilityFilter,
        string? search,
        Guid? primaryAccountId,
        IReadOnlyCollection<Guid>? matchedPersonContactIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    )
    {
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;
        if (pageSize > 100)
            pageSize = 100;

        var query = AsNoTracking().Where(new NotDeletedSpec<CrmPersonContactRef>());

        if (visibilityFilter != null)
        {
            query = query.Where(visibilityFilter);
        }

        if (primaryAccountId.HasValue && primaryAccountId.Value != Guid.Empty)
        {
            query = query.Where(x => x.PrimaryAccountId == primaryAccountId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLowerInvariant();
            var canonicalContactIds = matchedPersonContactIds is { Count: > 0 }
                ? matchedPersonContactIds.ToList()
                : null;
            query = query.Where(x =>
                (canonicalContactIds != null && canonicalContactIds.Contains(x.PersonContactId))
                || (x.JobTitleSnapshot != null && x.JobTitleSnapshot.ToLower().Contains(s))
                || (x.DepartmentName != null && x.DepartmentName.ToLower().Contains(s))
                || (x.CommercialNotes != null && x.CommercialNotes.ToLower().Contains(s))
            );
        }

        var totalCount = await query.CountAsync(ct);

        var descending = CrmSortDirectionHelper.IsDescending(sortDirection);
        query = CrmSortDirectionHelper.NormalizeKey(sortBy) switch
        {
            "jobtitlesnapshot" => descending
                ? query.OrderByDescending(x => x.JobTitleSnapshot).ThenBy(x => x.Id)
                : query.OrderBy(x => x.JobTitleSnapshot).ThenBy(x => x.Id),
            "departmentname" => descending
                ? query.OrderByDescending(x => x.DepartmentName).ThenBy(x => x.Id)
                : query.OrderBy(x => x.DepartmentName).ThenBy(x => x.Id),
            "primaryaccountid" => descending
                ? query.OrderByDescending(x => x.PrimaryAccountId).ThenBy(x => x.Id)
                : query.OrderBy(x => x.PrimaryAccountId).ThenBy(x => x.Id),
            "createdat" => descending
                ? query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id)
                : query.OrderBy(x => x.CreatedAt).ThenBy(x => x.Id),
            "modifiedat" => descending
                ? query.OrderByDescending(x => x.ModifiedAt).ThenBy(x => x.Id)
                : query.OrderBy(x => x.ModifiedAt).ThenBy(x => x.Id),
            _ => query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id),
        };

        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<IReadOnlyDictionary<Guid, CrmPersonContactRef>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    )
    {
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, CrmPersonContactRef>();
        }

        var distinctIds = ids.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctIds.Count == 0)
        {
            return new Dictionary<Guid, CrmPersonContactRef>();
        }

        var result = new Dictionary<Guid, CrmPersonContactRef>(distinctIds.Count);
        foreach (var batch in distinctIds.Chunk(500))
        {
            var chunkRows = await _context
                .PersonContactRefs.AsNoTracking()
                .Where(new NotDeletedSpec<CrmPersonContactRef>())
                .Where(x => batch.Contains(x.Id))
                .ToListAsync(ct);

            foreach (var row in chunkRows)
            {
                result.TryAdd(row.Id, row);
            }
        }

        return result;
    }

    public async Task<IReadOnlyDictionary<Guid, CrmPersonContactRef>> GetByPersonContactIdsAsync(
        IReadOnlyCollection<Guid> personContactIds,
        CancellationToken ct = default
    )
    {
        var distinctIds = personContactIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctIds.Count == 0)
        {
            return new Dictionary<Guid, CrmPersonContactRef>();
        }

        var result = new Dictionary<Guid, CrmPersonContactRef>(distinctIds.Count);
        foreach (var batch in distinctIds.Chunk(500))
        {
            var rows = await _context
                .PersonContactRefs.AsNoTracking()
                .Where(new NotDeletedSpec<CrmPersonContactRef>())
                .Where(x => batch.Contains(x.PersonContactId))
                .ToListAsync(ct);

            foreach (var row in rows)
            {
                result.TryAdd(row.PersonContactId, row);
            }
        }

        return result;
    }

    public async Task<IReadOnlyDictionary<Guid, int>> CountByAccountIdsAsync(
        IReadOnlyCollection<Guid> accountIds,
        Expression<Func<CrmPersonContactRef, bool>>? visibilityFilter = null,
        CancellationToken ct = default
    )
    {
        var distinctIds = accountIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctIds.Count == 0)
        {
            return new Dictionary<Guid, int>();
        }

        var result = new Dictionary<Guid, int>();
        foreach (var batch in distinctIds.Chunk(500))
        {
            var query = _context
                .PersonContactRefs.AsNoTracking()
                .Where(new NotDeletedSpec<CrmPersonContactRef>())
                .Where(x =>
                    x.PrimaryAccountId.HasValue && batch.Contains(x.PrimaryAccountId.Value)
                );

            if (visibilityFilter != null)
            {
                query = query.Where(visibilityFilter);
            }

            var rows = await query
                .GroupBy(x => x.PrimaryAccountId!.Value)
                .Select(g => new { AccountId = g.Key, Count = g.Count() })
                .ToListAsync(ct);

            foreach (var row in rows)
            {
                result[row.AccountId] = row.Count;
            }
        }

        return result;
    }
}
