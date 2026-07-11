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
                  }