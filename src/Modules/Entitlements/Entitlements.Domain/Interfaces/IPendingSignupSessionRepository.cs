using Core.Domain.Abstractions;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for <see cref="Entities.PendingSignupSession"/> records.
/// </summary>
public interface IPendingSignupSessionRepository : IRepository<Entities.PendingSignupSession, Guid>
{
    /// <summary>Fetch a session by its Stripe Checkout session ID. Returns null if not found or soft-deleted.</summary>
    Task<Entities.PendingSignupSession?> GetBySessionIdAsync(string sessionId, CancellationToken ct = default);

    /// <summary>Return all sessions that are still "Pending" but whose ExpiresAt has passed.</summary>
    Task<IReadOnlyList<Entities.PendingSignupSession>> GetExpiredAsync(CancellationToken ct = default);
}
