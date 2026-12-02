using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;
using PartyKernel.Domain.Specifications;
using PartyKernel.Infrastructure.Persistence;

namespace PartyKernel.Infrastructure.Persistence.Repositories;

/// <summary>
/// ContactPoint repository implementation
/// </summary>
public class ContactPointRepository : Repository<ContactPoint, Guid>, IContactPointRepository
{
    public ContactPointRepository(PartyKernelDbContext context)
        : base(context) { }

    public override Task<ContactPoint?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        DbSet
            .Where(contactPoint =>
                !contactPoint.IsDeleted && !contactPoint.PartyNavigation.IsDeleted
            )
            .FirstOrDefaultAsync(contactPoint => contactPoint.Id.Equals(id), ct);

    public Task<ContactPoint?> GetByIdReadOnlyAsync(Guid id, CancellationToken ct = default) =>
        AsNoTracking()
            .Where(contactPoint =>
                !contactPoint.IsDeleted && !contactPoint.PartyNavigation.IsDeleted
            )
            .FirstOrDefaultAsync(contactPoint => contactPoint.Id.Equals(id), ct);

    public Task<(IReadOnlyList<ContactPoint> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, null, ct);

    public async Task<(IReadOnlyList<ContactPoint> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        Guid? partyId,
        CancellationToken ct = default
    )
    {
        // Clamp paging before Skip/Take. The controller only caps the upper bound of
        // pageSize; an unclamped page<=0 (negative OFFSET) or pageSize<=0 (invalid Take)
        // is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;

        var query = AsNoTracking()
            .Where(contactPoint => !contactPoint.PartyNavigation.IsDeleted)
            .Where(new NotDeletedSpec<ContactPoint>());

        if (partyId.HasValue && partyId.Value != Guid.Empty)
        {
            query = query.Where(e => e.PartyId == partyId.Value);
        }

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new ContactPointSearchSpec(search));
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }
}
