using Core.Domain.Abstractions;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling paymob event log repository actions.
/// </summary>
public interface IPaymobEventLogRepository : IRepository<Entities.PaymobEventLog, Guid>
{
    Task<Entities.PaymobEventLog?> GetByEventIdAsync(
        string paymobEventId,
        CancellationToken ct = default);

    /// <summary>
    /// Atomically claims a failed, recovery-pending, or stale-processing event for one retry.
    /// Exactly one concurrent caller may change the persisted row back to Processing.
    /// </summary>
    Task<bool> TryClaimForRetryAsync(
        string paymobEventId,
        DateTime staleProcessingCutoffUtc,
        string safeMetadataJson,
        DateTime claimedAtUtc,
        CancellationToken ct = default);

    Task<int> CountByStatusAsync(string status, CancellationToken ct = default);

    Task<int> CountProcessingOlderThanAsync(
        DateTime cutoffUtc,
        CancellationToken ct = default);
}
