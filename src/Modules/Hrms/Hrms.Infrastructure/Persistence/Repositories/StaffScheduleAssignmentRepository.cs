using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public class StaffScheduleAssignmentRepository
    : Repository<StaffScheduleAssignment, Guid>,
        IStaffScheduleAssignmentRepository
{
    public StaffScheduleAssignmentRepository(HrmsDbContext context)
        : base(context) { }

    public Task<List<StaffScheduleAssignment>> GetByStaffMemberIdAsync(
        Guid staffMemberId,
        CancellationToken ct = default
    )
    {
        return AsNoTracking()
            .Include(a => a.WorkSchedule)
                .ThenInclude(w => w.Days)
            .Where(new NotDeletedSpec<StaffScheduleAssignment>())
            .Where(a => a.StaffMemberId == staffMemberId)
            .OrderByDescending(a => a.EffectiveStartDate)
            .ToListAsync(ct);
    }

    public Task<StaffScheduleAssignment?> GetPrimaryForDateAsync(
        Guid staffMemberId,
        DateOnly date,
        CancellationToken ct = default
    )
    {
        return AsNoTracking()
            .Include(a => a.WorkSchedule)
                .ThenInclude(w => w.Days)
            .Where(new NotDeletedSpec<StaffScheduleAssignment>())
            .Where(a =>
                a.StaffMemberId == staffMemberId
                && a.IsActive
                && a.IsPrimary
                && a.EffectiveStartDate <= date
                && (a.EffectiveEndDate == null || a.EffectiveEndDate >= date)
            )
            .OrderByDescending(a => a.EffectiveStartDate)
            .FirstOrDefaultAsync(ct);
    }
}
