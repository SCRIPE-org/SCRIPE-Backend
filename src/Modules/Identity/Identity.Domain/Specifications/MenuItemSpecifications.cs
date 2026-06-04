using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

// ─── Menu Item Specifications ───────────────────────────────────

/// <summary>
/// Filters menu items by slug.
/// Replaces: .Where(m => m.Slug == slug)
/// </summary>
public sealed class MenuItemBySlugSpec : Specification<MenuItem>
{
    private readonly string _slug;

    public MenuItemBySlugSpec(string slug) => _slug = slug;

    public override Expression<Func<MenuItem, bool>> ToExpression() => m => m.Slug == _slug;
}

/// <summary>
/// Filters to active-only menu items.
/// Replaces: .Where(m => m.IsActive)
/// </summary>
public sealed class MenuItemActiveSpec : Specification<MenuItem>
{
    public override Expression<Func<MenuItem, bool>> ToExpression() => m => m.IsActive;
}

/// <summary>
/// Filters menu items by parent ID (null = top-level groups).
/// Replaces: .Where(m => m.ParentMenuItemId == parentId)
/// </summary>
public sealed class MenuItemByParentSpec : Specification<MenuItem>
{
    private readonly Guid? _parentId;

    public MenuItemByParentSpec(Guid? parentId) => _parentId = parentId;

    public override Expression<Func<MenuItem, bool>> ToExpression() =>
        m => m.ParentMenuItemId == _parentId;
}
