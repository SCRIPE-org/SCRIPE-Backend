using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="UserGroup"/> entities by tenant ID.
/// </summary>
public sealed class UserGroupByTenantSpec : Specification<UserGroup>
{
    private readonly Guid? _tenantId;

    /// <summary>
    /// Initializes a new instance of <see cref="UserGroupByTenantSpec"/>.
    /// </summary>
    /// <param name="tenantId">The tenant identifier to filter by, or null for platform-level groups.</param>
    public UserGroupByTenantSpec(Guid? tenantId) => _tenantId = tenantId;

    /// <summary>
    /// Builds the predicate expression matching user groups owned by the specified tenant.
    /// </summary>
    /// <returns>An expression matching <see cref="UserGroup"/> entities by tenant ID.</returns>
    public override Expression<Func<UserGroup, bool>> ToExpression() =>
        g => g.TenantId == _tenantId;
}
