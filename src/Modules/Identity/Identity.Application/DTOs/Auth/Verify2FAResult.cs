namespace Identity.Application.Commands.Auth;

/// <summary>
/// Result of 2FA verification during login.
/// </summary>
/// <param name="AccessToken">Signed JWT access token.</param>
/// <param name="RefreshToken">Opaque refresh token.</param>
/// <param name="ExpiresAt">UTC expiration timestamp of the access token.</param>
/// <param name="UserProfile">Authenticated administrator profile DTO.</param>
/// <param name="MustChangePassword">When true, admin must change their password before accessing the system.</param>
/// <param name="SubscriptionStatus">Current tenant subscription status, if applicable.</param>
/// <param name="GracePhase">Active subscription grace phase, if applicable.</param>
/// <param name="EditionName">Current tenant edition name, if applicable.</param>
/// <param name="StaySignedIn">When true the refresh cookie is persistent (consumed by CookieAuthMiddleware and stripped from the body).</param>
/// <param name="RequireMfaEnrollment">When true, tenant/edition policy requires 2FA enrollment before full API access is granted.</param>
public sealed record Verify2FAResult(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAt,
    Identity.Application.DTOs.Admin.AdminResponse? UserProfile = null,
    bool MustChangePassword = false,
    string? SubscriptionStatus = null,
    string? GracePhase = null,
    string? EditionName = null,
    bool StaySignedIn = false,
    bool RequireMfaEnrollment = false
);
