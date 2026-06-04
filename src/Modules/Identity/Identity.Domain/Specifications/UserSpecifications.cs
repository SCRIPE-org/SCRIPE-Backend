using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

// ─── User Scoping ───────────────────────────────────────────────

/// <summary>
/// Filters users by a set of accessible tenant IDs.
/// Replaces: .Where(u => tenantIds.Contains(u.TenantId))
/// </summary>
public sealed class UserByTenantScopeSpec : Specification<User>
{
    private readonly HashSet<Guid> _tenantIds;

    public UserByTenantScopeSpec(IEnumerable<Guid> tenantIds) => _tenantIds = tenantIds.ToHashSet();

    public override Expression<Func<User, bool>> ToExpression() =>
        u => _tenantIds.Contains(u.TenantId);
}

/// <summary>
/// Filters users by a specific tenant ID.
/// Replaces: .Where(u => u.TenantId == tenantId)
/// </summary>
public sealed class UserByTenantSpec : Specification<User>
{
    private readonly Guid _tenantId;

    public UserByTenantSpec(Guid tenantId) => _tenantId = tenantId;

    public override Expression<Func<User, bool>> ToExpression() => u => u.TenantId == _tenantId;
}

// ─── Search ─────────────────────────────────────────────────────

/// <summary>
/// Search users by username, first name, last name, or email.
/// </summary>
public sealed class UserSearchSpec : Specification<User>
{
    private readonly string _search;

    public UserSearchSpec(string search) => _search = search.ToLowerInvariant();

    public override Expression<Func<User, bool>> ToExpression() =>
        u =>
            u.Username.Contains(_search, StringComparison.OrdinalIgnoreCase)
            || (u.FirstName != null && u.FirstName.Contains(_search, StringComparison.OrdinalIgnoreCase))
            || (u.LastName != null && u.LastName.Contains(_search, StringComparison.OrdinalIgnoreCase))
            || (u.Email != null && u.Email.Contains(_search, StringComparison.OrdinalIgnoreCase));
}

// ─── Status ─────────────────────────────────────────────────────

/// <summary>
/// Filters users by active/blocked status.
/// </summary>
public sealed class UserStatusSpec : Specification<User>
{
    private readonly bool _isActive;

    public UserStatusSpec(bool isActive) => _isActive = isActive;

    public override Expression<Func<User, bool>> ToExpression() => u => u.IsActive == _isActive;
}
