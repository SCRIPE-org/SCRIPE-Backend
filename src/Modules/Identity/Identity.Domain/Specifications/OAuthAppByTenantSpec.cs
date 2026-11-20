using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="OAuthApplication"/> entities by tenant ID.
/// </summary>
public sealed class OAuthAppByTenantSpec : Specification<OAuthApplication>
{
    private readonly Guid? _tenantId;

    /// <summary>
    /// Initializes a new instance of <see cref="OAuthAppByTenantSpec"/>.
    /// </summary>
    /// <param name="tenantId">The tenant identifier to filter by, or null for platform-level applications.</param>
    public OAuthAppByTenantSpec(Guid? tenantId) => _tenantId = tenantId;

    /// <summary>
    /// Builds the predicate expression matching OAuth applications for the configured tenant.
    /// </summary>
    /// <returns>An expression matching <see cref="OAuthApplication"/> entities by tenant ID.</returns>
    public override Expression<Func<OAuthApplication, bool>> ToExpression() =>
        a => a.TenantId == _tenantId;
}
