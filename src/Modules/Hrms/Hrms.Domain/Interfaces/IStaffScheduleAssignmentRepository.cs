using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

public interface IStaffScheduleAssignmentRepository : IRepository<StaffScheduleAssignment, Guid>
{
    Task<List<StaffScheduleAssignment>> GetByStaffMemberIdAsync(
        Guid staffMemberId,
        CancellationToken ct = default
    );
    Task<StaffScheduleAssignment?> GetPrimaryForDateAsync(
        Guid staffMemberId,
        DateOnly date,
        CancellationToken ct = default
    );
}
