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
/// Search users by username, first name, last name, or email without depending on the database's
/// default collation for case-insensitive matching. Optional email aliases support equivalent
/// Unicode and ASCII IDNA domain forms for a complete email query.
/// </summary>
public sealed class UserSearchSpec : Specification<User>
{
    private readonly string _search;
    private readonly string? _emailSearchAlias1;
    private readonly string? _emailSearchAlias2;

    public UserSearchSpec(string search, IReadOnlyList<string>? emailSearchAliases = null)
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

    public override Expression<Func<User, bool>> ToExpression() =>
        u =>
            u.Username.ToLower().Contains(_search)
            || (u.FirstName != null && u.FirstName.ToLower().Contains(_search))
            || (u.LastName != null && u.LastName.ToLower().Contains(_search))
            || (
                u.Email != null
                && (
                    u.Email.ToLower().Contains(_search)
                    || (_emailSearchAlias1 != null && u.Email.ToLower() == _emailSearchAlias1)
                    || (_emailSearchAlias2 != null && u.Email.ToLower() == _emailSearchAlias2)
                )
            );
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
