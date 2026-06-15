using Core.Domain.Abstractions;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for <see cref="Entities.StripeEventLog"/> idempotency records.
/// </summary>
public interface IStripeEventLogRepository : IRepository<Entities.StripeEventLog, Guid>
{
    /// <summary>Returns true if a webhook event with this Stripe event ID has already been recorded.</summary>
    Task<bool> ExistsAsync(string stripeEventId, CancellationToken ct = default);
}
