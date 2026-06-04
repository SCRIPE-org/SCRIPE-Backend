using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

// ─── Tenant Scoping ─────────────────────────────────────────────

/// <summary>
/// Filters roles by tenant ID.
/// Replaces: .Where(r => r.TenantId == tenantId)
/// </summary>
public sealed class RoleByTenantSpec : Specification<Role>
{
    private readonly Guid _tenantId;

    public RoleByTenantSpec(Guid tenantId) => _tenantId = tenantId;

    public override Expression<Func<Role, bool>> ToExpression() => r => r.TenantId == _tenantId;
}

/// <summary>
/// Filters system-level roles (no tenant).
/// Replaces: .Where(r => r.TenantId == null)
/// </summary>
public sealed class SystemRoleSpec : Specification<Role>
{
    public override Expression<Func<Role, bool>> ToExpression() => r => r.TenantId == null;
}

// ─── Search ─────────────────────────────────────────────────────

/// <summary>
/// Search roles by name (EN/AR), code, or description.
/// </summary>
public sealed class RoleSearchSpec : Specification<Role>
{
    private readonly string _search;

    public RoleSearchSpec(string search) => _search = search.ToLowerInvariant();

    public override Expression<Func<Role, bool>> ToExpression() =>
        r =>
            r.NameEn.Contains(_search, StringComparison.OrdinalIgnoreCase)
            || r.NameAr.Contains(_search, StringComparison.OrdinalIgnoreCase)
            || r.Code.Contains(_search, StringComparison.OrdinalIgnoreCase)
            || (r.DescriptionEn != null && r.DescriptionEn.Contains(_search, StringComparison.OrdinalIgnoreCase));
}

// ─── RolePermission ─────────────────────────────────────────────

/// <summary>
/// Filters role permissions by role ID.
/// Replaces: .Where(rp => rp.RoleId == roleId)
/// </summary>
public sealed class RolePermissionByRoleSpec : Specification<RolePermission>
{
    private readonly Guid _roleId;

    public RolePermissionByRoleSpec(Guid roleId) => _roleId = roleId;

    public override Expression<Func<RolePermission, bool>> ToExpression() =>
        rp => rp.RoleId == _roleId;
}

/// <summary>
/// Filters role permissions that are not soft-deleted.
/// Replaces: .Where(rp => !rp.IsDeleted)
/// </summary>
public sealed class ActiveRolePermissionSpec : Specification<RolePermission>
{
    public override Expression<Func<RolePermission, bool>> ToExpression() => rp => !rp.IsDeleted;
}
