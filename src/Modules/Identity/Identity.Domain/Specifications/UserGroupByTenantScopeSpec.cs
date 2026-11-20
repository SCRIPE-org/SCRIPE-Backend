using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="UserGroup"/> entities by a set of accessible tenant IDs.
/// </summary>
public sealed class UserGroupByTenantScopeSpec : Specification<UserGroup>
{
    private readonly HashSet<Guid> _tenantIds;

    /// <summary>
    /// Initializes a new instance of <see cref="UserGroupByTenantScopeSpec"/>.
    /// </summary>
    /// <param name="tenantIds">The collection of accessible tenant identifiers.</param>
    public UserGroupByTenantScopeSpec(IEnumerable<Guid> tenantIds) =>
        _tenantIds = tenantIds.ToHashSet();

    /// <summary>
    /// Builds the predicate expression matching user groups within the accessible tenant scope.
    /// </summary>
    /// <returns>An expression matching <see cref="UserGroup"/> entities by tenant scope.</returns>
    public override Expression<Func<UserGroup, bool>> ToExpression() =>
        g => g.TenantId.HasValue && _tenantIds.Contains(g.TenantId.Value);
}
