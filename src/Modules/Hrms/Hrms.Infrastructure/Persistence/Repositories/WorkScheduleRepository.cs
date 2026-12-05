using Core.Application.Common;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Hrms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public class WorkScheduleRepository : Repository<WorkSchedule, Guid>, IWorkScheduleRepository
{
    public WorkScheduleRepository(HrmsDbContext context)
        : base(context) { }

    public Task<(IReadOnlyList<WorkSchedule> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = null,
        CancellationToken ct = default
    ) =>
        GetPagedSortedAsync(
            page,
            pageSize,
            search,
            isActive,
            sortBy: null,
            sortDirection: null,
            ct
        );

    public async Task<(IReadOnlyList<WorkSchedule> Items, int TotalCount)> GetPagedSortedAsync(
        int page,
        int pageSize,
        string? search,
        bool? isActive,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    )
    {
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;
        if (pageSize > 100)
            pageSize = 100;

        var query = AsNoTracking().Include(s => s.Days).Where(new NotDeletedSpec<WorkSchedule>());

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

        var descending = SortCriteriaHelper.IsDescending(sortDirection);
        IOrderedQueryable<WorkSchedule> ordered = SortCriteriaHelper.NormalizeKey(sortBy) switch
        {
            "code" => descending
                ? query.OrderByDescending(w => w.Code)
                : query.OrderBy(w => w.Code),
            "name" => descending
                ? query.OrderByDescending(w => w.Name)
                : query.OrderBy(w => w.Name),
            "weeklyhours" => descending
                ? query.OrderByDescending(w => w.WeeklyHours)
                : query.OrderBy(w => w.WeeklyHours),
            "isactive" => descending
                ? query.OrderByDescending(w => w.IsActive)
                : query.OrderBy(w => w.IsActive),
            "createdat" => descending
                ? query.OrderByDescending(w => w.CreatedAt)
                : query.OrderBy(w => w.CreatedAt),
            _ => query.OrderBy(w => w.Code),
        };

        var items = await ordered
            .ThenBy(w => w.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public Task<WorkSchedule?> GetByIdWithDaysAsync(Guid id, CancellationToken ct = default)
    {
        return Context
            .Set<WorkSchedule>()
            .Include(s => s.Days)
            .Where(s => s.Id == id && !s.IsDeleted)
            .FirstOrDefaultAsync(ct);
    }

    public Task<WorkSchedule?> GetByCodeAsync(
        string code,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        return Context
            .Set<WorkSchedule>()
            .Include(s => s.Days)
            .AsNoTracking()
            .Where(s =>
                s.TenantId == tenantId && s.Code.ToLower() == code.ToLower() && !s.IsDeleted
            )
            .FirstOrDefaultAsync(ct);
    }
}
