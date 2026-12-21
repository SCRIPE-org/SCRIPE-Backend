namespace Identity.Application.Abstractions;

/// <summary>
/// Server-side content of a pending second-factor ticket.
/// </summary>
/// <param name="AdminId">The admin that completed the primary factor (the only account the token can finish); <see cref="Guid.Empty"/> for end-user tickets.</param>
/// <param name="Source">Primary-factor method: <c>oidc</c>, <c>oauth2</c>, <c>saml</c>, <c>magic-link</c>, <c>phone-otp</c>, ...</param>
/// <param name="StaySignedIn">Whether the final session should persist (extended refresh cookie / token lifetime).</param>
/// <param name="Attempts">Failed second-factor attempts recorded so far.</param>
/// <param name="CustomerAccountId">Set (and <paramref name="AdminId"/> empty) for end-user tickets. Admin redemption MUST reject tickets with a <c>CustomerAccountId</c>; user redemption MUST reject tickets without one.</param>
/// <param name="ReturnOrigin">Optional validated SSO initiation origin bound to federated SSO tickets.</param>
/// <param name="ReturnPath">Optional sanitized relative return path bound to federated SSO tickets.</param>
/// <param name="BrowserBindingHash">Optional 43-char base64url SHA-256 browser binding hash bound to federated SSO tickets.</param>
public sealed record TwoFactorPendingTicket(
    Guid AdminId,
    string Source,
    bool StaySignedIn,
    int Attempts,
    Guid? CustomerAccountId = null,
    string? ReturnOrigin = null,
    string? ReturnPath = null,
    string? BrowserBindingHash = null
);
