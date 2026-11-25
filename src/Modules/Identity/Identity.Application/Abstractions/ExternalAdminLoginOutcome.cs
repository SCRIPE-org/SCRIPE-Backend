namespace Identity.Application.Abstractions;

/// <summary>
/// Outcome of finishing an admin login whose primary factor was external (OIDC, OAuth2, SAML, ...).
/// Either a full session (<see cref="AccessToken"/> + <see cref="RefreshToken"/>) or a pending second factor
/// (<see cref="Requires2FA"/> + <see cref="TwoFactorPendingToken"/>, never both).
/// </summary>
public sealed record ExternalAdminLoginOutcome(
    bool Requires2FA,
    string? TwoFactorPendingToken,
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAt,
    bool MustChangePassword,
    bool StaySignedIn,
    string? SubscriptionStatus,
    string? GracePhase,
    string? EditionName,
    bool RequireMfaEnrollment = false
);
