using Core.Domain.Abstractions;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Interfaces;

public interface ICompensationComponentRepository : IRepository<CompensationComponent, Guid>
{
    Task<IReadOnlyList<CompensationComponent>> GetByStaffMemberIdAsync(
        Guid staffMemberId,
        CompensationComponentCategory? category = null,
        bool activeOnly = false,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<CompensationComponent>> GetActiveOnDateAsync(
        Guid staffMemberId,
        DateOnly date,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<CompensationComponent>> GetByStaffIdsAsync(
        IEnumerable<Guid> staffMemberIds,
        DateOnly asOfDate,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<CompensationComponent>> GetForPeriodAsync(
        IEnumerable<Guid> staffMemberIds,
        DateOnly periodStart,
        DateOnly periodEnd,
        CancellationToken ct = default
    ) => GetByStaffIdsAsync(staffMemberIds, periodEnd, ct);
}
