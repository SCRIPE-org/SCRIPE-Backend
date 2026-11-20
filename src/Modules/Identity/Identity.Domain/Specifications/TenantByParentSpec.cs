using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="Tenant"/> entities by parent tenant ID.
/// </summary>
public sealed class TenantByParentSpec : Specification<Tenant>
{
    private readonly Guid? _parentTenantId;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantByParentSpec"/>.
    /// </summary>
    /// <param name="parentTenantId">The parent tenant identifier, or null for root tenants.</param>
    public TenantByParentSpec(Guid? parentTenantId) => _parentTenantId = parentTenantId;

    /// <summary>
    /// Builds the predicate expression matching child tenants of the specified parent.
    /// </summary>
    /// <returns>An expression matching <see cref="Tenant"/> entities by parent tenant ID.</returns>
    public override Expression<Func<Tenant, bool>> ToExpression() =>
        t => t.ParentTenantId == _parentTenantId;
}
