using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="CustomerAccount"/> entities by a specific tenant ID.
/// </summary>
public sealed class CustomerAccountByTenantSpec : Specification<CustomerAccount>
{
    private readonly Guid _tenantId;

    /// <summary>
    /// Initializes a new instance of <see cref="CustomerAccountByTenantSpec"/>.
    /// </summary>
    /// <param name="tenantId">The tenant identifier to match.</param>
    public CustomerAccountByTenantSpec(Guid tenantId) => _tenantId = tenantId;

    /// <summary>
    /// Builds the predicate expression matching customer accounts assigned to the specified tenant.
    /// </summary>
    /// <returns>An expression matching <see cref="CustomerAccount"/> entities by tenant ID.</returns>
    public override Expression<Func<CustomerAccount, bool>> ToExpression() =>
        u => u.TenantId == _tenantId;
}
