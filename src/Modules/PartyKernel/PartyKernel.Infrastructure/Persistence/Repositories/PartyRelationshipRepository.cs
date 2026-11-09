using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;
using PartyKernel.Domain.Specifications;
using PartyKernel.Infrastructure.Persistence;

namespace PartyKernel.Infrastructure.Persistence.Repositories;

/// <summary>
/// PartyRelationship repository implementation
/// </summary>
public class PartyRelationshipRepository
    : Repository<PartyRelationship, Guid>,
        IPartyRelationshipRepository
{
    /// <summary>
    /// Creates a repository for tenant-scoped Party relationship persistence.
    /// </summary>
    /// <param name="context">The scoped PartyKernel persistence context.</param>
    public PartyRelationshipRepository(PartyKernelDbContext context)
        : base(context) { }

    /// <summary>
    /// Finds a relationship only while the relationship and both endpoint Parties remain visible.
    /// </summary>
    /// <param name="id">The relationship identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The visible relationship, or null when absent or either Party is deleted.</returns>
    public override Task<PartyRelationship?> GetByIdAsync(
        Guid id,
        CancellationToken ct = default
    ) =>
        DbSet
            .Where(relationship =>
                !relationship.IsDeleted
                && !relationship.SourcePartyNavigation.IsDeleted
                && !relationship.TargetPartyNavigation.IsDeleted
            )
            .FirstOrDefaultAsync(relationship => relationship.Id == id, ct);

    public Task<(IReadOnlyList<PartyRelationship> Items, int TotalCount)> GetPagedAsync(
        Guid tenantId,
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    ) => GetPagedAsync(tenantId, page, pageSize, search, null, ct);

    public async Task<(IReadOnlyList<PartyRelationship> Items, int TotalCount)> GetPagedAsync(
        Guid tenantId,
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
            .Where(new NotDeletedSpec<PartyRelationship>())
            .Where(relationship => relationship.TenantId == tenantId)
            .Where(relationship =>
                !relationship.SourcePartyNavigation.IsDeleted
                && !relationship.TargetPartyNavigation.IsDeleted
            );

        if (partyId.HasValue && partyId.Value != Guid.Empty)
        {
            query = query.Where(r =>
                r.SourcePartyId == partyId.Value || r.TargetPartyId == partyId.Value
            );
        }

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new PartyRelationshipSearchSpec(search));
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
