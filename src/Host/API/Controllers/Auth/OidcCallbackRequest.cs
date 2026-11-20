namespace API.Controllers;

/// <summary>
/// Request DTO for completing an OIDC SSO callback token exchange.
/// </summary>
public sealed record OidcCallbackRequest(
    string ProviderId,
    string Code,
    string? CodeVerifier,
    string State,
    string? RedirectUri,
    bool StaySignedIn = false
);
