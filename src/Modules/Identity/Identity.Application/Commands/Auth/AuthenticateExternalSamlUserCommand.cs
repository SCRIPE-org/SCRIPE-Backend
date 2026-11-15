using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to authenticate an external SAML user.
/// </summary>
public sealed record AuthenticateExternalSamlUserCommand(
    Guid ProviderId,
    string Subject,
    string Email,
    string Name,
    string? IpAddress
) : ICommand<SamlAuthResult>, IInvalidatesCache, IIdempotentCommand, IContainsSecretsInResponse
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when external SAML authentication succeeds.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Auth:", "Admin:", "User:", "AuthorizedNavigation:"];
}
