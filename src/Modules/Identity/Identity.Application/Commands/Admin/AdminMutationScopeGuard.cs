using AdminEntity = Identity.Domain.Entities.Admin;
using Core.Application.Abstractions;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Enforces tenant scope for operations that mutate an administrator's shared account.
/// </summary>
public static class AdminMutationScopeGuard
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

        if (currentUser.IsSystemProtectedAdmin)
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
        AdminEntity admin,
        IReadOnlyCollection<Guid>? accessibleTenantIds
    )
    {
        ArgumentNullException.ThrowIfNull(admin);

        if (accessibleTenantIds is null)
        {
            return true;
        }

        if (accessibleTenantIds.Count == 0 || !admin.TenantId.HasValue)
        {
            return false;
        }

        // Role-free tenant accounts still belong to their home tenant.
        if (admin.AdminRoles.Count == 0)
        {
            return accessibleTenantIds.Contains(admin.TenantId.Value);
        }

        // A global or foreign tenant role makes the account shared beyond this scope.
        if (admin.AdminRoles.Any(role => !role.TenantId.HasValue))
        {
            return false;
        }

        var accountTenantIds = admin.AdminRoles
            .Where(role => role.TenantId.HasValue)
            .Select(role => role.TenantId!.Value)
            .ToHashSet();

        accountTenantIds.Add(admin.TenantId.Value);

        return accountTenantIds.Count > 0
            && accountTenantIds.All(accessibleTenantIds.Contains);
    }
}
