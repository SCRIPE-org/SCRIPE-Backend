using Core.Application.Caching;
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
public sealed record GetAuthorizedRoutesQuery : IQuery<Result<AuthorizedRoutesResponse>>, ICacheable
{
    /// <inheritdoc />
    public string CacheKey => "AuthorizedNavigation:__routes__";

    /// <inheritdoc />
    public TimeSpan? Expiration => TimeSpan.FromMinutes(2);
}
