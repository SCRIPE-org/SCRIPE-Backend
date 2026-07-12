using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Hrms.Domain.Specifications;
using Hrms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

/// <summary>
      /// StaffMember repository implementation
      /// </summary>
public class StaffMemberRepository : Repository<StaffMember, Guid>, IStaffMemberRepository
      {
      public StaffMemberRepository(HrmsDbContext context)
      : base(context) { }

      public async Task<(IReadOnlyList<StaffMember> Items, int TotalCount)> GetPagedAsync(
            int page,
            int pageSize,
            string? search = null,
            CancellationToken ct = default)
            {
            var query = AsNoTracking().Where(new NotDeletedSpec<StaffMember>());

                  if (!string.IsNullOrEmpty(search))
                  {
                  query = query.Where(new StaffMemberSearchSpec(search));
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