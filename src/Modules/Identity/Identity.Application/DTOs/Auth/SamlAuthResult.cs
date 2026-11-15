namespace Identity.Application.Commands.Auth;

/// <summary>
/// Result of SAML SSO authentication containing issued tokens and tenant subscription metadata.
/// </summary>
public sealed record SamlAuthResult(
    string AccessToken,
    string RefreshToken,
    string Type,
    string? SubscriptionStatus,
    string? GracePhase,
    string? EditionName
);
