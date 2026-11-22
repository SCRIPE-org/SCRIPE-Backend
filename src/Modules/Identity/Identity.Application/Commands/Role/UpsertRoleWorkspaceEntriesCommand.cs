using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Role;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Command for <c>PUT /api/v1/roles/{id}/workspace-entries</c> replacing sparse role start-page rules.
/// </summary>
/// <param name="RoleId">Encrypted role ID.</param>
/// <param name="Policies">Sparse set of workspace start-page policies.</param>
/// <param name="RowVersion">Optional role optimistic concurrency token.</param>
public sealed record UpsertRoleWorkspaceEntriesCommand(
    string RoleId,
    IReadOnlyList<RoleWorkspaceEntryPolicyItemRequest> Policies,
    byte[]? RowVersion = null
) : ICommand<List<RoleWorkspaceEntryPolicyDto>>, IIdempotentCommand, IInvalidatesCache
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets cache prefixes invalidated (nav cache stamp is tenant/global-bumped inside handler).</summary>
    public string[] CachePrefixesToInvalidate => ["Roles:"];
}
