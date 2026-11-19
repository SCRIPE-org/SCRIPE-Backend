using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Role;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Bulk delete all roles matching filter.
/// </summary>
public sealed record BulkDeleteAllRolesCommand(BulkRolesFilterRequest Filter)
    : ICommand<int>,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated by bulk role deletion.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Roles:", "Permissions:", "AuthorizedNavigation:"];
}
