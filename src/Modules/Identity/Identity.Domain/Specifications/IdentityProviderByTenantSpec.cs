using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="IdentityProvider"/> entities by tenant ID.
/// </summary>
public sealed class IdentityProviderByTenantSpec : Specification<IdentityProvider>
{
    private readonly Guid? _tenantId;

    /// <summary>
    /// Initializes a new instance of <see cref="IdentityProviderByTenantSpec"/>.
    /// </summary>
    /// <param name="tenantId">The tenant identifier to filter by, or null for platform-level providers.</param>
    public IdentityProviderByTenantSpec(Guid? tenantId) => _tenantId = tenantId;

    /// <summary>
    /// Builds the predicate expression matching identity providers for the configured tenant.
    /// </summary>
    /// <returns>An expression matching <see cref="IdentityProvider"/> entities by tenant ID.</returns>
    public override Expression<Func<IdentityProvider, bool>> ToExpression() =>
        p => p.TenantId == _tenantId;
}
