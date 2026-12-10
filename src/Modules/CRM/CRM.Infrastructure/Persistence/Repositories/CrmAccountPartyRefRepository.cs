using System.Linq.Expressions;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of ICrmAccountPartyRefRepository.
/// </summary>
public class CrmAccountPartyRefRepository
    : Repository<CrmAccountPartyRef, Guid>,
        ICrmAccountPartyRefRepository
{
    private readonly CRMDbContext _context;

    public CrmAccountPartyRefRepository(CRMDbContext context)
        : base(context)
    {
        _context = context;
    }

    public async Task<CrmAccountPartyRef?> GetByPartyIdAsync(
        Guid partyId,
        CancellationToken ct = default
    )
    {
        return await _context
            .AccountPartyRefs.AsNoTracking()
            .Where(new NotDeletedSpec<CrmAccountPartyRef>())
            .FirstOrDefaultAsync(x => x.PartyId == partyId, ct);
    }

    public async Task<CrmAccountPartyRef?> GetByIdWithTrackingAsync(
        Guid id,
        CancellationToken ct = default
    )
    {
        return await _context
            .AccountPartyRefs.Where(new NotDeletedSpec<CrmAccountPartyRef>())
            .FirstOrDefaultAsync(x => x.Id == id, ct);
    }

    public Task<(IReadOnlyList<CrmAccountPartyRef> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmAccountPartyRef, bool>>? visibilityFilter = null,
        string? search = null,
        string? tierCode = null,
        CancellationToken ct = default
    ) =>
        GetPagedMatchingPartyIdsAsync(
            page,
            pageSize,
            visibilityFilter,
            search,
            tierCode,
            null,
            null,
            null,
            ct
        );

    public Task<(IReadOnlyList<CrmAccountPartyRef> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmAccountPartyRef, bool>>? visibilityFilter,
        string? search,
        string? tierCode,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetPagedMatchingPartyIdsAsync(
            page,
            pageSize,
            visibilityFilter,
            search,
            tierCode,
            null,
            sortBy,
            sortDirection,
            ct
        );

    public Task<(
        IReadOnlyList<CrmAccountPartyRef> Items,
        int TotalCount
    )> GetPagedMatchingPartyIdsAsync(
        int page,
        int pageSize,
        Expression<Func<CrmAccountPartyRef, bool>>? visibilityFilter,
        string? search,
        string? tierCode,
        IReadOnlyCollection<Guid>? matchedPartyIds,
        CancellationToken ct = default
    ) =>
        GetPagedMatchingPartyIdsAsync(
            page,
            pageSize,
            visibilityFilter,
            search,
            tierCode,
            matchedPartyIds,
            null,
            null,
            ct
        );

    public Task<(
        IReadOnlyList<CrmAccountPartyRef> Items,
        int TotalCount
    )> GetPagedMatchingPartyIdsAsync(
        int page,
        int pageSize,
        Expression<Func<CrmAccountPartyRef, bool>>? visibilityFilter,
        string? search,
        string? tierCode,
        IReadOnlyCollection<Guid>? matchedPartyIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetPagedMatchingPartyIdsAsync(
            page,
            pageSize,
            visibilityFilter,
            search,
            tierCode,
            matchedPartyIds,
            sortBy,
            sortDirection,
            includeTierInSearch: true,
            includeNotesInSearch: true,
            includeCurrencyInSearch: true,
            ct
        );

    public async Task<(
        IReadOnlyList<CrmAccountPartyRef> Items,
        int TotalCount
    )> GetPagedMatchingPartyIdsAsync(
        int page,
        int pageSize,
        Expression<Func<CrmAccountPartyRef, bool>>? visibilityFilter,
        string? search,
        string? tierCode,
        IReadOnlyCollection<Guid>? matchedPartyIds,
        string? sortBy,
        string? sortDirection,
        bool includeTierInSearch,
        bool includeNotesInSearch,
        bool includeCurrencyInSearch,
        CancellationToken ct = default
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = AsNoTracking().Where(new NotDeletedSpec<CrmAccountPartyRef>());

        if (visibilityFilter != null)
        {
            query = query.Where(visibilityFilter);
        }

        if (!string.IsNullOrWhiteSpace(tierCode))
        {
            query = query.Where(x => x.CommercialTierCode == tierCode);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLowerInvariant();
            var partyIds = matchedPartyIds is { Count: > 0 } ? matchedPartyIds.ToList() : null;
            if (
                partyIds == null
                && !includeTierInSearch
                && !includeNotesInSearch
                && !includeCurrencyInSearch
            )
            {
                return (Array.Empty<CrmAccountPartyRef>(), 0);
            }

            query = query.Where(x =>
                (partyIds != null && partyIds.Contains(x.PartyId))
                || (
                    includeTierInSearch
                    && x.CommercialTierCode != null
                    && x.CommercialTierCode.ToLower().Contains(s)
                )
                || (
                    includeNotesInSearch
                    && x.CommercialNotes != null
                    && x.CommercialNotes.ToLower().Contains(s)
                )
                || (
                    includeCurrencyInSearch
                    && x.PreferredCurrencyCode != null
                    && x.PreferredCurrencyCode.ToLower().Contains(s)
                )
            );
        }

        var totalCount = await query.CountAsync(ct);

        var descending = CrmSortDirectionHelper.IsDescending(sortDirection);
        query = CrmSortDirectionHelper.NormalizeKey(sortBy) switch
        {
            "commercialtiercode" => descending
                ? query.OrderByDescending(x => x.CommercialTierCode).ThenBy(x => x.Id)
                : query.OrderBy(x => x.CommercialTierCode).ThenBy(x => x.Id),
            "preferredcurrencycode" => descending
                ? query.OrderByDescending(x => x.PreferredCurrencyCode).ThenBy(x => x.Id)
                : query.OrderBy(x => x.PreferredCurrencyCode).ThenBy(x => x.Id),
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

    public async Task<IReadOnlyDictionary<Guid, CrmAccountPartyRef>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    )
    {
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, CrmAccountPartyRef>();
        }

        var distinctIds = ids.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctIds.Count == 0)
        {
            return new Dictionary<Guid, CrmAccountPartyRef>();
        }

        var result = new Dictionary<Guid, CrmAccountPartyRef>(distinctIds.Count);
        foreach (var batch in distinctIds.Chunk(500))
        {
            var chunkRows = await _context
                .AccountPartyRefs.AsNoTracking()
                .Where(new NotDeletedSpec<CrmAccountPartyRef>())
                .Where(x => batch.Contains(x.Id))
                .ToListAsync(ct);

            foreach (var row in chunkRows)
            {
                result.TryAdd(row.Id, row);
            }
        }

        return result;
    }
}
