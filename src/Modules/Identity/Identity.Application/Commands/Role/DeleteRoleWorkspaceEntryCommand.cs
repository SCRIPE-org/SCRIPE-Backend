using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Command for <c>DELETE /api/v1/roles/{id}/workspace-entries/{workspaceKey}</c>.
/// </summary>
/// <param name="RoleId">Encrypted role ID.</param>
/// <param name="WorkspaceKey">Workspace key whose start-page policy should be removed.</param>
public sealed record DeleteRoleWorkspaceEntryCommand(string RoleId, string WorkspaceKey)
    : ICommand,
        IIdempotentCommand,
        IInvalidatesCache
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets cache prefixes invalidated (nav cache stamp is tenant/global-bumped inside handler).</summary>
    public string[] CachePrefixesToInvalidate => ["Roles:"];
}
