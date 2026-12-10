using System.Linq.Expressions;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of ICrmContactPartyRefRepository.
/// </summary>
public class CrmContactPartyRefRepository
    : Repository<CrmContactPartyRef, Guid>,
        ICrmContactPartyRefRepository
{
    private readonly CRMDbContext _context;

    public CrmContactPartyRefRepository(CRMDbContext context)
        : base(context)
    {
        _context = context;
    }

    public async Task<CrmContactPartyRef?> GetByPersonPartyIdAsync(
        Guid personPartyId,
        CancellationToken ct = default
    )
    {
        return await _context
            .ContactPartyRefs.AsNoTracking()
            .Where(new NotDeletedSpec<CrmContactPartyRef>())
            .FirstOrDefaultAsync(x => x.PersonPartyId == personPartyId, ct);
    }

    public async Task<CrmContactPartyRef?> GetByIdWithTrackingAsync(
        Guid id,
        CancellationToken ct = default
    )
    {
        return await _context
            .ContactPartyRefs.Where(new NotDeletedSpec<CrmContactPartyRef>())
            .FirstOrDefaultAsync(x => x.Id == id, ct);
    }

    public Task<(IReadOnlyList<CrmContactPartyRef> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmContactPartyRef, bool>>? visibilityFilter = null,
        string? search = null,
        Guid? primaryAccountId = null,
        CancellationToken ct = default
    ) =>
        GetPagedMatchingPartyIdsAsync(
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

    public Task<(IReadOnlyList<CrmContactPartyRef> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmContactPartyRef, bool>>? visibilityFilter,
        string? search,
        Guid? primaryAccountId,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetPagedMatchingPartyIdsAsync(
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
        IReadOnlyList<CrmContactPartyRef> Items,
        int TotalCount
    )> GetPagedMatchingPartyIdsAsync(
        int page,
        int pageSize,
        Expression<Func<CrmContactPartyRef, bool>>? visibilityFilter,
        string? search,
        Guid? primaryAccountId,
        IReadOnlyCollection<Guid>? matchedPersonPartyIds,
        CancellationToken ct = default
    ) =>
        GetPagedMatchingPartyIdsAsync(
            page,
            pageSize,
            visibilityFilter,
            search,
            primaryAccountId,
            matchedPersonPartyIds,
            null,
            null,
            ct
        );

    public async Task<(
        IReadOnlyList<CrmContactPartyRef> Items,
        int TotalCount
    )> GetPagedMatchingPartyIdsAsync(
        int page,
        int pageSize,
        Expression<Func<CrmContactPartyRef, bool>>? visibilityFilter,
        string? search,
        Guid? primaryAccountId,
        IReadOnlyCollection<Guid>? matchedPersonPartyIds,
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

        var query = AsNoTracking().Where(new NotDeletedSpec<CrmContactPartyRef>());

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
            var partyIds = matchedPersonPartyIds is { Count: > 0 }
                ? matchedPersonPartyIds.ToList()
                : null;
            query = query.Where(x =>
                (partyIds != null && partyIds.Contains(x.PersonPartyId))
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

    public async Task<IReadOnlyDictionary<Guid, CrmContactPartyRef>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    )
    {
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, CrmContactPartyRef>();
        }

        var distinctIds = ids.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctIds.Count == 0)
        {
            return new Dictionary<Guid, CrmContactPartyRef>();
        }

        var result = new Dictionary<Guid, CrmContactPartyRef>(distinctIds.Count);
        foreach (var batch in distinctIds.Chunk(500))
        {
            var chunkRows = await _context
                .ContactPartyRefs.AsNoTracking()
                .Where(new NotDeletedSpec<CrmContactPartyRef>())
                .Where(x => batch.Contains(x.Id))
                .ToListAsync(ct);

            foreach (var row in chunkRows)
            {
                result.TryAdd(row.Id, row);
            }
        }

        return result;
    }

    public async Task<IReadOnlyDictionary<Guid, CrmContactPartyRef>> GetByPersonPartyIdsAsync(
        IReadOnlyCollection<Guid> personPartyIds,
        CancellationToken ct = default
    )
    {
        var distinctIds = personPartyIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctIds.Count == 0)
        {
            return new Dictionary<Guid, CrmContactPartyRef>();
        }

        var result = new Dictionary<Guid, CrmContactPartyRef>(distinctIds.Count);
        foreach (var batch in distinctIds.Chunk(500))
        {
            var rows = await _context
                .ContactPartyRefs.AsNoTracking()
                .Where(new NotDeletedSpec<CrmContactPartyRef>())
                .Where(x => batch.Contains(x.PersonPartyId))
                .ToListAsync(ct);

            foreach (var row in rows)
            {
                result.TryAdd(row.PersonPartyId, row);
            }
        }

        return result;
    }

    public async Task<IReadOnlyDictionary<Guid, int>> CountByAccountIdsAsync(
        IReadOnlyCollection<Guid> accountIds,
        Expression<Func<CrmContactPartyRef, bool>>? visibilityFilter = null,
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
                .ContactPartyRefs.AsNoTracking()
                .Where(new NotDeletedSpec<CrmContactPartyRef>())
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
