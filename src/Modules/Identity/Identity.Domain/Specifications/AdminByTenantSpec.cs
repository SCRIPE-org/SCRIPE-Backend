using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="Admin"/> entities by tenant ID.
/// </summary>
public sealed class AdminByTenantSpec : Specification<global::Identity.Domain.Entities.User>
{
    private readonly Guid? _tenantId;

    /// <summary>
    /// Initializes a new instance of <see cref="AdminByTenantSpec"/>.
    /// </summary>
    /// <param name="tenantId">The tenant identifier to filter by, or null for platform-level admins.</param>
    public AdminByTenantSpec(Guid? tenantId) => _tenantId = tenantId;

    /// <summary>
    /// Builds the predicate expression matching admins for the configured tenant.
    /// </summary>
    /// <returns>An expression matching <see cref="Admin"/> entities by tenant ID.</returns>
    public override Expression<Func<global::Identity.Domain.Entities.User, bool>> ToExpression() => a => a.TenantId == _tenantId;
}
