using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="Admin"/> entities by a set of accessible tenant IDs.
/// </summary>
public sealed class AdminByTenantScopeSpec : Specification<global::Identity.Domain.Entities.User>
{
    private readonly HashSet<Guid> _tenantIds;

    /// <summary>
    /// Initializes a new instance of <see cref="AdminByTenantScopeSpec"/>.
    /// </summary>
    /// <param name="tenantIds">The collection of accessible tenant identifiers.</param>
    public AdminByTenantScopeSpec(IEnumerable<Guid> tenantIds) =>
        _tenantIds = tenantIds.ToHashSet();

    /// <summary>
    /// Builds the predicate expression matching admins assigned to any accessible tenant.
    /// </summary>
    /// <returns>An expression matching <see cref="Admin"/> entities within the tenant scope.</returns>
    public override Expression<Func<global::Identity.Domain.Entities.User, bool>> ToExpression() =>
        a => a.TenantId.HasValue && _tenantIds.Contains(a.TenantId.Value);
}
