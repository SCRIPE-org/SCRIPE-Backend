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
            // Clamp paging before Skip/Take. The controller only caps the upper bound of
            // pageSize; an unclamped page<=0 (negative OFFSET) or pageSize<=0 (invalid Take)
            // is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 1;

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

    // No !IsDeleted filter: the DB unique index on (FacilityId, Code)
    // (FacilityResourceProfileConfiguration) has no filter either, so it applies to soft-deleted
    // rows too. The inherited AsNoTracking() helper hard-excludes soft-deleted rows, so it is
    // deliberately bypassed here in favor of the raw DbSet (still tenant-filtered via the model's
    // global query filter) — matching avoids a DbUpdateException on insert when a code collides
    // with a soft-deleted FacilityResourceProfile.
    public async Task<bool> CodeExistsAsync(
        Guid facilityId, string code, Guid? excludeId = null, CancellationToken ct = default) =>
        await DbSet.AsNoTracking().AnyAsync(
            e => e.FacilityId == facilityId && e.Code == code && (!excludeId.HasValue || e.Id != excludeId.Value),
            ct);
                  }