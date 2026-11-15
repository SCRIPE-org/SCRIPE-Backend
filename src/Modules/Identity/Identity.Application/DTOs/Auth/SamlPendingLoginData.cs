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
    /// <summary>Gets or sets the issued JWT access token.</summary>
    public string AccessToken { get; set; } = string.Empty;
    /// <summary>Gets or sets the issued refresh token.</summary>
    public string RefreshToken { get; set; } = string.Empty;
    /// <summary>Gets or sets the authenticated principal type (e.g., Admin or User).</summary>
    public string Type { get; set; } = string.Empty;
    /// <summary>Gets or sets the tenant subscription status at login time.</summary>
    public string? SubscriptionStatus { get; set; }
    /// <summary>Gets or sets the active grace period phase if the subscription is past due.</summary>
    public string? GracePhase { get; set; }
    /// <summary>Gets or sets the display name of the tenant's active edition.</summary>
    public string? EditionName { get; set; }
}
