using Core.Application.Common;
using AstraFlow.Mediator;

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

/// <summary>
/// Command to authenticate an externally validated SAML user.
/// Checks external login mappings, triggers auto-linking, primes permission cache,
/// and issues session tokens.
/// </summary>
public sealed record AuthenticateExternalSamlUserCommand(
    Guid ProviderId,
    string Subject,
    string Email,
    string Name,
    string? IpAddress
) : ICommand<SamlAuthResult>;


