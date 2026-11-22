using Core.Domain.Abstractions;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for <see cref="Entities.StripeEventLog"/> idempotency records.
/// </summary>
public interface IStripeEventLogRepository : IRepository<Entities.StripeEventLog, Guid>
{
    /// <summary>Returns true if a webhook event with this Stripe event ID has already been recorded.</summary>
    Task<bool> ExistsAsync(string stripeEventId, CancellationToken ct = default);

    /// <summary>Gets a webhook event log by Stripe event ID.</summary>
    Task<Entities.StripeEventLog?> GetByEventIdAsync(
        string stripeEventId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Atomically claims a failed, recovery-pending, or stale-processing event for one retry.
    /// Exactly one concurrent caller may change the persisted row back to Processing.
    /// </summary>
    Task<bool> TryClaimForRetryAsync(
        string stripeEventId,
        DateTime staleProcessingCutoffUtc,
        string safeMetadataJson,
        DateTime claimedAtUtc,
        CancellationToken ct = default
    );

    /// <summary>Counts webhook event logs by operational status.</summary>
    Task<int> CountByStatusAsync(string status, CancellationToken ct = default);

    /// <summary>Counts webhook events still in Processing older than the supplied cutoff.</summary>
    Task<int> CountProcessingOlderThanAsync(DateTime cutoffUtc, CancellationToken ct = default);
}
