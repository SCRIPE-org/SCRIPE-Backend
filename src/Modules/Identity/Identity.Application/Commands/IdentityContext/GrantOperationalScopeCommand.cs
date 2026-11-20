using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Domain.Enums;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Grants an audited tenant-bound operational or tenant-context scope to an administrator.
/// </summary>
public sealed record GrantOperationalScopeCommand(
    string AdminId,
    OperationalScopeTargetKind TargetKind,
    string TargetId,
    string? Reason,
    DateTime? ExpiresAt
) : ICommand<string>, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when an operational scope is granted.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["OperationalScopes:", "Admin:", "AuthorizedNavigation:"];
}
