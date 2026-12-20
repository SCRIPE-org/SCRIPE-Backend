using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to initiate an OIDC authorization challenge.
/// </summary>
public sealed record InitiateOidcChallengeCommand(
    string ProviderId, // Encrypted
    string CallbackUrl,
    string? ReturnOrigin = null,
    string? ReturnPath = null,
    string? TargetTenantId = null,
    string? TargetTenantCode = null,
    bool StaySignedIn = false,
    string? BrowserBindingHash = null,
    string? ApiTxNonceHash = null
)
    : ICommand<OidcChallengeResultDto>,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse,
        IPreAuthRlsRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when an OIDC challenge state is created.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:"];
}
