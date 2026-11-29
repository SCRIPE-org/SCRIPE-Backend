using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public class LeaveRequestRepository : Repository<LeaveRequest, Guid>, ILeaveRequestRepository
{
    public LeaveRequestRepository(HrmsDbContext context) : base(context) { }

    public override Task<LeaveRequest?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return Context.Set<LeaveRequest>()
            .Where(new NotDeletedSpec<LeaveRequest>())
            .FirstOrDefaultAsync(x => x.Id == id, ct);
    }

    public async Task<(IReadOnlyList<LeaveRequest> Items, int TotalCount)> GetPagedAsync(
        Guid? tenantId,
        Guid? staffMemberId,
        Guid? branchId,
        Guid? leaveTypeId,
        LeaveRequestStatus? status,
        DateOnly? fromDate,
        DateOnly? toDate,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 1;
        if (pageSize > 100) pageSize = 100;

        var query = AsNoTracking()
            .Where(new NotDeletedSpec<LeaveRequest>());

        if (tenantId.HasValue)
        {
            query = query.Where(x => x.TenantId == tenantId.Value);
        }

        if (staffMemberId.HasValue)
        {
            query = query.Where(x => x.StaffMemberId == staffMemberId.Value);
        }

        if (leaveTypeId.HasValue)
        {
            query = query.Where(x => x.LeaveTypeId == leaveTypeId.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(x => x.Status == status.Value);
        }

        if (fromDate.HasValue)
        {
            query = query.Where(x => x.EndDate >= fromDate.Value);
        }

        if (toDate.HasValue)
        {
            query = query.Where(x => x.StartDate <= toDate.Value);
        }

        if (branchId.HasValue)
        {
            var branchStaffIds = Context.Set<StaffMember>()
                .Where(new NotDeletedSpec<StaffMember>())
                .Where(s => s.HomeBranchId == branchId.Value)
                .Select(s => s.Id);

            query = query.Where(x => branchStaffIds.Contains(x.StaffMemberId));
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<bool> HasOverlappingRequestAsync(
        Guid tenantId,
        Guid staffMemberId,
        DateOnly startDate,
        DateOnly endDate,
        Guid? excludeRequestId = null,
        CancellationToken ct = default)
    {
        var query = AsNoTracking()
            .Where(new NotDeletedSpec<LeaveRequest>())
            .Where(x => x.TenantId == tenantId && x.StaffMemberId == staffMemberId)
            .Where(x => x.Status == LeaveRequestStatus.Pending || x.Status == LeaveRequestStatus.Approved)
            .Where(x => x.StartDate <= endDate && x.EndDate >= startDate);

        if (excludeRequestId.HasValue)
        {
            query = query.Where(x => x.Id != excludeRequestId.Value);
        }

        return await query.AnyAsync(ct);
    }

    public async Task<IReadOnlyList<LeaveRequest>> GetApprovedLeavesInRangeAsync(
        Guid tenantId,
        Guid staffMemberId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Where(new NotDeletedSpec<LeaveRequest>())
            .Where(x => x.TenantId == tenantId && x.StaffMemberId == staffMemberId)
            .Where(x => x.Status == LeaveRequestStatus.Approved)
            .Where(x => x.StartDate <= endDate && x.EndDate >= startDate)
            .OrderBy(x => x.StartDate)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<LeaveRequest>> GetUpcomingApprovedLeavesAsync(
        Guid tenantId,
        DateOnly fromDate,
        DateOnly toDate,
        Guid? branchId = null,
        Guid? departmentId = null,
        CancellationToken ct = default)
    {
        var query = AsNoTracking()
            .Where(new NotDeletedSpec<LeaveRequest>())
            .Where(x => x.TenantId == tenantId)
            .Where(x => x.Status == LeaveRequestStatus.Approved)
            .Where(x => x.EndDate >= fromDate && x.StartDate <= toDate);

        if (branchId.HasValue || departmentId.HasValue)
        {
            var staffQuery = Context.Set<StaffMember>()
                .Where(new NotDeletedSpec<StaffMember>());

            if (branchId.HasValue)
            {
                staffQuery = staffQuery.Where(s => s.HomeBranchId == branchId.Value);
            }

            if (departmentId.HasValue)
            {
                staffQuery = staffQuery.Where(s => s.PrimaryDepartmentId == departmentId.Value);
            }

            var matchingStaffIds = staffQuery.Select(s => s.Id);
            query = query.Where(x => matchingStaffIds.Contains(x.StaffMemberId));
        }

        return await query.OrderBy(x => x.StartDate).ToListAsync(ct);
    }
}
