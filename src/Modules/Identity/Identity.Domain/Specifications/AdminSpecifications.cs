using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

// ─── Tenant Scoping ─────────────────────────────────────────────

/// <summary>
/// Filters admins by tenant ID.
/// Replaces: .Where(a => a.TenantId == tenantId)
/// </summary>
public sealed class AdminByTenantSpec : Specification<Admin>
{
    private readonly Guid? _tenantId;

    public AdminByTenantSpec(Guid? tenantId) => _tenantId = tenantId;

    public override Expression<Func<Admin, bool>> ToExpression() => a => a.TenantId == _tenantId;
}

/// <summary>
/// Filters admins by a set of accessible tenant IDs.
/// Replaces: .Where(a => a.TenantId.HasValue && tenantIds.Contains(a.TenantId.Value))
/// </summary>
public sealed class AdminByTenantScopeSpec : Specification<Admin>
{
    private readonly HashSet<Guid> _tenantIds;

    public AdminByTenantScopeSpec(IEnumerable<Guid> tenantIds) =>
        _tenantIds = tenantIds.ToHashSet();

    public override Expression<Func<Admin, bool>> ToExpression() =>
        a => a.TenantId.HasValue && _tenantIds.Contains(a.TenantId.Value);
}

// ─── Search ─────────────────────────────────────────────────────

/// <summary>
/// Search admins by username, first name, last name, or email.
/// </summary>
public sealed class AdminSearchSpec : Specification<Admin>
{
    private readonly string _search;

    public AdminSearchSpec(string search) => _search = search.ToLowerInvariant();

    public override Expression<Func<Admin, bool>> ToExpression() =>
        a =>
            a.Username.Contains(_search, StringComparison.OrdinalIgnoreCase)
            || (a.FirstName != null && a.FirstName.Contains(_search, StringComparison.OrdinalIgnoreCase))
            || (a.LastName != null && a.LastName.Contains(_search, StringComparison.OrdinalIgnoreCase))
            || (a.Email != null && a.Email.Contains(_search, StringComparison.OrdinalIgnoreCase));
}

// ─── Status ─────────────────────────────────────────────────────

/// <summary>
/// Filters admins by active/blocked status.
/// </summary>
public sealed class AdminStatusSpec : Specification<Admin>
{
    private readonly bool _isActive;

    public AdminStatusSpec(bool isActive) => _isActive = isActive;

    public override Expression<Func<Admin, bool>> ToExpression() => a => a.IsActive == _isActive;
}

/// <summary>
/// Filters admins that are system-level super admins (IsSuperAdmin AND TenantId is null).
/// Replaces: .Where(a => a.IsSuperAdmin && a.TenantId == null)
/// </summary>
public sealed class SystemAdminSpec : Specification<Admin>
{
    public override Expression<Func<Admin, bool>> ToExpression() =>
        a => a.IsSuperAdmin && a.TenantId == null;
}

/// <summary>
/// Filters admins that have at least one active, non-deleted super admin role.
/// Replaces: .Where(a => a.AdminRoles.Any(ar => !ar.IsDeleted && ar.Role != null && ar.Role.IsTenantSuperAdmin))
/// </summary>
public sealed class AdminWithSuperAdminRoleSpec : Specification<Admin>
{
    public override Expression<Func<Admin, bool>> ToExpression() =>
        a => a.AdminRoles.Any(ar => !ar.IsDeleted && ar.Role != null && ar.Role.IsTenantSuperAdmin);
}
