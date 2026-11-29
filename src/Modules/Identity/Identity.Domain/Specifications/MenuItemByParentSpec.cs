using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="MenuItem"/> entities by parent menu item ID (<c>null</c> for top-level groups).
/// </summary>
public sealed class MenuItemByParentSpec : Specification<MenuItem>
{
    private readonly Guid? _parentId;

    /// <summary>
    /// Initializes a new instance of <see cref="MenuItemByParentSpec"/>.
    /// </summary>
    /// <param name="parentId">The parent menu item identifier, or null for root-level groups.</param>
    public MenuItemByParentSpec(Guid? parentId) => _parentId = parentId;

    /// <summary>
    /// Builds the predicate expression matching menu items under the specified parent.
    /// </summary>
    /// <returns>An expression matching <see cref="MenuItem"/> entities by parent ID.</returns>
    public override Expression<Func<MenuItem, bool>> ToExpression() =>
        m => m.ParentMenuItemId == _parentId;
}
