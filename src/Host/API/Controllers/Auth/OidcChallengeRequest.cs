namespace API.Controllers;

/// <summary>
/// Request DTO for initiating an OIDC SSO authorization challenge.
/// </summary>
/// <param name="ProviderId">Encrypted identity provider ID.</param>
/// <param name="RedirectUri">Optional callback URL used in legacy flows.</param>
/// <param name="ReturnOrigin">Validated tenant or platform origin for central handoff return.</param>
/// <param name="ReturnPath">Relative return path after SSO completion.</param>
/// <param name="TargetTenantId">Optional target tenant ID hint.</param>
/// <param name="TargetTenantCode">Optional target tenant code hint.</param>
/// <param name="StaySignedIn">Whether the user chose "Keep me signed in" on the login form.</param>
/// <param name="BrowserBindingHash">43-char base64url SHA-256 hash of the initiating first-party SSO browser binding nonce (<c>ASVS V10.2.2</c>).</param>
public sealed record OidcChallengeRequest(
    string ProviderId,
    string? RedirectUri = null,
    string? ReturnOrigin = null,
    string? ReturnPath = null,
    string? TargetTenantId = null,
    string? TargetTenantCode = null,
    bool StaySignedIn = false,
    string? BrowserBindingHash = null
);
