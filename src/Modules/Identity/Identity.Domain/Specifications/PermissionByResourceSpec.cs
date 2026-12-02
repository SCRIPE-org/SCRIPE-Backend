using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="Permission"/> entities by resource name.
/// </summary>
public sealed class PermissionByResourceSpec : Specification<Permission>
{
    private readonly string _resource;

    /// <summary>
    /// Initializes a new instance of <see cref="PermissionByResourceSpec"/>.
    /// </summary>
    /// <param name="resource">The resource key to match.</param>
    public PermissionByResourceSpec(string resource) => _resource = resource;

    /// <summary>
    /// Builds the predicate expression matching permissions for the specified resource.
    /// </summary>
    /// <returns>An expression matching <see cref="Permission"/> entities by resource name.</returns>
    public override Expression<Func<Permission, bool>> ToExpression() =>
        p => p.Resource == _resource;
}
