using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="Permission"/> entities by resource and action (unique permission code).
/// </summary>
public sealed class PermissionByCodeSpec : Specification<Permission>
{
    private readonly string _resource;
    private readonly string _action;

    /// <summary>
    /// Initializes a new instance of <see cref="PermissionByCodeSpec"/>.
    /// </summary>
    /// <param name="resource">The resource key to match.</param>
    /// <param name="action">The action key to match.</param>
    public PermissionByCodeSpec(string resource, string action)
    {
        _resource = resource;
        _action = action;
    }

    /// <summary>
    /// Builds the predicate expression matching permissions by resource and action.
    /// </summary>
    /// <returns>An expression matching <see cref="Permission"/> entities by unique code.</returns>
    public override Expression<Func<Permission, bool>> ToExpression() =>
        p => p.Resource == _resource && p.Action == _action;
}
