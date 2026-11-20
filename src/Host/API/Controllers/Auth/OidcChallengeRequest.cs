namespace API.Controllers;

/// <summary>
/// Request DTO for initiating an OIDC SSO authorization challenge.
/// </summary>
public sealed record OidcChallengeRequest(string ProviderId, string? RedirectUri);
