using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="MenuItem"/> entities by slug.
/// </summary>
public sealed class MenuItemBySlugSpec : Specification<MenuItem>
{
    private readonly string _slug;

    /// <summary>
    /// Initializes a new instance of <see cref="MenuItemBySlugSpec"/>.
    /// </summary>
    /// <param name="slug">The menu item slug to match.</param>
    public MenuItemBySlugSpec(string slug) => _slug = slug;

    /// <summary>
    /// Builds the predicate expression matching menu items by slug.
    /// </summary>
    /// <returns>An expression matching <see cref="MenuItem"/> entities with the specified slug.</returns>
    public override Expression<Func<MenuItem, bool>> ToExpression() => m => m.Slug == _slug;
}
