using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Query to get a flat list of ALL routes the current admin can access,
/// across every workspace they have permission to view.
///
/// This is called ONCE on login by the frontend NavigationProvider (Option B / Eager Routes).
/// The response feeds <c>useNavigationStore.allRoutes</c> so the route guard has a
/// complete route registry before any workspace menu trees are loaded — eliminating
/// the entire class of "not-authorized" race conditions during JIT workspace fetches.
///
/// Payload is intentionally minimal: only string hrefs (~2 KB for a typical admin).
/// Menu tree data (icons, names, children) is still lazy-loaded per workspace.
/// </summary>
public sealed record GetAuthorizedRoutesQuery : IQuery<Result<AuthorizedRoutesResponse>>;

/// <summary>Response: flat array of all accessible route paths.</summary>
/// <param name="Routes">Deduplicated, sorted list of accessible href strings.</param>
/// <param name="WorkspaceRouteMap">
/// Routes grouped by workspace key — lets the frontend pre-seed per-workspace
/// route sets without a full JIT fetch for access checking.
/// </param>
/// <summary>
/// Represents the AuthorizedRoutesResponse type.
/// </summary>
public sealed record AuthorizedRoutesResponse(
    IReadOnlyList<string> Routes,
    IReadOnlyDictionary<string, IReadOnlyList<string>> WorkspaceRouteMap
);
