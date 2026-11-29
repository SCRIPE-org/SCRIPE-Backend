using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

public interface ILeaveBalanceRepository : IRepository<LeaveBalance, Guid>
{
    Task<LeaveBalance?> GetByStaffAndYearAsync(Guid staffMemberId, int year, CancellationToken ct = default);
    Task<(IReadOnlyList<LeaveBalance> Items, int TotalCount)> GetPagedAsync(
        int year,
        Guid? branchId = null,
        Guid? departmentId = null,
        string? search = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default);
    Task<IReadOnlyList<LeaveBalance>> GetAllForYearAsync(
        int year,
        Guid? branchId = null,
        Guid? departmentId = null,
        CancellationToken ct = default);
}
