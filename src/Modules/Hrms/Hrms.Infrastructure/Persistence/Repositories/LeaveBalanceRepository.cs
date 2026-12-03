using Core.Application.Common;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public class LeaveBalanceRepository : Repository<LeaveBalance, Guid>, ILeaveBalanceRepository
{
    public LeaveBalanceRepository(HrmsDbContext context)
        : base(context) { }

    public Task<LeaveBalance?> GetByStaffAndYearAsync(
        Guid staffMemberId,
        int year,
        CancellationToken ct = default
    )
    {
        return Context
            .Set<LeaveBalance>()
            .Where(new NotDeletedSpec<LeaveBalance>())
            .FirstOrDefaultAsync(x => x.StaffMemberId == staffMemberId && x.LeaveYear == year, ct);
    }

    public async Task<IReadOnlyList<Guid>?> GetDistinctBranchIdsAsync(
        CancellationToken ct = default
    ) =>
        await Context
            .Set<StaffMember>()
            .AsNoTracking()
            .Where(new NotDeletedSpec<StaffMember>())
            .Where(s => s.HomeBranchId.HasValue && s.HomeBranchId.Value != Guid.Empty)
            .Select(s => s.HomeBranchId!.Value)
            .Distinct()
            .ToListAsync(ct);

    public Task<(IReadOnlyList<LeaveBalance> Items, int TotalCount)> GetPagedAsync(
        int year,
        Guid? branchId = null,
        Guid? departmentId = null,
        string? search = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default
    ) =>
        GetPagedCoreAsync(
            year,
            branchId,
            allowedBranchIds: null,
            departmentId,
            search,
            page,
            pageSize,
            sortBy: null,
            sortDirection: null,
            ct
        );

    public Task<(IReadOnlyList<LeaveBalance> Items, int TotalCount)> GetPagedByBranchesAsync(
        int year,
        IReadOnlyCollection<Guid> allowedBranchIds,
        Guid? departmentId,
        string? search,
        int page,
        int pageSize,
        CancellationToken ct = default
    ) =>
        GetPagedCoreAsync(
            year,
            branchId: null,
            allowedBranchIds,
            departmentId,
            search,
            page,
            pageSize,
            sortBy: null,
            sortDirection: null,
            ct
        );

    public Task<(IReadOnlyList<LeaveBalance> Items, int TotalCount)> GetPagedSortedAsync(
        int year,
        Guid? branchId,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        Guid? departmentId,
        string? search,
        int page,
        int pageSize,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetPagedCoreAsync(
            year,
            branchId,
            allowedBranchIds,
            departmentId,
            search,
            page,
            pageSize,
            sortBy,
            sortDirection,
            ct
        );

    private async Task<(IReadOnlyList<LeaveBalance> Items, int TotalCount)> GetPagedCoreAsync(
        int year,
        Guid? branchId,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        Guid? departmentId,
        string? search,
        int page,
        int pageSize,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct
    )
    {
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;
        if (pageSize > 100)
            pageSize = 100;

        var query = AsNoTracking()
            .Where(new NotDeletedSpec<LeaveBalance>())
            .Where(x => x.LeaveYear == year);

        // Filter by branch or department through StaffMember join
        if (
            branchId.HasValue
            || allowedBranchIds is not null
            || departmentId.HasValue
            || !string.IsNullOrWhiteSpace(search)
        )
        {
            var staffQuery = Context.Set<StaffMember>().Where(new NotDeletedSpec<StaffMember>());

            if (branchId.HasValue)
            {
                staffQuery = staffQuery.Where(s => s.HomeBranchId == branchId.Value);
            }
            else if (allowedBranchIds is not null)
            {
                if (allowedBranchIds.Count == 0)
                {
                    return (Array.Empty<LeaveBalance>(), 0);
                }

                staffQuery = staffQuery.Where(s =>
                    s.HomeBranchId.HasValue && allowedBranchIds.Contains(s.HomeBranchId.Value)
                );
            }

            if (departmentId.HasValue)
            {
                staffQuery = staffQuery.Where(s => s.PrimaryDepartmentId == departmentId.Value);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                staffQuery = staffQuery.Where(st =>
                    st.EmployeeCode.ToLower().Contains(s)
                    || st.FirstName.ToLower().Contains(s)
                    || st.LastName.ToLower().Contains(s)
                );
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

        var descending = SortCriteriaHelper.IsDescending(sortDirection);
        IOrderedQueryable<LeaveBalance> ordered = SortCriteriaHelper.NormalizeKey(sortBy) switch
        {
            "employeecode" => descending
                ? query.OrderByDescending(b =>
                    Context
                        .Set<StaffMember>()
                        .Where(s => s.Id == b.StaffMemberId)
                        .Select(s => s.EmployeeCode)
                        .FirstOrDefault()
                )
                : query.OrderBy(b =>
                    Context
                        .Set<StaffMember>()
                        .Where(s => s.Id == b.StaffMemberId)
                        .Select(s => s.EmployeeCode)
                        .FirstOrDefault()
                ),
            "stafffullname" => descending
                ? query.OrderByDescending(b =>
                    Context
                        .Set<StaffMember>()
                        .Where(s => s.Id == b.StaffMemberId)
                        .Select(s => s.FirstName + " " + s.LastName)
                        .FirstOrDefault()
                )
                : query.OrderBy(b =>
                    Context
                        .Set<StaffMember>()
                        .Where(s => s.Id == b.StaffMemberId)
                        .Select(s => s.FirstName + " " + s.LastName)
                        .FirstOrDefault()
                ),
            "entitleddays" => descending
                ? query.OrderByDescending(b => b.EntitledDays)
                : query.OrderBy(b => b.EntitledDays),
            "openingbalancedays" => descending
                ? query.OrderByDescending(b => b.OpeningBalanceDays)
                : query.OrderBy(b => b.OpeningBalanceDays),
            "carriedoverdays" => descending
                ? query.OrderByDescending(b => b.CarriedOverDays)
                : query.OrderBy(b => b.CarriedOverDays),
            "adjusteddays" => descending
                ? query.OrderByDescending(b => b.AdjustedDays)
                : query.OrderBy(b => b.AdjustedDays),
            "useddays" => descending
                ? query.OrderByDescending(b => b.UsedDays)
                : query.OrderBy(b => b.UsedDays),
            "remainingdays" => descending
                ? query.OrderByDescending(b =>
                    b.EntitledDays
                    + b.OpeningBalanceDays
                    + b.CarriedOverDays
                    + b.AdjustedDays
                    - b.UsedDays
                )
                : query.OrderBy(b =>
                    b.EntitledDays
                    + b.OpeningBalanceDays
                    + b.CarriedOverDays
                    + b.AdjustedDays
                    - b.UsedDays
                ),
            "requiresreview" => descending
                ? query.OrderByDescending(b => b.RequiresReview)
                : query.OrderBy(b => b.RequiresReview),
            _ => query.OrderBy(b =>
                Context
                    .Set<StaffMember>()
                    .Where(s => s.Id == b.StaffMemberId)
                    .Select(s => s.FirstName + " " + s.LastName)
                    .FirstOrDefault()
            ),
        };

        var items = await ordered
            .ThenBy(b => b.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<IReadOnlyList<LeaveBalance>> GetAllForYearAsync(
        int year,
        Guid? branchId = null,
        Guid? departmentId = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking()
            .Where(new NotDeletedSpec<LeaveBalance>())
            .Where(x => x.LeaveYear == year);

        if (branchId.HasValue || departmentId.HasValue)
        {
            var staffQuery = Context.Set<StaffMember>().Where(new NotDeletedSpec<StaffMember>());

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
