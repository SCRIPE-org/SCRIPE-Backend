using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="TenantMenuOverride"/> entities for a specific admin (user scope).
/// </summary>
public sealed class MenuOverrideByUserScopeSpec : Specification<TenantMenuOverride>
{
    private readonly Guid _adminId;
    private readonly Guid? _tenantId;

    /// <summary>
    /// Initializes a new instance of <see cref="MenuOverrideByUserScopeSpec"/>.
    /// </summary>
    /// <param name="adminId">The admin identifier to match.</param>
    /// <param name="tenantId">The effective tenant identifier isolating personal overrides.</param>
    public MenuOverrideByUserScopeSpec(Guid adminId, Guid? tenantId = null)
    {
        _adminId = adminId;
        _tenantId = tenantId;
    }

    /// <summary>
    /// Builds the predicate expression matching non-deleted user-scoped overrides for the specified admin and tenant context.
    /// </summary>
    /// <returns>An expression matching user-scoped <see cref="TenantMenuOverride"/> entities.</returns>
    public override Expression<Func<TenantMenuOverride, bool>> ToExpression() =>
        o =>
            o.AdminId == _adminId
            && o.Scope == MenuOverrideScope.User
            && !o.IsDeleted
            && (_tenantId.HasValue ? o.TenantId == _tenantId : !o.TenantId.HasValue);
}
