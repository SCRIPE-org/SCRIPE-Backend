using Core.Application.Abstractions;
using DomainUser = Identity.Domain.Entities.User;

namespace Identity.Application.Commands.User;

/// <summary>
/// Enforces tenant scope for operations that mutate an operator's shared account.
/// </summary>
public static class UserMutationScopeGuard
{
    /// <summary>
    /// A role mutation may only affect the tenant whose data the caller is permitted to manage.
    /// A broad permission scope never replaces the current user's tenant-access boundary.
    /// </summary>
    public static bool CanMutateRoleTenant(
        ICurrentUser currentUser,
        Guid? roleTenantId,
        IReadOnlyCollection<Guid>? accessibleTenantIds
    )
    {
        ArgumentNullException.ThrowIfNull(currentUser);

        if (currentUser.IsSystemProtectedUser)
        {
            return true;
        }

        if (!currentUser.CanAccessTenant(roleTenantId))
        {
            return false;
        }

        return accessibleTenantIds is null
            ? true
            : roleTenantId.HasValue && accessibleTenantIds.Contains(roleTenantId.Value);
    }

    /// <summary>
    /// A scoped caller may mutate an account only when every assigned tenant membership
    /// belongs to the caller's accessible tenant set. A null scope is platform-wide;
    /// an empty scope grants access to no account.
    /// </summary>
    public static bool CanMutateAccount(
        DomainUser user,
        IReadOnlyCollection<Guid>? accessibleTenantIds
    )
    {
        ArgumentNullException.ThrowIfNull(user);

        if (accessibleTenantIds is null)
        {
            return true;
        }

        if (accessibleTenantIds.Count == 0 || !user.TenantId.HasValue)
        {
            return false;
        }

        // Role-free tenant accounts still belong to their home tenant.
        if (user.UserRoles.Count == 0)
        {
            return accessibleTenantIds.Contains(user.TenantId.Value);
        }

        // A global or foreign tenant role makes the account shared beyond this scope.
        if (user.UserRoles.Any(role => !role.TenantId.HasValue))
        {
            return false;
        }

        var accountTenantIds = user
            .UserRoles.Where(role => role.TenantId.HasValue)
            .Select(role => role.TenantId!.Value)
            .ToHashSet();

        accountTenantIds.Add(user.TenantId.Value);

        return accountTenantIds.Count > 0 && accountTenantIds.All(accessibleTenantIds.Contains);
    }
}
