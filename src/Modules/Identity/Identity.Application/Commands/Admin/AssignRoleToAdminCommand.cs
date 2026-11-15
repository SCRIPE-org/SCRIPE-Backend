using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Assign role to admin command.
/// </summary>
public sealed record AssignRoleToAdminCommand(
    string AdminId, // Encrypted
    string RoleId, // Encrypted
    string? TenantId, // Encrypted, null = global
    bool InheritToChildren = false,
    DateTime? ExpiresAt = null
) : ICommand<bool>, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a role is assigned to an administrator.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Admin:", "Roles:", "Permissions:", "AuthorizedNavigation:"];
}
