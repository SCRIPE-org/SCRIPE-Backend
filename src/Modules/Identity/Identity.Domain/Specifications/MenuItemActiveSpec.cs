using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters to active-only <see cref="MenuItem"/> entities.
/// </summary>
public sealed class MenuItemActiveSpec : Specification<MenuItem>
{
    /// <summary>
    /// Builds the predicate expression matching active menu items.
    /// </summary>
    /// <returns>An expression matching active <see cref="MenuItem"/> entities.</returns>
    public override Expression<Func<MenuItem, bool>> ToExpression() => m => m.IsActive;
}
