using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public class PublicHolidayRepository : Repository<PublicHoliday, Guid>, IPublicHolidayRepository
{
    public PublicHolidayRepository(HrmsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<PublicHoliday>> GetByYearAsync(
        int year,
        Guid? branchId = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking()
            .Where(new NotDeletedSpec<PublicHoliday>())
            .Where(x => x.Year == year && x.IsActive);

        if (branchId.HasValue)
        {
            query = query.Where(x => x.BranchId == null || x.BranchId == branchId.Value);
        }

        return await query.OrderBy(x => x.Date).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<PublicHoliday>> GetByDateRangeAsync(
        DateOnly startDate,
        DateOnly endDate,
        Guid? branchId = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking()
            .Where(new NotDeletedSpec<PublicHoliday>())
            .Where(x => x.Date >= startDate && x.Date <= endDate && x.IsActive);

        if (branchId.HasValue)
        {
            query = query.Where(x => x.BranchId == null || x.BranchId == branchId.Value);
        }

        return await query.OrderBy(x => x.Date).ToListAsync(ct);
    }

    public Task<bool> ExistsOnDateAsync(
        DateOnly date,
        Guid? branchId = null,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking()
            .Where(new NotDeletedSpec<PublicHoliday>())
            .Where(x => x.Date == date && x.BranchId == branchId);

        if (excludeId.HasValue)
        {
            query = query.Where(x => x.Id != excludeId.Value);
        }

        return query.AnyAsync(ct);
    }
}
