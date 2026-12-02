using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.UserGroup;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Bulk update status of all user groups matching filter.
/// </summary>
public sealed record BulkUpdateAllUserGroupsStatusCommand(
    BulkUserGroupsFilterRequest Filter,
    bool IsActive,
    bool CascadeAdmins = false
) : ICommand<int>, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated by bulk user group status updates.</summary>
    public string[] CachePrefixesToInvalidate => ["UserGroup:", "Admin:", "AuthorizedNavigation:"];
}
