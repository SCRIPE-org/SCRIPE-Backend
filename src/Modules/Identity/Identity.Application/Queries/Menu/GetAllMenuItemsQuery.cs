using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Menu;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Returns all menu items as a flat list for admin management.
/// Includes inactive items (unlike GetMyMenuQuery which filters by permissions).
/// </summary>
public sealed record GetAllMenuItemsQuery() : IQuery<IReadOnlyList<MenuItemResponse>>;
