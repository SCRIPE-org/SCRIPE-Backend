using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

// ─── AdminRole ──────────────────────────────────────────────────

/// <summary>
/// Filters admin roles that are active, not deleted, and not expired.
/// Replaces: .Where(ar => ar.IsActive && !ar.IsDeleted && (!ar.ExpiresAt.HasValue || ar.ExpiresAt.Value > now))
/// </summary>
public sealed class ActiveAdminRoleSpec : Specification<AdminRole>
{
    private readonly DateTime _now;

    public ActiveAdminRoleSpec(DateTime? now = null) => _now = now ?? DateTime.UtcNow;

    public override Expression<Func<AdminRole, bool>> ToExpression() =>
        ar => ar.IsActive && !ar.IsDeleted && (!ar.ExpiresAt.HasValue || ar.ExpiresAt.Value > _now);
}

/// <summary>
/// Filters admin roles by admin ID.
/// Replaces: .Where(ar => ar.AdminId == adminId)
/// </summary>
public sealed class AdminRoleByAdminSpec : Specification<AdminRole>
{
    private readonly Guid _adminId;

    public AdminRoleByAdminSpec(Guid adminId) => _adminId = adminId;

    public override Expression<Func<AdminRole, bool>> ToExpression() =>
        ar => ar.AdminId == _adminId;
}

/// <summary>
/// Filters admin roles by role ID.
/// Replaces: .Where(ar => ar.RoleId == roleId)
/// </summary>
public sealed class AdminRoleByRoleSpec : Specification<AdminRole>
{
    private readonly Guid _roleId;

    public AdminRoleByRoleSpec(Guid roleId) => _roleId = roleId;

    public override Expression<Func<AdminRole, bool>> ToExpression() => ar => ar.RoleId == _roleId;
}

/// <summary>
/// Filters admin roles excluding a specific role.
/// Replaces: .Where(ar => !ar.IsDeleted && ar.RoleId != roleId)
/// </summary>
public sealed class AdminRoleExcludingRoleSpec : Specification<AdminRole>
{
    private readonly Guid _excludedRoleId;

    public AdminRoleExcludingRoleSpec(Guid excludedRoleId) => _excludedRoleId = excludedRoleId;

    public override Expression<Func<AdminRole, bool>> ToExpression() =>
        ar => !ar.IsDeleted && ar.RoleId != _excludedRoleId;
}

// ─── TenantPermission ───────────────────────────────────────────

/// <summary>
/// Filters tenant permissions by tenant ID.
/// Replaces: .Where(tp => tp.TenantId == tenantId)
/// </summary>
public sealed class TenantPermissionByTenantSpec : Specification<TenantPermission>
{
    private readonly Guid _tenantId;

    public TenantPermissionByTenantSpec(Guid tenantId) => _tenantId = tenantId;

    public override Expression<Func<TenantPermission, bool>> ToExpression() =>
        tp => tp.TenantId == _tenantId;
}

/// <summary>
/// Filters tenant permissions by permission ID.
/// Replaces: .Where(tp => tp.PermissionId == permissionId)
/// </summary>
public sealed class TenantPermissionByPermissionSpec : Specification<TenantPermission>
{
    private readonly Guid _permissionId;

    public TenantPermissionByPermissionSpec(Guid permissionId) => _permissionId = permissionId;

    public override Expression<Func<TenantPermission, bool>> ToExpression() =>
        tp => tp.PermissionId == _permissionId;
}

// ─── TenantMenuOverride ─────────────────────────────────────────

/// <summary>
/// Filters menu overrides for tenant scope on a specific menu item.
/// Replaces: .Where(o => o.MenuItemId == menuItemId && o.Scope == MenuOverrideScope.Tenant && !o.IsDeleted)
/// </summary>
public sealed class MenuOverrideByTenantScopeSpec : Specification<TenantMenuOverride>
{
    private readonly Guid _menuItemId;

    public MenuOverrideByTenantScopeSpec(Guid menuItemId) => _menuItemId = menuItemId;

    public override Expression<Func<TenantMenuOverride, bool>> ToExpression() =>
        o => o.MenuItemId == _menuItemId && o.Scope == MenuOverrideScope.Tenant && !o.IsDeleted;
}

/// <summary>
/// Filters menu overrides for a specific admin (user scope).
/// Replaces: .Where(o => o.AdminId == adminId && o.Scope == MenuOverrideScope.User && !o.IsDeleted)
/// </summary>
public sealed class MenuOverrideByUserScopeSpec : Specification<TenantMenuOverride>
{
    private readonly Guid _adminId;

    public MenuOverrideByUserScopeSpec(Guid adminId) => _adminId = adminId;

    public override Expression<Func<TenantMenuOverride, bool>> ToExpression() =>
        o => o.AdminId == _adminId && o.Scope == MenuOverrideScope.User && !o.IsDeleted;
}
