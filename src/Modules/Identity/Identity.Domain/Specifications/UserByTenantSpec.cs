using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="User"/> entities by a specific tenant ID.
/// </summary>
public sealed class UserByTenantSpec : Specification<User>
{
    private readonly Guid _tenantId;

    /// <summary>
    /// Initializes a new instance of <see cref="UserByTenantSpec"/>.
    /// </summary>
    /// <param name="tenantId">The tenant identifier to match.</param>
    public UserByTenantSpec(Guid tenantId) => _tenantId = tenantId;

    /// <summary>
    /// Builds the predicate expression matching users assigned to the specified tenant.
    /// </summary>
    /// <returns>An expression matching <see cref="User"/> entities by tenant ID.</returns>
    public override Expression<Func<User, bool>> ToExpression() => u => u.TenantId == _tenantId;
}
