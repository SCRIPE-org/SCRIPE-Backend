using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Hrms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public class WorkScheduleRepository : Repository<WorkSchedule, Guid>, IWorkScheduleRepository
{
    public WorkScheduleRepository(HrmsDbContext context) : base(context) { }

    public async Task<(IReadOnlyList<WorkSchedule> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = null,
        CancellationToken ct = default)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 1;
        if (pageSize > 100) pageSize = 100;

        var query = AsNoTracking()
            .Include(s => s.Days)
            .Where(new NotDeletedSpec<WorkSchedule>());

        if (isActive.HasValue)
        {
            query = query.Where(s => s.IsActive == isActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(w => w.Code.ToLower().Contains(s) || w.Name.ToLower().Contains(s));
        }

        var totalCount = await query.CountAsync(ct);
        var offset = ((long)page - 1) * pageSize;
        if (offset >= totalCount)
        {
            return (Array.Empty<WorkSchedule>(), totalCount);
        }

        var items = await query
            .OrderBy(w => w.Code)
            .Skip((int)offset)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public Task<WorkSchedule?> GetByIdWithDaysAsync(Guid id, CancellationToken ct = default)
    {
        return Context.Set<WorkSchedule>()
            .Include(s => s.Days)
            .Where(s => s.Id == id && !s.IsDeleted)
            .FirstOrDefaultAsync(ct);
    }

    public Task<WorkSchedule?> GetByCodeAsync(string code, Guid? tenantId, CancellationToken ct = default)
    {
        return Context.Set<WorkSchedule>()
            .Include(s => s.Days)
            .AsNoTracking()
            .Where(s => s.TenantId == tenantId && s.Code.ToLower() == code.ToLower() && !s.IsDeleted)
            .FirstOrDefaultAsync(ct);
    }
}
