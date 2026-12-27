using System.Linq.Expressions;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of ICrmAccountContactRefRepository.
/// </summary>
public class CrmAccountContactRefRepository
    : Repository<CrmAccountContactRef, Guid>,
        ICrmAccountContactRefRepository
{
    private readonly CRMDbContext _context;

    public CrmAccountContactRefRepository(CRMDbContext context)
        : base(context)
    {
        _context = context;
    }

    public async Task<CrmAccountContactRef?> GetByContactIdAsync(
        Guid canonicalContactId,
        CancellationToken ct = default
    )
    {
        return await _context
            .AccountContactRefs.AsNoTracking()
            .Where(new NotDeletedSpec<CrmAccountContactRef>())
            .FirstOrDefaultAsync(x => x.CanonicalContactId == canonicalContactId, ct);
    }

    public async Task<CrmAccountContactRef?> GetByIdWithTrackingAsync(
        Guid id,
        CancellationToken ct = default
    )
    {
        return await _context
            .AccountContactRefs.Where(new NotDeletedSpec<CrmAccountContactRef>())
            .FirstOrDefaultAsync(x => x.Id == id, ct);
    }

    public Task<(IReadOnlyList<CrmAccountContactRef> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmAccountContactRef, bool>>? visibilityFilter = null,
        string? search = null,
        string? tierCode = null,
        CancellationToken ct = default
    ) =>
        GetPagedMatchingContactIdsAsync(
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

    public Task<(IReadOnlyList<CrmAccountContactRef> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmAccountContactRef, bool>>? visibilityFilter,
        string? search,
        string? tierCode,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetPagedMatchingContactIdsAsync(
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
        IReadOnlyList<CrmAccountContactRef> Items,
        int TotalCount
    )> GetPagedMatchingContactIdsAsync(
        int page,
        int pageSize,
        Expression<Func<CrmAccountContactRef, bool>>? visibilityFilter,
        string? search,
        string? tierCode,
        IReadOnlyCollection<Guid>? matchedContactIds,
        CancellationToken ct = default
    ) =>
        GetPagedMatchingContactIdsAsync(
            page,
            pageSize,
            visibilityFilter,
            search,
            tierCode,
            matchedContactIds,
            null,
            null,
            ct
        );

    public Task<(
        IReadOnlyList<CrmAccountContactRef> Items,
        int TotalCount
    )> GetPagedMatchingContactIdsAsync(
        int page,
        int pageSize,
        Expression<Func<CrmAccountContactRef, bool>>? visibilityFilter,
        string? search,
        string? tierCode,
        IReadOnlyCollection<Guid>? matchedContactIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetPagedMatchingContactIdsAsync(
            page,
            pageSize,
            visibilityFilter,
            search,
            tierCode,
            matchedContactIds,
            sortBy,
            sortDirection,
            includeTierInSearch: true,
            includeNotesInSearch: true,
            includeCurrencyInSearch: true,
            ct
        );

    public async Task<(
        IReadOnlyList<CrmAccountContactRef> Items,
        int TotalCount
    )> GetPagedMatchingContactIdsAsync(
        int page,
        int pageSize,
        Expression<Func<CrmAccountContactRef, bool>>? visibilityFilter,
        string? search,
        string? tierCode,
        IReadOnlyCollection<Guid>? matchedContactIds,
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

        var query = AsNoTracking().Where(new NotDeletedSpec<CrmAccountContactRef>());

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
            var canonicalContactIds = matchedContactIds is { Count: > 0 } ? matchedContactIds.ToList() : null;
            if (
                canonicalContactIds == null
                && !includeTierInSearch
                && !includeNotesInSearch
                && !includeCurrencyInSearch
            )
            {
                return (Array.Empty<CrmAccountContactRef>(), 0);
            }

            query = query.Where(x =>
                (canonicalContactIds != null && canonicalContactIds.Contains(x.CanonicalContactId))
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

    public async Task<IReadOnlyDictionary<Guid, CrmAccountContactRef>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    )
    {
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, CrmAccountContactRef>();
        }

        var distinctIds = ids.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctIds.Count == 0)
        {
            return new Dictionary<Guid, CrmAccountContactRef>();
        }

        var result = new Dictionary<Guid, CrmAccountContactRef>(distinctIds.Count);
        foreach (var batch in distinctIds.Chunk(500))
        {
            var chunkRows = await _context
                .AccountContactRefs.AsNoTracking()
                .Where(new NotDeletedSpec<CrmAccountContactRef>())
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
