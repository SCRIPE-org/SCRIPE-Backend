using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.DTOs.Menu;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Returns all menu items as a tree for admin management.
/// Includes inactive items (unlike GetAuthorizedNavigationQuery which filters by permissions).
///
/// NOT cached because the response embeds per-user overrides (userOverride + tenantOverride)
/// from ICurrentUser. A shared cache key would serve one user's overrides to another.
/// </summary>
public sealed record GetAllMenuItemsQuery() : IQuery<Result<IReadOnlyList<MenuItemResponse>>>;
