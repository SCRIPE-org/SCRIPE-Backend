using Core.Domain.Abstractions;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for <see cref="Entities.PendingSignupSession"/> records.
/// </summary>
public interface IPendingSignupSessionRepository : IRepository<Entities.PendingSignupSession, Guid>
{
    /// <summary>Fetch a session by its Stripe Checkout session ID. Returns null if not found or soft-deleted.</summary>
    Task<Entities.PendingSignupSession?> GetBySessionIdAsync(
        string sessionId,
        CancellationToken ct = default
    );

    /// <summary>Return all sessions that are still "Pending" but whose ExpiresAt has passed.</summary>
    Task<IReadOnlyList<Entities.PendingSignupSession>> GetExpiredAsync(
        CancellationToken ct = default
    );

    /// <summary>Count sessions that are still "Pending" or "CheckoutCreated" after expiry.</summary>
    Task<int> CountExpiredAsync(CancellationToken ct = default);

    /// <summary>Return checkout-created sessions old enough for gateway read-back reconciliation.</summary>
    Task<IReadOnlyList<Entities.PendingSignupSession>> GetAwaitingCheckoutReadBackAsync(
        DateTime cutoffUtc,
        int take,
        CancellationToken ct = default
    );

    /// <summary>Count checkout-created sessions old enough for gateway read-back reconciliation.</summary>
    Task<int> CountAwaitingCheckoutReadBackAsync(
        DateTime cutoffUtc,
        CancellationToken ct = default
    );

    /// <summary>Return sessions stuck in Processing after the supplied cutoff.</summary>
    Task<IReadOnlyList<Entities.PendingSignupSession>> GetStaleProcessingAsync(
        DateTime cutoffUtc,
        CancellationToken ct = default
    );

    /// <summary>Count sessions stuck in Processing after the supplied cutoff.</summary>
    Task<int> CountStaleProcessingAsync(DateTime cutoffUtc, CancellationToken ct = default);

    /// <summary>Return paid-risk sessions waiting for retry after a recoverable fulfillment failure.</summary>
    Task<IReadOnlyList<Entities.PendingSignupSession>> GetRecoveryPendingAsync(
        DateTime cutoffUtc,
        int take,
        CancellationToken ct = default
    );

    /// <summary>Count paid-risk sessions waiting for retry after a recoverable fulfillment failure.</summary>
    Task<int> CountRecoveryPendingAsync(DateTime cutoffUtc, CancellationToken ct = default);
}
