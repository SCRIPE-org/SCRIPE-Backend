using Hrms.Application.DTOs;

namespace Hrms.Application.Services;

/// <summary>
/// Service contract for computing chargeable leave working days based on the employee's
/// active work schedule assignments, shift patterns, rest days, and authoritative public holidays.
/// </summary>
public interface IScheduleAwareLeaveCalculator
{
    Task<ScheduleAwareLeaveCalculationResult> CalculateChargeableDaysAsync(
        Guid staffMemberId,
        DateOnly startDate,
        DateOnly endDate,
        Guid? branchId = null,
        CancellationToken ct = default
    );
}
