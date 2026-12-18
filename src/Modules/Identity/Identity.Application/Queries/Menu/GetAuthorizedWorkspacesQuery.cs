using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Identity.Application.DTOs.Menu;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Query to get workspace metadata stubs for the current authenticated admin.
///
/// Returns lightweight workspace info (id, key, name, icon, type) with NO menu items.
/// Used by the primary rail to render workspace switcher icons/names without triggering
/// a full navigation load for every workspace (JIT pattern).
///
/// The frontend calls this once on login, then lazily calls GET /Menus/navigation?workspace={key}
/// only when the user actually switches to that workspace.
/// </summary>
public sealed record GetAuthorizedWorkspacesQuery
    : IQuery<Result<IReadOnlyList<WorkspaceStub>>>,
        ICacheable
{
    /// <inheritdoc />
    public string CacheKey => "AuthorizedNavigation:__workspaces__";

    /// <inheritdoc />
    public TimeSpan? Expiration => TimeSpan.FromMinutes(2);
}
