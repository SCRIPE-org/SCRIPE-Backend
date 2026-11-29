using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Bulk delete user groups by IDs.
/// </summary>
public sealed record BulkDeleteUserGroupsCommand(List<string> Ids, bool CascadeAdmins = false)
    : ICommand<int>,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated by bulk user group deletion.</summary>
    public string[] CachePrefixesToInvalidate => ["UserGroup:", "Admin:", "AuthorizedNavigation:"];
}
