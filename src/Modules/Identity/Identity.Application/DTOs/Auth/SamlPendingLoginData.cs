namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Server-side cache payload for a pending SAML SSO login.
/// Minted by the SAML ACS endpoint after the assertion is validated and JWTs are issued,
/// keyed by a short-lived single-use opaque code so the access/refresh tokens never
/// travel through the browser-navigated ACS redirect URL. The frontend exchanges the
/// code (plus the bound state) for the tokens via a POST call, mirroring the OIDC
/// authorization-code exchange pattern.
/// </summary>
public class SamlPendingLoginData
{
    /// <summary>Gets or sets the OIDC/SAML anti-forgery state token bound to the pending login.</summary>
    public string State { get; set; } = string.Empty;

    /// <summary>Gets or sets the issued JWT access token (empty while a second factor is outstanding).</summary>
    public string AccessToken { get; set; } = string.Empty;

    /// <summary>Gets or sets the issued refresh token (empty while a second factor is outstanding).</summary>
    public string RefreshToken { get; set; } = string.Empty;

    /// <summary>Gets or sets the authenticated principal type (e.g., user or customer_account).</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>Gets or sets the tenant subscription status at login time.</summary>
    public string? SubscriptionStatus { get; set; }

    /// <summary>Gets or sets the active grace period phase if the subscription is past due.</summary>
    public string? GracePhase { get; set; }

    /// <summary>Gets or sets the display name of the tenant's active edition.</summary>
    public string? EditionName { get; set; }

    /// <summary>Gets or sets a value indicating whether a SCRIPE second factor is still required before tokens are issued.</summary>
    public bool Requires2FA { get; set; }

    /// <summary>Gets or sets the single-use pending-2FA token to redeem through the 2FA verification flow.</summary>
    public string? TwoFactorPendingToken { get; set; }

    /// <summary>Gets or sets the UTC access-token expiration timestamp.</summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>Gets or sets a value indicating whether the admin must change their password on login.</summary>
    public bool MustChangePassword { get; set; }

    /// <summary>Gets or sets a value indicating whether extended refresh-token persistence was requested.</summary>
    public bool StaySignedIn { get; set; }

    /// <summary>Gets or sets a value indicating whether mandatory MFA enrollment must complete before workspace access.</summary>
    public bool RequireMfaEnrollment { get; set; }
}
