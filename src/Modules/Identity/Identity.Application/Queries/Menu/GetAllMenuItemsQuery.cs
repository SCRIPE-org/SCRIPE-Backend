using Core.Application.Caching;
using Core.Application.Messaging;
using Identity.Application.DTOs.Menu;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Returns all menu items as a flat list for admin management.
/// Includes inactive items (unlike GetMyMenuQuery which filters by permissions).
/// Cached for 15 minutes.
/// </summary>
public sealed record GetAllMenuItemsQuery() : IQuery<IReadOnlyList<MenuItemResponse>>, ICacheable
{
    public string CacheKey => "MenuItems:all";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(15);
}
