using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>Issues an ad-hoc ScopeGrant to an admin for a specific permission.</summary>
public sealed record GrantScopedAccessCommand(
    string AdminId,
    string PermissionResource,
    string PermissionAction,
    string Scope,
    string? Reason,
    DateTime? ExpiresAt,
    string? RecordScope = null,
    Guid? DelegationId = null
) : ICommand<string>, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when scoped access is granted.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["OperationalScopes:", "Permissions:", "AuthorizedNavigation:", "Admin:"];
}
