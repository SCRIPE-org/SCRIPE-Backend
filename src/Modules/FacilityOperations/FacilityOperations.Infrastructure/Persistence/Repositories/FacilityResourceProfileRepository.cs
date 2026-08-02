using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using FacilityOperations.Domain.Entities;
using FacilityOperations.Domain.Interfaces;
using FacilityOperations.Domain.Specifications;
using FacilityOperations.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FacilityOperations.Infrastructure.Persistence.Repositories;

/// <summary>
      /// FacilityResourceProfile repository implementation
      /// </summary>
public class FacilityResourceProfileRepository : Repository<FacilityResourceProfile, Guid>, IFacilityResourceProfileRepository
      {
      public FacilityResourceProfileRepository(FacilityOperationsDbContext context)
      : base(context) { }

      public async Task<(IReadOnlyList<FacilityResourceProfile> Items, int TotalCount)> GetPagedAsync(
            int page,
            int pageSize,
            string? search = null,
            CancellationToken ct = default)
            {
            var query = AsNoTracking().Where(new NotDeletedSpec<FacilityResourceProfile>());

                  if (!string.IsNullOrEmpty(search))
                  {
                  query = query.Where(new FacilityResourceProfileSearchSpec(search));
                  }

                  var totalCount = await query.CountAsync(ct);

                  var items = await query
                  .OrderByDescending(e => e.CreatedAt)
                  .Skip((page - 1) * pageSize)
                  .Take(pageSize)
                  .ToListAsync(ct);

                  return (items, totalCount);
                  }

    public async Task<bool> CodeExistsAsync(
        Guid facilityId, string code, Guid? excludeId = null, CancellationToken ct = default) =>
        await AsNoTracking().AnyAsync(
            e => e.FacilityId == facilityId && e.Code == code && (!excludeId.HasValue || e.Id != excludeId.Value),
            ct);
                  }