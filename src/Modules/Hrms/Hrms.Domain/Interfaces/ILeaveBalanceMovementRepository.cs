using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

public interface ILeaveBalanceMovementRepository : IRepository<LeaveBalanceMovement, Guid>
{
    Task<IReadOnlyList<LeaveBalanceMovement>> GetByBalanceIdAsync(
        Guid leaveBalanceId,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<LeaveBalanceMovement>> GetByStaffAndYearAsync(
        Guid staffMemberId,
        int year,
        CancellationToken ct = default
    );
    Task<LeaveBalanceMovement?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken ct = default
    );
}
