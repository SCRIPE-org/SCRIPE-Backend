using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Compliance.Domain.Interfaces;
using Compliance.Domain.Specifications;
using Compliance.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Compliance.Infrastructure.Persistence.Repositories;

using Entity = Compliance.Domain.Entities.Compliances;

/// <summary>
      /// Compliances repository implementation
      /// </summary>
public class CompliancesRepository : Repository<Entity, Guid>, ICompliancesRepository
      {
      public CompliancesRepository(ComplianceDbContext context)
      : base(context) { }

      public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
            int page,
            int pageSize,
            string? search = null,
            CancellationToken ct = default)
            {
            var query = AsNoTracking().Where(new NotDeletedSpec<Entity>());

                  if (!string.IsNullOrEmpty(search))
                  {
                  query = query.Where(new CompliancesSearchSpec(search));
                  }

                  var totalCount = await query.CountAsync(ct);

                  var items = await query
                  .OrderByDescending(e => e.CreatedAt)
                  .Skip((page - 1) * pageSize)
                  .Take(pageSize)
                  .ToListAsync(ct);

                  return (items, totalCount);
                  }

                  public async Task<bool> NameExistsAsync(
                        string name,
                        Guid? excludeId = null,
                        CancellationToken ct = default)
                        {
                        return await AsNoTracking()
                        .AnyAsync(
                        e => e.Name == name && (!excludeId.HasValue || e.Id != excludeId.Value),
                        ct
                        );
                        }
                        }