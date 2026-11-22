using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="TenantMenuOverride"/> entities for tenant scope on a specific menu item.
/// </summary>
public sealed class MenuOverrideByTenantScopeSpec : Specification<TenantMenuOverride>
{
    private readonly Guid _menuItemId;

    /// <summary>
    /// Initializes a new instance of <see cref="MenuOverrideByTenantScopeSpec"/>.
    /// </summary>
    /// <param name="menuItemId">The menu item identifier to match.</param>
    public MenuOverrideByTenantScopeSpec(Guid menuItemId) => _menuItemId = menuItemId;

    /// <summary>
    /// Builds the predicate expression matching non-deleted tenant-scoped overrides for the menu item.
    /// </summary>
    /// <returns>An expression matching tenant-scoped <see cref="TenantMenuOverride"/> entities.</returns>
    public override Expression<Func<TenantMenuOverride, bool>> ToExpression() =>
        o => o.MenuItemId == _menuItemId && o.Scope == MenuOverrideScope.Tenant && !o.IsDeleted;
}
