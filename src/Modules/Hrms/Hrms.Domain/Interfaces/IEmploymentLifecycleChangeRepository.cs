using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

public interface IEmploymentLifecycleChangeRepository : IRepository<EmploymentLifecycleChange, Guid>
{
    Task<IReadOnlyList<EmploymentLifecycleChange>> GetByStaffMemberIdAsync(
        Guid staffMemberId,
        CancellationToken ct = default
    );
}
