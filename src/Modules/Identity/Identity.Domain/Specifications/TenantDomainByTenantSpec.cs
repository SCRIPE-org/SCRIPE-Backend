using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters non-deleted <see cref="TenantDomain"/> entities by tenant ID.
/// </summary>
public sealed class TenantDomainByTenantSpec : Specification<TenantDomain>
{
    private readonly Guid _tenantId;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantDomainByTenantSpec"/>.
    /// </summary>
    /// <param name="tenantId">The tenant identifier to match.</param>
    public TenantDomainByTenantSpec(Guid tenantId) => _tenantId = tenantId;

    /// <summary>
    /// Builds the predicate expression matching non-deleted domains belonging to the specified tenant.
    /// </summary>
    /// <returns>An expression matching <see cref="TenantDomain"/> entities by tenant ID.</returns>
    public override Expression<Func<TenantDomain, bool>> ToExpression() =>
        d => d.TenantId == _tenantId && !d.IsDeleted;
}
