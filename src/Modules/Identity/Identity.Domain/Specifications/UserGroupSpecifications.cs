using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

// ─── Tenant Scoping ─────────────────────────────────────────────

/// <summary>
/// Filters user groups by tenant ID.
/// Replaces: .Where(g => g.TenantId == tenantId)
/// </summary>
public sealed class UserGroupByTenantSpec : Specification<UserGroup>
{
    private readonly Guid? _tenantId;

    public UserGroupByTenantSpec(Guid? tenantId) => _tenantId = tenantId;

    public override Expression<Func<UserGroup, bool>> ToExpression() =>
        g => g.TenantId == _tenantId;
}

/// <summary>
/// Filters user groups by a set of accessible tenant IDs.
/// Replaces: .Where(g => g.TenantId.HasValue && tenantIds.Contains(g.TenantId.Value))
/// </summary>
public sealed class UserGroupByTenantScopeSpec : Specification<UserGroup>
{
    private readonly HashSet<Guid> _tenantIds;

    public UserGroupByTenantScopeSpec(IEnumerable<Guid> tenantIds) =>
        _tenantIds = tenantIds.ToHashSet();

    public override Expression<Func<UserGroup, bool>> ToExpression() =>
        g => g.TenantId.HasValue && _tenantIds.Contains(g.TenantId.Value);
}

// ─── Search ─────────────────────────────────────────────────────

/// <summary>
/// Search user groups by name (EN/AR), code, or description (EN/AR).
/// </summary>
public sealed class UserGroupSearchSpec : Specification<UserGroup>
{
    private readonly string _search;

    public UserGroupSearchSpec(string search) => _search = search.ToLowerInvariant();

    public override Expression<Func<UserGroup, bool>> ToExpression() =>
        g =>
            g.NameEn.Contains(_search, StringComparison.OrdinalIgnoreCase)
            || g.NameAr.Contains(_search, StringComparison.OrdinalIgnoreCase)
            || g.Code.Contains(_search, StringComparison.OrdinalIgnoreCase)
            || (g.DescriptionEn != null && g.DescriptionEn.Contains(_search, StringComparison.OrdinalIgnoreCase))
            || (g.DescriptionAr != null && g.DescriptionAr.Contains(_search, StringComparison.OrdinalIgnoreCase));
}

// ─── Status ─────────────────────────────────────────────────────

/// <summary>
/// Filters user groups by active status.
/// </summary>
public sealed class UserGroupStatusSpec : Specification<UserGroup>
{
    private readonly bool _isActive;

    public UserGroupStatusSpec(bool isActive) => _isActive = isActive;

    public override Expression<Func<UserGroup, bool>> ToExpression() =>
        g => g.IsActive == _isActive;
}
