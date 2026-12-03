using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public class LeaveTypeRepository : Repository<LeaveType, Guid>, ILeaveTypeRepository
{
    public LeaveTypeRepository(HrmsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<LeaveType>> GetAllAsync(
        bool? isActiveOnly = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking().Where(new NotDeletedSpec<LeaveType>());

        if (isActiveOnly.HasValue && isActiveOnly.Value)
        {
            query = query.Where(x => x.IsActive);
        }

        return await query.OrderBy(x => x.Category).ThenBy(x => x.Code).ToListAsync(ct);
    }

    public Task<LeaveType?> GetByCodeAsync(string code, CancellationToken ct = default)
    {
        var cleanCode = code.Trim().ToUpper();
        return AsNoTracking()
            .Where(new NotDeletedSpec<LeaveType>())
            .FirstOrDefaultAsync(x => x.Code.ToUpper() == cleanCode, ct);
    }

    public Task<bool> ExistsByCodeAsync(
        string code,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        var cleanCode = code.Trim().ToUpper();
        var query = AsNoTracking()
            .Where(new NotDeletedSpec<LeaveType>())
            .Where(x => x.Code.ToUpper() == cleanCode);

        if (excludeId.HasValue)
        {
            query = query.Where(x => x.Id != excludeId.Value);
        }

        return query.AnyAsync(ct);
    }
}
