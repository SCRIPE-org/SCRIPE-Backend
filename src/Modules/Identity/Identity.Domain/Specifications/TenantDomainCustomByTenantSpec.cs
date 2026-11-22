using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters non-deleted custom <see cref="TenantDomain"/> entities for a specific tenant.
/// </summary>
public sealed class TenantDomainCustomByTenantSpec : Specification<TenantDomain>
{
    private readonly Guid _tenantId;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantDomainCustomByTenantSpec"/>.
    /// </summary>
    /// <param name="tenantId">The tenant identifier to match.</param>
    public TenantDomainCustomByTenantSpec(Guid tenantId) => _tenantId = tenantId;

    /// <summary>
    /// Builds the predicate expression matching non-deleted custom domains for the specified tenant.
    /// </summary>
    /// <returns>An expression matching custom <see cref="TenantDomain"/> entities for the tenant.</returns>
    public override Expression<Func<TenantDomain, bool>> ToExpression() =>
        d => d.TenantId == _tenantId && d.Type == "custom" && !d.IsDeleted;
}
