using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="Permission"/> entities by category.
/// </summary>
public sealed class PermissionByCategorySpec : Specification<Permission>
{
    private readonly string _category;

    /// <summary>
    /// Initializes a new instance of <see cref="PermissionByCategorySpec"/>.
    /// </summary>
    /// <param name="category">The permission category to match.</param>
    public PermissionByCategorySpec(string category) => _category = category;

    /// <summary>
    /// Builds the predicate expression matching permissions in the specified category.
    /// </summary>
    /// <returns>An expression matching <see cref="Permission"/> entities by category.</returns>
    public override Expression<Func<Permission, bool>> ToExpression() =>
        p => p.Category == _category;
}
