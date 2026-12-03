using Core.Domain.Abstractions;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Interfaces;

public interface ILeaveRequestRepository : IRepository<LeaveRequest, Guid>
{
    Task<(IReadOnlyList<LeaveRequest> Items, int TotalCount)> GetPagedAsync(
        Guid? tenantId,
        Guid? staffMemberId,
        Guid? branchId,
        Guid? leaveTypeId,
        LeaveRequestStatus? status,
        DateOnly? fromDate,
        DateOnly? toDate,
        int page,
        int pageSize,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<Guid>?> GetDistinctBranchIdsAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Guid>?>(null);

    Task<(IReadOnlyList<LeaveRequest> Items, int TotalCount)> GetPagedByBranchesAsync(
        Guid? tenantId,
        Guid? staffMemberId,
        IReadOnlyCollection<Guid> allowedBranchIds,
        Guid? leaveTypeId,
        LeaveRequestStatus? status,
        DateOnly? fromDate,
        DateOnly? toDate,
        int page,
        int pageSize,
        CancellationToken ct = default
    ) =>
        GetPagedAsync(
            tenantId,
            staffMemberId,
            null,
            leaveTypeId,
            status,
            fromDate,
            toDate,
            page,
            pageSize,
            ct
        );

    Task<(IReadOnlyList<LeaveRequest> Items, int TotalCount)> GetPagedSortedAsync(
        Guid? tenantId,
        Guid? staffMemberId,
        Guid? branchId,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        Guid? leaveTypeId,
        LeaveRequestStatus? status,
        DateOnly? fromDate,
        DateOnly? toDate,
        int page,
        int pageSize,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        allowedBranchIds is not null
            ? GetPagedByBranchesAsync(
                tenantId,
                staffMemberId,
                allowedBranchIds,
                leaveTypeId,
                status,
                fromDate,
                toDate,
                page,
                pageSize,
                ct
            )
            : GetPagedAsync(
                tenantId,
                staffMemberId,
                branchId,
                leaveTypeId,
                status,
                fromDate,
                toDate,
                page,
                pageSize,
                ct
            );

    Task<bool> HasOverlappingRequestAsync(
        Guid tenantId,
        Guid staffMemberId,
        DateOnly startDate,
        DateOnly endDate,
        Guid? excludeRequestId = null,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<LeaveRequest>> GetApprovedLeavesInRangeAsync(
        Guid tenantId,
        Guid staffMemberId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<LeaveRequest>> GetUpcomingApprovedLeavesAsync(
        Guid tenantId,
        DateOnly fromDate,
        DateOnly toDate,
        Guid? branchId = null,
        Guid? departmentId = null,
        CancellationToken ct = default
    );
}
