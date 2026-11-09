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
/// Search admins by username, first name, last name, or email without depending on the database's
/// default collation for case-insensitive matching. Optional email aliases support equivalent
/// Unicode and ASCII IDNA domain forms for a complete email query.
/// </summary>
public sealed class AdminSearchSpec : Specification<Admin>
{
    private readonly string _search;
    private readonly string? _emailSearchAlias1;
    private readonly string? _emailSearchAlias2;

    public AdminSearchSpec(string search, IReadOnlyList<string>? emailSearchAliases = null)
    {
        _search = search.ToLowerInvariant();
        var aliases =
            emailSearchAliases
                ?.Where(alias => !string.IsNullOrWhiteSpace(alias))
                .Take(2)
                .Select(alias => alias.ToLowerInvariant())
                .ToArray()
            ?? [];
        _emailSearchAlias1 = aliases.ElementAtOrDefault(0);
        _emailSearchAlias2 = aliases.ElementAtOrDefault(1);
    }

    public override Expression<Func<Admin, bool>> ToExpression() =>
        a =>
            a.Username.ToLower().Contains(_search)
            || (a.FirstName != null && a.FirstName.ToLower().Contains(_search))
            || (a.LastName != null && a.LastName.ToLower().Contains(_search))
            || a.Email.ToLower().Contains(_search)
            || (_emailSearchAlias1 != null && a.Email.ToLower() == _emailSearchAlias1)
            || (_emailSearchAlias2 != null && a.Email.ToLower() == _emailSearchAlias2);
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
