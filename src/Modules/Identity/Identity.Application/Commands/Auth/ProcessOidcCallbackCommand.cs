using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to process an OIDC authorization callback and issue tokens or workspace choices.
/// Contains fields such as ProviderId, Code, CodeVerifier, State, CallbackUrl, and IpAddress.
/// </summary>
public sealed record ProcessOidcCallbackCommand(
    string ProviderId, // Encrypted (empty when CentralStateOnly is true)
    string Code,
    string? CodeVerifier, // Legacy/informational: the PKCE verifier now lives in the server-side state ticket
    string State,
    string CallbackUrl,
    string? IpAddress,
    bool StaySignedIn = false,
    bool CentralStateOnly = false,
    bool DeferLinkCommit = false,
    bool RequireAuthenticatedLinkCaller = false,
    Guid? AuthenticatedCallerId = null,
    string? PresentedApiTxNonce = null
)
    : ICommand<OidcAuthResult>,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse,
        IPreAuthRlsRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when OIDC callback authentication completes.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Auth:", "Admin:", "CustomerAccount:", "AuthorizedNavigation:"];
}
