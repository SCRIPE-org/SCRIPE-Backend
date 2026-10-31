using System.Linq.Expressions;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of ICrmAccountPartyRefRepository.
/// </summary>
public class CrmAccountPartyRefRepository : Repository<CrmAccountPartyRef, Guid>, ICrmAccountPartyRefRepository
{
    private readonly CRMDbContext _context;

    public CrmAccountPartyRefRepository(CRMDbContext context)
        : base(context)
    {
        _context = context;
    }

    public async Task<CrmAccountPartyRef?> GetByPartyIdAsync(Guid partyId, CancellationToken ct = default)
    {
        return await _context.AccountPartyRefs
            .Where(new NotDeletedSpec<CrmAccountPartyRef>())
            .FirstOrDefaultAsync(x => x.PartyId == partyId, ct);
    }

    public async Task<CrmAccountPartyRef?> GetByIdWithTrackingAsync(Guid id, CancellationToken ct = default)
    {
        return await _context.AccountPartyRefs
            .Where(new NotDeletedSpec<CrmAccountPartyRef>())
            .FirstOrDefaultAsync(x => x.Id == id, ct);
    }

    public async Task<(IReadOnlyList<CrmAccountPartyRef> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmAccountPartyRef, bool>>? visibilityFilter = null,
        CancellationToken ct = default)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 1;
        if (pageSize > 100) pageSize = 100;

        var query = AsNoTracking()
            .Where(new NotDeletedSpec<CrmAccountPartyRef>());

        if (visibilityFilter != null)
        {
            query = query.Where(visibilityFilter);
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
