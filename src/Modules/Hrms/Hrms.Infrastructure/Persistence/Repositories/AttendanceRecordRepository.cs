using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public class AttendanceRecordRepository : Repository<AttendanceRecord, Guid>, IAttendanceRecordRepository
{
    public AttendanceRecordRepository(HrmsDbContext context) : base(context) { }

    public Task<AttendanceRecord?> GetByStaffMemberAndDateAsync(
        Guid staffMemberId,
        DateOnly date,
        CancellationToken ct = default)
    {
        return Context.Set<AttendanceRecord>()
            .Include(r => r.StaffMember)
            .Include(r => r.WorkSchedule)
            .Include(r => r.ShiftTemplate)
            .Where(r => r.StaffMemberId == staffMemberId
                     && r.Date == date
                     && !r.IsDeleted)
            .FirstOrDefaultAsync(ct);
    }

    public Task<AttendanceRecord?> GetByIdWithDetailsAsync(
        Guid id,
        CancellationToken ct = default)
    {
        return Context.Set<AttendanceRecord>()
            .Include(r => r.StaffMember)
            .Include(r => r.WorkSchedule)
            .Include(r => r.ShiftTemplate)
            .Include(r => r.Corrections.OrderByDescending(c => c.CreatedAt))
            .Where(r => r.Id == id && !r.IsDeleted)
            .FirstOrDefaultAsync(ct);
    }

    public Task<List<AttendanceRecord>> GetByDateRangeAsync(
        DateOnly startDate,
        DateOnly endDate,
        Guid? branchId = null,
        Guid? staffMemberId = null,
        CancellationToken ct = default)
    {
        var query = AsNoTracking()
            .Include(r => r.StaffMember)
            .Include(r => r.WorkSchedule)
            .Include(r => r.ShiftTemplate)
            .Where(new NotDeletedSpec<AttendanceRecord>())
            .Where(r => r.Date >= startDate && r.Date <= endDate);

        if (branchId.HasValue)
        {
            query = query.Where(r => r.StaffMember.HomeBranchId == branchId.Value);
        }

        if (staffMemberId.HasValue)
        {
            query = query.Where(r => r.StaffMemberId == staffMemberId.Value);
        }

        return query
            .OrderBy(r => r.Date)
            .ThenBy(r => r.StaffMember.FirstName)
            .ToListAsync(ct);
    }

    public Task<List<AttendanceRecord>> GetByStaffMemberAndDateRangeAsync(
        Guid staffMemberId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken ct = default)
    {
        return AsNoTracking()
            .Include(r => r.WorkSchedule)
            .Include(r => r.ShiftTemplate)
            .Where(new NotDeletedSpec<AttendanceRecord>())
            .Where(r => r.StaffMemberId == staffMemberId
                     && r.Date >= startDate
                     && r.Date <= endDate)
            .OrderBy(r => r.Date)
            .ToListAsync(ct);
    }
}
