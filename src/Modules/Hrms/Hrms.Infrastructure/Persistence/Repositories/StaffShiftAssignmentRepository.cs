using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public class StaffShiftAssignmentRepository : Repository<StaffShiftAssignment, Guid>, IStaffShiftAssignmentRepository
{
    public StaffShiftAssignmentRepository(HrmsDbContext context) : base(context) { }

    public Task<List<StaffShiftAssignment>> GetByStaffMemberAndDateRangeAsync(
        Guid staffMemberId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken ct = default)
    {
        return AsNoTracking()
            .Include(a => a.ShiftTemplate)
            .Where(new NotDeletedSpec<StaffShiftAssignment>())
            .Where(a => a.StaffMemberId == staffMemberId
                     && a.Date >= startDate
                     && a.Date <= endDate)
            .OrderBy(a => a.Date)
            .ToListAsync(ct);
    }

    public Task<StaffShiftAssignment?> GetByStaffMemberAndDateAsync(
        Guid staffMemberId,
        DateOnly date,
        CancellationToken ct = default)
    {
        return Context.Set<StaffShiftAssignment>()
            .Include(a => a.ShiftTemplate)
            .Where(a => a.StaffMemberId == staffMemberId
                     && a.Date == date
                     && !a.IsDeleted)
            .FirstOrDefaultAsync(ct);
    }
}
