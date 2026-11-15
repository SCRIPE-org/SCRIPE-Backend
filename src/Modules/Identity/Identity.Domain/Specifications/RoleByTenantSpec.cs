using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="Role"/> entities by tenant ID.
/// </summary>
public sealed class RoleByTenantSpec : Specification<Role>
{
    private readonly Guid _tenantId;

    /// <summary>
    /// Initializes a new instance of <see cref="RoleByTenantSpec"/>.
    /// </summary>
    /// <param name="tenantId">The tenant identifier to match.</param>
    public RoleByTenantSpec(Guid tenantId) => _tenantId = tenantId;

    /// <summary>
    /// Builds the predicate expression matching roles owned by the specified tenant.
    /// </summary>
    /// <returns>An expression matching <see cref="Role"/> entities by tenant ID.</returns>
    public override Expression<Func<Role, bool>> ToExpression() => r => r.TenantId == _tenantId;
}
