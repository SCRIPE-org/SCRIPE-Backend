using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="CustomerAccount"/> entities by a set of accessible tenant IDs.
/// </summary>
public sealed class CustomerAccountByTenantScopeSpec : Specification<CustomerAccount>
{
    private readonly HashSet<Guid> _tenantIds;

    /// <summary>
    /// Initializes a new instance of <see cref="CustomerAccountByTenantScopeSpec"/>.
    /// </summary>
    /// <param name="tenantIds">The collection of accessible tenant identifiers.</param>
    public CustomerAccountByTenantScopeSpec(IEnumerable<Guid> tenantIds) =>
        _tenantIds = tenantIds.ToHashSet();

    /// <summary>
    /// Builds the predicate expression matching customer accounts belonging to any accessible tenant.
    /// </summary>
    /// <returns>An expression matching <see cref="CustomerAccount"/> entities within the tenant scope.</returns>
    public override Expression<Func<CustomerAccount, bool>> ToExpression() =>
        u => _tenantIds.Contains(u.TenantId);
}
