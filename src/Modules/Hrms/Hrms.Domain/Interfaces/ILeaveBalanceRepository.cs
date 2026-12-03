using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

public interface ILeaveBalanceRepository : IRepository<LeaveBalance, Guid>
{
    Task<LeaveBalance?> GetByStaffAndYearAsync(
        Guid staffMemberId,
        int year,
        CancellationToken ct = default
    );
    Task<(IReadOnlyList<LeaveBalance> Items, int TotalCount)> GetPagedAsync(
        int year,
        Guid? branchId = null,
        Guid? departmentId = null,
        string? search = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<Guid>?> GetDistinctBranchIdsAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Guid>?>(null);

    Task<(IReadOnlyList<LeaveBalance> Items, int TotalCount)> GetPagedByBranchesAsync(
        int year,
        IReadOnlyCollection<Guid> allowedBranchIds,
        Guid? departmentId,
        string? search,
        int page,
        int pageSize,
        CancellationToken ct = default
    ) => GetPagedAsync(year, null, departmentId, search, page, pageSize, ct);

    Task<(IReadOnlyList<LeaveBalance> Items, int TotalCount)> GetPagedSortedAsync(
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
        allowedBranchIds is not null
            ? GetPagedByBranchesAsync(
                year,
                allowedBranchIds,
                departmentId,
                search,
                page,
                pageSize,
                ct
            )
            : GetPagedAsync(year, branchId, departmentId, search, page, pageSize, ct);
    Task<IReadOnlyList<LeaveBalance>> GetAllForYearAsync(
        int year,
        Guid? branchId = null,
        Guid? departmentId = null,
        CancellationToken ct = default
    );
}
