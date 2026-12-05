using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

public interface ICompensationRecordRepository : IRepository<CompensationRecord, Guid>
{
    Task<IReadOnlyList<CompensationRecord>> GetByStaffMemberIdAsync(
        Guid staffMemberId,
        CancellationToken ct = default
    );
    Task<CompensationRecord?> GetActiveRateOnDateAsync(
        Guid staffMemberId,
        DateOnly date,
        CancellationToken ct = default
    );
    Task<CompensationRecord?> GetLatestByStaffMemberIdAsync(
        Guid staffMemberId,
        CancellationToken ct = default
    );
    Task<bool> HasOverlappingRateAsync(
        Guid staffMemberId,
        DateOnly effectiveFrom,
        DateOnly? effectiveTo,
        Guid? excludeId = null,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<CompensationRecord>> GetRatesByStaffIdsAsync(
        IEnumerable<Guid> staffMemberIds,
        DateOnly asOfDate,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<CompensationRecord>> GetRatesForPeriodAsync(
        IEnumerable<Guid> staffMemberIds,
        DateOnly periodStart,
        DateOnly periodEnd,
        CancellationToken ct = default
    ) => GetRatesByStaffIdsAsync(staffMemberIds, periodEnd, ct);
}
