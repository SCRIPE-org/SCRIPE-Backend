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

    public async Task<(IReadOnlyList<CrmAccountPartyRef> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmAccountPartyRef, bool>>? visibilityFilter = null,
        string? search = null,
        string? tierCode = null,
        CancellationToken ct = default
    )
    {
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;
        if (pageSize > 100)
            pageSize = 100;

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
            var s = search.Trim();
            query = query.Where(x =>
                (x.CommercialTierCode != null && x.CommercialTierCode.Contains(s))
                || (x.CommercialNotes != null && x.CommercialNotes.Contains(s))
                || (x.PreferredCurrencyCode != null && x.PreferredCurrencyCode.Contains(s))
            );
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }
}
