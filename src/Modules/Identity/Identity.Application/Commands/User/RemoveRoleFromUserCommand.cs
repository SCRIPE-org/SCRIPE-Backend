using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.User;

/// <summary>
/// Remove role from user command.
/// </summary>
public sealed record RemoveRoleFromUserCommand(string UserId, string RoleId, string? TenantId)
    : ICommand<bool>,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a role is removed from an operator.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["User:", "Roles:", "Permissions:", "AuthorizedNavigation:"];
}
