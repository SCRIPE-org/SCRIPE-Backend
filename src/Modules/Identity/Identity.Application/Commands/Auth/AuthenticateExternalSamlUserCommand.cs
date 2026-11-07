using Core.Application.Common;
using Core.Application.Idempotency;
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
/// Command payload record used to execute state changes for authenticate external saml user command.
/// Contains fields such as ProviderId, Subject, Email, Name.
/// </summary>
public sealed record AuthenticateExternalSamlUserCommand(
    Guid ProviderId,
    string Subject,
    string Email,
    string Name,
    string? IpAddress
) : ICommand<SamlAuthResult>, IIdempotentCommand, IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}


