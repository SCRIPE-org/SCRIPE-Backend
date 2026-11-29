using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public class LeaveBalanceRepository : Repository<LeaveBalance, Guid>, ILeaveBalanceRepository
{
    public LeaveBalanceRepository(HrmsDbContext context) : base(context) { }

    public Task<LeaveBalance?> GetByStaffAndYearAsync(Guid staffMemberId, int year, CancellationToken ct = default)
    {
        return Context.Set<LeaveBalance>()
            .Where(new NotDeletedSpec<LeaveBalance>())
            .FirstOrDefaultAsync(x => x.StaffMemberId == staffMemberId && x.LeaveYear == year, ct);
    }

    public async Task<(IReadOnlyList<LeaveBalance> Items, int TotalCount)> GetPagedAsync(
        int year,
        Guid? branchId = null,
        Guid? departmentId = null,
        string? search = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 1;
        if (pageSize > 100) pageSize = 100;

        var query = AsNoTracking()
            .Where(new NotDeletedSpec<LeaveBalance>())
            .Where(x => x.LeaveYear == year);

        // Filter by branch or department through StaffMember join
        if (branchId.HasValue || departmentId.HasValue || !string.IsNullOrWhiteSpace(search))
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

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                staffQuery = staffQuery.Where(st =>
                    st.EmployeeCode.ToLower().Contains(s) ||
                    st.FirstName.ToLower().Contains(s) ||
                    st.LastName.ToLower().Contains(s));
            }

            var matchingStaffIds = staffQuery.Select(s => s.Id);
            query = query.Where(b => matchingStaffIds.Contains(b.StaffMemberId));
        }

        var totalCount = await query.CountAsync(ct);
        var offset = ((long)page - 1) * pageSize;
        if (offset >= totalCount)
        {
            return (Array.Empty<LeaveBalance>(), totalCount);
        }

        var items = await query
            .OrderByDescending(b => b.CreatedAt)
            .Skip((int)offset)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<IReadOnlyList<LeaveBalance>> GetAllForYearAsync(
        int year,
        Guid? branchId = null,
        Guid? departmentId = null,
        CancellationToken ct = default)
    {
        var query = AsNoTracking()
            .Where(new NotDeletedSpec<LeaveBalance>())
            .Where(x => x.LeaveYear == year);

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
            query = query.Where(b => matchingStaffIds.Contains(b.StaffMemberId));
        }

        return await query.OrderBy(b => b.StaffMemberId).ToListAsync(ct);
    }
}
