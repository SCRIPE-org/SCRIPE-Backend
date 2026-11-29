using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;
using PartyKernel.Domain.Specifications;
using PartyKernel.Infrastructure.Persistence;

namespace PartyKernel.Infrastructure.Persistence.Repositories;

/// <summary>
/// PartyRole repository implementation
/// </summary>
public class PartyRoleRepository : Repository<PartyRole, Guid>, IPartyRoleRepository
{
    /// <summary>
    /// Creates a repository for tenant-scoped Party role persistence.
    /// </summary>
    /// <param name="context">The scoped PartyKernel persistence context.</param>
    public PartyRoleRepository(PartyKernelDbContext context)
        : base(context) { }

    /// <summary>
    /// Finds a role only while both the role and its owning Party remain visible.
    /// </summary>
    /// <param name="id">The role identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The visible role, or null when it is absent or its Party is deleted.</returns>
    public override Task<PartyRole?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        DbSet
            .Where(role => !role.IsDeleted && !role.PartyNavigation.IsDeleted)
            .FirstOrDefaultAsync(role => role.Id == id, ct);

    public Task<(IReadOnlyList<PartyRole> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, null, ct);

    public async Task<(IReadOnlyList<PartyRole> Items, int TotalCount)> GetPagedAsync(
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
            .Where(new NotDeletedSpec<PartyRole>())
            .Where(role => !role.PartyNavigation.IsDeleted);

        if (partyId.HasValue && partyId.Value != Guid.Empty)
        {
            query = query.Where(e => e.PartyId == partyId.Value);
        }

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new PartyRoleSearchSpec(search));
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
