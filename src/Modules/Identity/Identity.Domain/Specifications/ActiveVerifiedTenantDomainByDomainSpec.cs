using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters verified, active, non-deleted <see cref="TenantDomain"/> entities belonging to
/// active, non-deleted, non-suspended tenants by normalized domain name.
/// </summary>
public sealed class ActiveVerifiedTenantDomainByDomainSpec : Specification<TenantDomain>
{
    private readonly string _normalized;

    /// <summary>
    /// Initializes a new instance of <see cref="ActiveVerifiedTenantDomainByDomainSpec"/>.
    /// </summary>
    /// <param name="domain">The domain hostname to normalize and match.</param>
    public ActiveVerifiedTenantDomainByDomainSpec(string domain) =>
        _normalized = (domain ?? string.Empty).Trim().ToLowerInvariant();

    /// <summary>
    /// Builds the predicate expression enforcing domain verification/activity and owning tenant health.
    /// </summary>
    /// <returns>An expression matching verified domains owned by healthy active tenants.</returns>
    public override Expression<Func<TenantDomain, bool>> ToExpression() =>
        d =>
            d.Domain.ToLower() == _normalized
            && !d.IsDeleted
            && d.IsActive
            && d.IsVerified
            && d.Tenant != null
            && !d.Tenant.IsDeleted
            && d.Tenant.IsActive
            && !d.Tenant.IsSuspended;
}
