using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="Tenant"/> entities whose IDs belong to an accessible set.
/// </summary>
public sealed class TenantAccessibleSpec : Specification<Tenant>
{
    private readonly HashSet<Guid> _accessibleIds;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantAccessibleSpec"/>.
    /// </summary>
    /// <param name="accessibleIds">The collection of accessible tenant identifiers.</param>
    public TenantAccessibleSpec(IEnumerable<Guid> accessibleIds) =>
        _accessibleIds = accessibleIds.ToHashSet();

    /// <summary>
    /// Builds the predicate expression matching tenants contained in the accessible ID set.
    /// </summary>
    /// <returns>An expression matching accessible <see cref="Tenant"/> entities.</returns>
    public override Expression<Func<Tenant, bool>> ToExpression() =>
        t => _accessibleIds.Contains(t.Id);
}
