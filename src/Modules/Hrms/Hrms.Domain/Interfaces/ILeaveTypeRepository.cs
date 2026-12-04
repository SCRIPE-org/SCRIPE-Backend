using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

public interface ILeaveTypeRepository : IRepository<LeaveType, Guid>
{
    Task<IReadOnlyList<LeaveType>> GetAllAsync(
        bool? isActiveOnly = null,
        CancellationToken ct = default
    );
    Task<LeaveType?> GetByCodeAsync(string code, CancellationToken ct = default);
    Task<bool> ExistsByCodeAsync(
        string code,
        Guid? excludeId = null,
        CancellationToken ct = default
    );
}
