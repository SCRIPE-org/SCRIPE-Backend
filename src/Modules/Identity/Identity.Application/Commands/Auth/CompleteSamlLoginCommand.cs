using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload used to redeem a short-lived SAML SSO login code minted by the ACS endpoint.
/// The code (and its bound state) are the only values that ever travel through the browser-navigated
/// SAML callback URL — the actual access/refresh tokens are returned here, in the response body.
/// </summary>
public sealed record CompleteSamlLoginCommand(string Code, string State)
    : ICommand<SamlAuthResult>,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse,
        IPreAuthRlsRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated on SAML login completion.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:"];
}
