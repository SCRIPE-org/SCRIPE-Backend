namespace Identity.Application.Commands.Auth;

/// <summary>
/// Result returned when initiating an OIDC PKCE authorization challenge.
/// </summary>
public sealed record OidcChallengeResultDto(
    string AuthorizationUrl,
    string? CodeVerifier,
    string State
);
