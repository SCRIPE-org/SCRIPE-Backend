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
    public string State { get; set; } = string.Empty;
    public string AccessToken { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string? SubscriptionStatus { get; set; }
    public string? GracePhase { get; set; }
    public string? EditionName { get; set; }
}
