using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;
using OrganizationCore.Domain.Specifications;
using OrganizationCore.Infrastructure.Persistence;

namespace OrganizationCore.Infrastructure.Persistence.Repositories;

/// <summary>
/// LegalEntity repository implementation
/// </summary>
public class LegalEntityRepository : Repository<LegalEntity, Guid>, ILegalEntityRepository
{
    public LegalEntityRepository(OrganizationCoreDbContext context)
        : base(context) { }

    public async Task<(IReadOnlyList<LegalEntity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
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

        var query = AsNoTracking().Where(new NotDeletedSpec<LegalEntity>());

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new LegalEntitySearchSpec(search));
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<bool> HasChildrenAsync(Guid legalEntityId, CancellationToken ct = default)
    {
        return await Context
            .Set<BusinessUnit>()
            .AnyAsync(e => e.LegalEntityId == legalEntityId && !e.IsDeleted, ct);
    }
}
