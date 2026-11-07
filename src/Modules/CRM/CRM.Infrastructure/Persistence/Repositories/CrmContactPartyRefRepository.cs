using CRM.Infrastructure.Persistence;
using System.Linq.Expressions;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;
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

    public async Task<(IReadOnlyList<CrmContactPartyRef> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Expression<Func<CrmContactPartyRef, bool>>? visibilityFilter = null,
        string? search = null,
        Guid? primaryAccountId = null,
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
            var s = search.Trim();
            query = query.Where(x =>
                (x.JobTitleSnapshot != null && x.JobTitleSnapshot.Contains(s))
                || (x.DepartmentName != null && x.DepartmentName.Contains(s))
                || (x.CommercialNotes != null && x.CommercialNotes.Contains(s))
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
