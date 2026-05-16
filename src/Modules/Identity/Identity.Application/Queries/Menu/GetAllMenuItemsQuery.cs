using AstraFlow.Mediator;
using Identity.Application.DTOs.Menu;
using Core.Application.Common;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Returns all menu items as a tree for admin management.
/// Includes inactive items (unlike GetMyMenuQuery which filters by permissions).
///
/// NOT cached because the response embeds per-user overrides (userOverride + tenantOverride)
/// from ICurrentUser. A shared cache key would serve one user's overrides to another.
/// </summary>
public sealed record GetAllMenuItemsQuery() : IRequest<Result<IReadOnlyList<MenuItemResponse>>>;
