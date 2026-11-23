namespace Identity.Application.Commands.Auth;

/// <summary>
/// Result of SAML SSO authentication containing issued tokens and tenant subscription metadata.
/// For a hybrid-MFA challenge (<see cref="Requires2FA"/>) the tokens are empty and
/// <see cref="TwoFactorPendingToken"/> must be redeemed through the 2FA verification flow; for an
/// account-link operation (<see cref="Linked"/>) no tokens are issued at all.
/// </summary>
public sealed record SamlAuthResult(
    string AccessToken,
    string RefreshToken,
    string Type,
    string? SubscriptionStatus,
    string? GracePhase,
    string? EditionName,
    bool Requires2FA = false,
    string? TwoFactorPendingToken = null,
    bool Linked = false,
    DateTime? ExpiresAt = null,
    bool MustChangePassword = false,
    bool StaySignedIn = false,
    bool RequireMfaEnrollment = false
);
