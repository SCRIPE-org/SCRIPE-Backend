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
        CancellationToken ct = default);

    Task<bool> HasOverlappingRequestAsync(
        Guid tenantId,
        Guid staffMemberId,
        DateOnly startDate,
        DateOnly endDate,
        Guid? excludeRequestId = null,
        CancellationToken ct = default);

    Task<IReadOnlyList<LeaveRequest>> GetApprovedLeavesInRangeAsync(
        Guid tenantId,
        Guid staffMemberId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken ct = default);

    Task<IReadOnlyList<LeaveRequest>> GetUpcomingApprovedLeavesAsync(
        Guid tenantId,
        DateOnly fromDate,
        DateOnly toDate,
        Guid? branchId = null,
        Guid? departmentId = null,
        CancellationToken ct = default);
}
