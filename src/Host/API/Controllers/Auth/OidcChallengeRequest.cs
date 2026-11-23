namespace API.Controllers;

/// <summary>
/// Request DTO for initiating an OIDC SSO authorization challenge.
/// </summary>
public sealed record OidcChallengeRequest(
    string ProviderId,
    string? RedirectUri = null,
    string? ReturnOrigin = null,
    string? ReturnPath = null,
    string? TargetTenantId = null,
    string? TargetTenantCode = null,
    bool StaySignedIn = false
);
