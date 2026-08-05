using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;
using PartyKernel.Domain.Specifications;
using PartyKernel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace PartyKernel.Infrastructure.Persistence.Repositories;

/// <summary>
/// PartyOrganization repository implementation
/// </summary>
public class PartyOrganizationRepository : Repository<PartyOrganization, Guid>, IPartyOrganizationRepository
{
    public PartyOrganizationRepository(PartyKernelDbContext context)
    : base(context) { }

    public async Task<(IReadOnlyList<PartyOrganization> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search = null,
          CancellationToken ct = default)
    {
        // Clamp paging before Skip/Take. The controller only caps the upper bound of
        // pageSize; an unclamped page<=0 (negative OFFSET) or pageSize<=0 (invalid Take)
        // is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 1;

        var query = AsNoTracking().Where(new NotDeletedSpec<PartyOrganization>());

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new PartyOrganizationSearchSpec(search));
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
        .OrderByDescending(e => e.CreatedAt)
        .Skip((page - 1) * pageSize)
        .Take(pageSize)
        .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<bool> PartyIdExistsAsync(Guid partyId, Guid? excludeId = null, CancellationToken ct = default)
    {
        // NOTE: this intentionally does NOT filter out soft-deleted rows. The DB unique index
        // on PartyId (PartyOrganizationConfiguration.cs: HasIndex(e => e.PartyId).IsUnique(),
        // no filter) still contains soft-deleted rows, so excluding them here would let the
        // app-level check pass while SaveChanges then throws a unique-constraint violation
        // (unhandled 500). Counting soft-deleted rows keeps this check consistent with the DB
        // constraint and returns a clean Conflict. The PartyId frees up once the soft-delete
        // cleanup job purges the row.
        return await AsNoTracking()
            .AnyAsync(e => e.PartyId == partyId && (!excludeId.HasValue || e.Id != excludeId.Value), ct);
    }
}