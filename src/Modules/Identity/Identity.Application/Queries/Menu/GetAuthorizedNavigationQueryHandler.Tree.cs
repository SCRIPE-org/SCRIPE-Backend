using Identity.Application.DTOs.Menu;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Tree construction helpers for <see cref="GetAuthorizedNavigationQueryHandler"/>.
/// </summary>
public sealed partial class GetAuthorizedNavigationQueryHandler
{
    private List<MenuItemResponse> BuildTree(
        List<Identity.Domain.Entities.MenuItem> items,
        Guid? parentId,
        HashSet<string> permissions,
        bool isSuperAdmin
    )
    {
        return items
            .Where(m => m.ParentMenuItemId == parentId)
            .OrderBy(m => m.Order)
            .ThenBy(m => m.Slug, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.Id)
            .Select(m => new MenuItemResponse(
                _idEncryption.Encrypt(m.Id),
                m.Slug,
                m.NameEn,
                m.NameAr,
                m.Href,
                m.Icon,
                m.Order,
                m.Resource,
                ResolveActions(m.Resource, permissions, isSuperAdmin),
                BuildTree(items, m.Id, permissions, isSuperAdmin)
            ))
            .ToList();
    }

    private ActionsDto? ResolveActions(
        string? resource,
        HashSet<string> permissions,
        bool isSuperAdmin
    )
    {
        if (string.IsNullOrEmpty(resource))
            return null;

        if (isSuperAdmin)
            return new ActionsDto(true, true, true, true);

        var baseResource = MenuPermissionEvaluator.GetBaseResource(resource);

        return new ActionsDto(
            CanView: MenuPermissionEvaluator.HasResourceViewPermission(resource, permissions),
            CanCreate: !string.IsNullOrEmpty(baseResource)
                && permissions.Contains($"{baseResource}.create"),
            CanUpdate: !string.IsNullOrEmpty(baseResource)
                && permissions.Contains($"{baseResource}.update"),
            CanDelete: !string.IsNullOrEmpty(baseResource)
                && permissions.Contains($"{baseResource}.delete")
        );
    }

    private static string? GetBaseResource(string resource) =>
        MenuPermissionEvaluator.GetBaseResource(resource);

    private List<MenuItemResponse> PruneEmptyParents(List<MenuItemResponse> items)
    {
        return items
            .Where(m => !string.IsNullOrEmpty(m.Href) || m.Children.Count > 0)
            .Select(m => m with { Children = PruneEmptyParents(m.Children.ToList()) })
            .Where(m => !string.IsNullOrEmpty(m.Href) || m.Children.Count > 0)
            .ToList();
    }

    /// <summary>
    /// Recursively counts all menu items in a tree (parents + children at all levels).
    /// Used for AccessibleItemCount to give a consistent flat count
    /// regardless of whether the menu was loaded from initial or JIT path.
    /// </summary>
    private static int CountAllMenuItems(IReadOnlyList<MenuItemResponse> items)
    {
        var count = 0;
        foreach (var item in items)
        {
            count++;
            count += CountAllMenuItems(item.Children);
        }
        return count;
    }

    private List<string> ExtractRoutes(IEnumerable<MenuItemResponse> items)
    {
        var routes = new List<string>();
        foreach (var item in items)
        {
            if (!string.IsNullOrEmpty(item.Href))
                routes.Add(item.Href);
            routes.AddRange(ExtractRoutes(item.Children));
        }
        return routes;
    }
}
