using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling qr login session repository actions.
/// </summary>
public interface IQrLoginSessionRepository : IRepository<QrLoginSession, Guid>
{
    /// <summary>
    /// Get a session by its unique token (scanned from QR code).
    /// </summary>
    Task<QrLoginSession?> GetBySessionTokenAsync(
        string sessionToken,
        CancellationToken ct = default
    );

    /// <summary>
    /// Update session status atomically.
    /// Returns false if the session was already in a terminal state.
    /// </summary>
    Task<bool> TryUpdateStatusAsync(
        Guid sessionId,
        QrSessionStatus expectedCurrentStatus,
        QrSessionStatus newStatus,
        CancellationToken ct = default
    );

    /// <summary>
    /// Delete all expired sessions (cleanup by background job).
    /// Returns the number of sessions deleted.
    /// </summary>
    Task<int> DeleteExpiredSessionsAsync(CancellationToken ct = default);

    /// <summary>
    /// Get a session by ID with status check (for polling endpoint).
    /// </summary>
    Task<QrLoginSession?> GetByIdWithStatusAsync(Guid sessionId, CancellationToken ct = default);
}
