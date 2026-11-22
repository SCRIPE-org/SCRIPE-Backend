using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>Revokes an active ScopeGrant by its ID.</summary>
public sealed record RevokeScopedAccessCommand(string GrantId)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when scoped access is revoked.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["OperationalScopes:", "Permissions:", "AuthorizedNavigation:", "Admin:"];
}
