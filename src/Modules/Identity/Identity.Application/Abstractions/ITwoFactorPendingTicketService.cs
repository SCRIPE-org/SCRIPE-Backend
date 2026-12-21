namespace Identity.Application.Abstractions;

/// <summary>
/// Short-lived (5 minutes), single-use, account-bound proof that a primary authentication factor
/// (SSO, SAML, magic link, phone OTP, ...) has already succeeded and only the SCRIPE second factor
/// (TOTP / backup code) is outstanding. Redeemed through <c>Verify2FACommand</c> without a password.
/// The token is a 32-byte random value (base64url); only its SHA-256 is used as the cache key.
/// </summary>
public interface ITwoFactorPendingTicketService
{
    /// <summary>
    /// Issues an opaque token bound to <paramref name="adminId"/>.
    /// </summary>
    Task<string> IssueAsync(
        Guid adminId,
        string source,
        bool staySignedIn = false,
        CancellationToken ct = default
    );

    /// <summary>
    /// Issues an opaque token bound to the end user <paramref name="userId"/> (user-side SSO / social login).
    /// </summary>
    Task<string> IssueForCustomerAccountAsync(
        Guid userId,
        string source,
        bool staySignedIn = false,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns the ticket without consuming it, or <c>null</c> if unknown / expired / consumed / exhausted.
    /// </summary>
    Task<TwoFactorPendingTicket?> PeekAsync(string token, CancellationToken ct = default);

    /// <summary>
    /// Records a wrong second-factor attempt. After 5 failures the ticket is destroyed.
    /// </summary>
    Task RecordFailureAsync(string token, CancellationToken ct = default);

    /// <summary>
    /// Atomically consumes the ticket after a successful second factor. Returns it the first
    /// time only; replay returns <c>null</c>.
    /// </summary>
    Task<TwoFactorPendingTicket?> ConsumeAsync(string token, CancellationToken ct = default);

    /// <summary>
    /// Binds a validated cross-origin <paramref name="returnOrigin"/> and <paramref name="returnPath"/>
    /// onto an active federated SSO pending ticket so post-MFA verification cannot pivot origins.
    /// </summary>
    Task BindReturnContextAsync(
        string token,
        string? returnOrigin,
        string? returnPath,
        CancellationToken ct = default
    ) => Task.CompletedTask;

    /// <summary>
    /// Binds a validated cross-origin <paramref name="returnOrigin"/>, <paramref name="returnPath"/>,
    /// and browser CSRF <paramref name="browserBindingHash"/> onto an active federated SSO pending ticket.
    /// </summary>
    Task BindReturnContextAsync(
        string token,
        string? returnOrigin,
        string? returnPath,
        string? browserBindingHash,
        CancellationToken ct = default
    ) => BindReturnContextAsync(token, returnOrigin, returnPath, ct);
}
