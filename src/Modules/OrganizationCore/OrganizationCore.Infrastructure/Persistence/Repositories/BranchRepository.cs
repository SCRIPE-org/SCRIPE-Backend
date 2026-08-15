using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;
using OrganizationCore.Domain.Specifications;
using OrganizationCore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace OrganizationCore.Infrastructure.Persistence.Repositories;

/// <summary>
/// Branch repository implementation
/// </summary>
public class BranchRepository : Repository<Branch, Guid>, IBranchRepository
{
    public BranchRepository(OrganizationCoreDbContext context)
    : base(context) { }

    public async Task<(IReadOnlyList<Branch> Items, int TotalCount)> GetPagedAsync(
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

        var query = AsNoTracking().Where(new NotDeletedSpec<Branch>());

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new BranchSearchSpec(search));
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
        .OrderByDescending(e => e.CreatedAt)
        .Skip((page - 1) * pageSize)
        .Take(pageSize)
        .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<bool> HasChildrenAsync(Guid branchId, CancellationToken ct = default)
    {
        var hasDepartments = await Context.Set<Department>()
            .AnyAsync(e => e.BranchId == branchId && !e.IsDeleted, ct);
        if (hasDepartments)
        {
            return true;
        }

        return await Context.Set<Site>()
            .AnyAsync(e => e.BranchId == branchId && !e.IsDeleted, ct);
    }
}