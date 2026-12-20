using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to execute state changes for completing OIDC workspace selection.
/// Contains fields such as Token, TenantId, IpAddress.
/// </summary>
public sealed record CompleteOidcWorkspaceSelectionCommand(
    string Token,
    string TenantId, // Encrypted
    string? IpAddress
)
    : ICommand<OidcAuthResult>,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse,
        IPreAuthRlsRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when OIDC workspace selection completes.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "Admin:", "AuthorizedNavigation:"];
}
