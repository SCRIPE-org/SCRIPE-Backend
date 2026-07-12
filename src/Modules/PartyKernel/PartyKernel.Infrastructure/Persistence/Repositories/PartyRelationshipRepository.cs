using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;
using PartyKernel.Domain.Specifications;
using PartyKernel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace PartyKernel.Infrastructure.Persistence.Repositories;

/// <summary>
      /// PartyRelationship repository implementation
      /// </summary>
public class PartyRelationshipRepository : Repository<PartyRelationship, Guid>, IPartyRelationshipRepository
      {
      public PartyRelationshipRepository(PartyKernelDbContext context)
      : base(context) { }

      public async Task<(IReadOnlyList<PartyRelationship> Items, int TotalCount)> GetPagedAsync(
            int page,
            int pageSize,
            string? search = null,
            CancellationToken ct = default)
            {
            var query = AsNoTracking().Where(new NotDeletedSpec<PartyRelationship>());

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