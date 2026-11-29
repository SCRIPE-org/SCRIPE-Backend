using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Hrms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public class JobGradeRepository : Repository<JobGrade, Guid>, IJobGradeRepository
{
    public JobGradeRepository(HrmsDbContext context) : base(context) { }

    public async Task<(IReadOnlyList<JobGrade> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = null,
        CancellationToken ct = default)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 1;
        if (pageSize > 100) pageSize = 100;

        var query = AsNoTracking().Where(new NotDeletedSpec<JobGrade>());

        if (isActive.HasValue)
        {
            query = query.Where(g => g.IsActive == isActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(g => g.Code.ToLower().Contains(s) || g.Label.ToLower().Contains(s));
        }

        var totalCount = await query.CountAsync(ct);
        var offset = ((long)page - 1) * pageSize;
        if (offset >= totalCount)
        {
            return (Array.Empty<JobGrade>(), totalCount);
        }

        var items = await query
            .OrderBy(g => g.SortOrder)
            .ThenBy(g => g.Code)
            .Skip((int)offset)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public Task<JobGrade?> GetByCodeAsync(string code, Guid? tenantId, CancellationToken ct = default)
    {
        return Context.Set<JobGrade>()
            .AsNoTracking()
            .Where(g => g.TenantId == tenantId && g.Code.ToLower() == code.ToLower() && !g.IsDeleted)
            .FirstOrDefaultAsync(ct);
    }
}
