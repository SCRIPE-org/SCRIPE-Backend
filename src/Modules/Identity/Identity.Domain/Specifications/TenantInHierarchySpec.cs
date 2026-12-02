using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="Tenant"/> entities within a materialized hierarchy path prefix.
/// </summary>
public sealed class TenantInHierarchySpec : Specification<Tenant>
{
    private readonly string _hierarchyPrefix;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantInHierarchySpec"/>.
    /// </summary>
    /// <param name="hierarchyPrefix">The materialized hierarchy path prefix to match.</param>
    public TenantInHierarchySpec(string hierarchyPrefix) => _hierarchyPrefix = hierarchyPrefix;

    /// <summary>
    /// Builds the predicate expression matching tenants whose hierarchy path starts with the prefix.
    /// </summary>
    /// <returns>An expression matching <see cref="Tenant"/> entities within the hierarchy subtree.</returns>
    public override Expression<Func<Tenant, bool>> ToExpression() =>
        t => t.HierarchyPath.StartsWith(_hierarchyPrefix);
}
