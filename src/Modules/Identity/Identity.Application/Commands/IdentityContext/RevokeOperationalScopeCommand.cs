using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Revokes an active operational scope grant by its identifier.
/// </summary>
public sealed record RevokeOperationalScopeCommand(string GrantId)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when an operational scope is revoked.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["OperationalScopes:", "Admin:", "AuthorizedNavigation:"];
}
