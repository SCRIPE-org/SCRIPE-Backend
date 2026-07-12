using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Hrms.Domain.Specifications;
using Hrms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

/// <summary>
      /// StaffAvailability repository implementation
      /// </summary>
public class StaffAvailabilityRepository : Repository<StaffAvailability, Guid>, IStaffAvailabilityRepository
      {
      public StaffAvailabilityRepository(HrmsDbContext context)
      : base(context) { }

      public async Task<(IReadOnlyList<StaffAvailability> Items, int TotalCount)> GetPagedAsync(
            int page,
            int pageSize,
            string? search = null,
            CancellationToken ct = default)
            {
            var query = AsNoTracking().Where(new NotDeletedSpec<StaffAvailability>());

                  if (!string.IsNullOrEmpty(search))
                  {
                  query = query.Where(new StaffAvailabilitySearchSpec(search));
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