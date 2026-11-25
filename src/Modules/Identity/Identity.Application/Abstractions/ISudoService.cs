using Core.Application.Common;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Abstractions;

/// <summary>
/// Cryptographic, session-bound, non-downgrading Sudo step-up elevation service.
/// Coordinates server-side factor policy evaluation, distributed lockout enforcement,
/// HMAC-SHA256 session-bound ticket issuance/validation, and credential deletion guards.
/// </summary>
public interface ISudoService
{
    /// <summary>
    /// Computes the current session's Sudo status, eligible factors, and mandatory factor policy.
    /// </summary>
    Task<SudoStatusDto> GetStatusAsync(Guid adminId, CancellationToken ct = default);

    /// <summary>
    /// Begins an authenticated WebAuthn Sudo assertion ceremony strictly bound to the caller's
    /// <paramref name="adminId"/> and the dedicated <c>"sudo"</c> ceremony type.
    /// </summary>
    Task<Result<PasskeyAuthenticationOptions>> BeginPasskeyChallengeAsync(
        Guid adminId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Validates both distributed cache active Sudo state and cryptographic X-Sudo-Token/explicit ticket
    /// against the caller's current (AdminId, SessionId) binding. Fail-closed on any mismatch or absence.
    /// </summary>
    Task<SudoValidationOutcome> ValidateCurrentSessionElevationAsync(
        Guid adminId,
        string? explicitToken = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Issues a session-bound HMAC-SHA256 Sudo ticket persisted in distributed cache for an already-verified factor.
    /// Intended for coordinated step-up verifiers such as WebAuthn passkey assertion handlers.
    /// </summary>
    Task<SudoVerifyResponseDto> IssueElevationTicketAsync(
        Guid adminId,
        string methodUsed,
        CancellationToken ct = default
    );

    /// <summary>
    /// Enforces mandatory factor policy (refusing silent downgrade), validates brute-force counters,
    /// verifies the requested credential factor (passkey, totp, or password), and issues a Sudo ticket.
    /// </summary>
    Task<Result<SudoVerifyResponseDto>> VerifyAndIssueAsync(
        Guid adminId,
        VerifySudoRequest request,
        CancellationToken ct = default
    );

    /// <summary>
    /// Immediately revokes any active Sudo elevation ticket bound to the caller's current session.
    /// </summary>
    Task<Result<SudoLockResponseDto>> LockAsync(Guid adminId, CancellationToken ct = default);

    /// <summary>
    /// Immediately revokes any active Sudo elevation ticket bound to an explicit session identifier
    /// (used by anonymous/relay logout flows where <c>HttpContext.User</c> claims are absent).
    /// </summary>
    Task LockSessionAsync(Guid adminId, string sessionId, CancellationToken ct = default) =>
        LockAsync(adminId, ct);

    /// <summary>
    /// Prevents passkey deletion when doing so would leave a policy-mandated account without any active passkey.
    /// </summary>
    Task<Result> CanRemovePasskeyAsync(
        Guid adminId,
        Guid passkeyIdToRemove,
        CancellationToken ct = default
    );

    /// <summary>
    /// Verifies that the administrator is not currently locked out from Sudo step-up attempts.
    /// </summary>
    Task<Result> EnsureNotLockedOutAsync(Guid adminId, CancellationToken ct = default);

    /// <summary>
    /// Records a failed Sudo verification attempt in distributed cache and triggers lockout on threshold.
    /// </summary>
    Task<Result> RecordFailedAttemptAsync(
        Guid adminId,
        string method,
        CancellationToken ct = default
    );

    /// <summary>
    /// Clears distributed Sudo brute-force failure counters after a successful verification.
    /// </summary>
    Task ResetFailedAttemptsAsync(Guid adminId, CancellationToken ct = default);
}
