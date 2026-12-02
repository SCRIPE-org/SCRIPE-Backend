using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Remove role from admin command.
/// </summary>
public sealed record RemoveRoleFromAdminCommand(string AdminId, string RoleId, string? TenantId)
    : ICommand<bool>,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a role is removed from an administrator.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Admin:", "Roles:", "Permissions:", "AuthorizedNavigation:"];
}
