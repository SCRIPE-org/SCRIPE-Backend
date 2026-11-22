using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="TenantPermission"/> entities by tenant ID.
/// </summary>
public sealed class TenantPermissionByTenantSpec : Specification<TenantPermission>
{
    private readonly Guid _tenantId;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantPermissionByTenantSpec"/>.
    /// </summary>
    /// <param name="tenantId">The tenant identifier to match.</param>
    public TenantPermissionByTenantSpec(Guid tenantId) => _tenantId = tenantId;

    /// <summary>
    /// Builds the predicate expression matching permission grants for the specified tenant.
    /// </summary>
    /// <returns>An expression matching <see cref="TenantPermission"/> entities by tenant ID.</returns>
    public override Expression<Func<TenantPermission, bool>> ToExpression() =>
        tp => tp.TenantId == _tenantId;
}
