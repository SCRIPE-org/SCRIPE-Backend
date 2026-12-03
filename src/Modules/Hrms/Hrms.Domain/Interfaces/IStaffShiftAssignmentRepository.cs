using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

public interface IStaffShiftAssignmentRepository : IRepository<StaffShiftAssignment, Guid>
{
    Task<List<StaffShiftAssignment>> GetByStaffMemberAndDateRangeAsync(
        Guid staffMemberId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken ct = default
    );
    Task<StaffShiftAssignment?> GetByStaffMemberAndDateAsync(
        Guid staffMemberId,
        DateOnly date,
        CancellationToken ct = default
    );
}
