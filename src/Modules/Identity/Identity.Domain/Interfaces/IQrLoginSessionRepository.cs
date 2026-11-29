using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling qr login session repository actions.
/// </summary>
/// <remarks>
/// All lookups run in anonymous contexts (desktop poll) or in the approver's tenant context, so they
/// bypass the ambient tenant query filter and tenant isolation is enforced explicitly in the handlers.
/// Every state transition is a single conditional UPDATE: of N concurrent callers exactly one wins.
/// Sessions never store access/refresh tokens: those are minted for the initiating device at the
/// moment it collects an approved session (exactly once), so there is nothing to clean up afterwards.
/// </remarks>
public interface IQrLoginSessionRepository : IRepository<QrLoginSession, Guid>
{
    /// <summary>
    /// Get a live session by its unique token (scanned from QR code). Tenant query filters are
    /// bypassed; soft-deleted and expired rows are never returned.
    /// </summary>
    Task<QrLoginSession?> GetBySessionTokenAsync(
        string sessionToken,
        CancellationToken ct = default
    );

    /// <summary>
    /// Atomically transitions the status from <paramref name="expectedCurrentStatus"/> to
    /// <paramref name="newStatus"/> (single conditional UPDATE; also wipes any legacy stored token).
    /// Returns false if the session was no longer in the expected state — the loser of a race.
    /// </summary>
    Task<bool> TryUpdateStatusAsync(
        Guid sessionId,
        QrSessionStatus expectedCurrentStatus,
        QrSessionStatus newStatus,
        CancellationToken ct = default
    );

    /// <summary>
    /// Atomically approves a live (<c>Pending</c>/<c>Scanned</c>, unexpired) session on behalf of
    /// <paramref name="approvedByAdminId"/>. Returns false when another request already decided the
    /// session or it expired in the meantime.
    /// </summary>
    Task<bool> TryApproveAsync(
        Guid sessionId,
        Guid approvedByAdminId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Delete all expired sessions (cleanup by background job).
    /// Returns the number of sessions deleted.
    /// </summary>
    Task<int> DeleteExpiredSessionsAsync(CancellationToken ct = default);

    /// <summary>
    /// Get a session by ID for the polling endpoint (read-only; tenant filters bypassed, soft-deleted
    /// rows excluded; expired rows ARE returned so the poller can see the <c>expired</c> state).
    /// </summary>
    Task<QrLoginSession?> GetByIdWithStatusAsync(Guid sessionId, CancellationToken ct = default);
}
