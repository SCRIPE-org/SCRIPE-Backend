using AstraFlow.Mediator;
using Identity.Application.DTOs.Menu;
using Core.Application.Common;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Query to get workspace metadata stubs for the current authenticated admin.
///
/// Returns lightweight workspace info (id, key, name, icon, type) with NO menu items.
/// Used by the primary rail to render workspace switcher icons/names without triggering
/// a full navigation load for every workspace (JIT pattern).
///
/// The frontend calls this once on login, then lazily calls GET /Menus/my?workspace={key}
/// only when the user actually switches to that workspace.
/// </summary>
public sealed record GetMyWorkspacesQuery : IRequest<Result<IReadOnlyList<WorkspaceStub>>>;
