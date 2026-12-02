namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository for <see cref="Identity.Domain.Entities.SignupSession"/> — ephemeral signup state.
///
/// Key design note: single-use consumption is an ATOMIC conditional UPDATE
/// (not a read-then-update) to prevent race conditions across all three DB providers.
/// </summary>
public interface ISignupSessionRepository
{
    /// <summary>Persist a new signup session.</summary>
    Task AddAsync(Identity.Domain.Entities.SignupSession session, CancellationToken ct = default);

    /// <summary>Load session by primary key.</summary>
    Task<Identity.Domain.Entities.SignupSession?> GetByIdAsync(
        Guid id,
        CancellationToken ct = default
    );

    /// <summary>
    /// Load session by its Ref string (the value returned to the frontend as signupRef).
    /// Uses index scan — constant time regardless of table size.
    /// </summary>
    Task<Identity.Domain.Entities.SignupSession?> GetByRefAsync(
        string sessionRef,
        CancellationToken ct = default
    );

    /// <summary>
    /// Load session by the associated Stripe Checkout Session ID.
    /// Used by the webhook handler to look up the session for activation.
    /// </summary>
    Task<Identity.Domain.Entities.SignupSession?> GetByCheckoutSessionIdAsync(
        string stripeCheckoutSessionId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Load active AwaitingPayment sessions older than the given threshold.
    /// Used by background jobs (sweep + reaper).
    /// </summary>
    Task<IReadOnlyList<Identity.Domain.Entities.SignupSession>> GetStaleAwaitingPaymentAsync(
        DateTime olderThan,
        CancellationToken ct = default
    );

    /// <summary>
    /// Load sessions in the given status older than the given threshold.
    /// Used by the reaper's orphan scan to identify sessions where checkout initiation never completed.
    /// </summary>
    Task<IReadOnlyList<Identity.Domain.Entities.SignupSession>> GetStaleByStatusAsync(
        Identity.Domain.Entities.SignupSessionStatus status,
        DateTime olderThan,
        CancellationToken ct = default
    );

    /// <summary>
    /// Load terminal sessions (Consumed | Failed | Abandoned) older than the given threshold.
    /// Used by the cleanup job to hard-delete them.
    /// </summary>
    Task<IReadOnlyList<Identity.Domain.Entities.SignupSession>> GetTerminalOlderThanAsync(
        DateTime olderThan,
        CancellationToken ct = default
    );

    /// <summary>Save changes to an existing session.</summary>
    Task UpdateAsync(
        Identity.Domain.Entities.SignupSession session,
        CancellationToken ct = default
    );

    /// <summary>
    /// Hard-delete a terminal session (no soft-delete — ephemeral auth data).
    /// Used by the cleanup job.
    /// </summary>
    Task HardDeleteAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Atomically consume the session ref (single-use enforcement — §3.1 / G16).
    ///
    /// Executes:
    ///   UPDATE SignupSessions
    ///   SET Status=Consumed, UsedAt=now
    ///   WHERE Ref=@ref AND Status=Active AND UsedAt IS NULL AND ExpiresAt > now
    ///
    /// Returns the consumed session if rows-affected == 1 (success).
    /// Returns null if no row matched (already consumed, expired, or unknown ref).
    ///
    /// Must be implemented as a raw SQL parameterized query for all three providers.
    /// </summary>
    Task<Identity.Domain.Entities.SignupSession?> AtomicConsumeAsync(
        string sessionRef,
        CancellationToken ct = default
    );
}
