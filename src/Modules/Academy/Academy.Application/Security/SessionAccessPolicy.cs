using Core.Application.Abstractions;

namespace Academy.Application.Security;

/// <summary>Session access combines the actual permission, effective tenant, branch and HRMS assignment.</summary>
public static class SessionAccessPolicy
{
    public const string View = "academy-sessions.view";
    public const string ViewAll = "academy-sessions.view-all";
    public const string Create = "academy-sessions.create";
    public const string Update = "academy-sessions.update";
    public const string Cancel = "academy-sessions.cancel";

    public static bool CanAccess(
        ICurrentUser user,
        Guid tenant,
        Guid branch,
        string permission,
        bool assigned
    )
    {
        if (
            tenant == Guid.Empty
            || branch == Guid.Empty
            || user.TenantId != tenant
            || !user.HasPermission(permission)
        )
            return false;

        if (user.IsSystemProtectedAdmin)
            return true;

        if (!user.Id.HasValue || user.Id == Guid.Empty)
            return false;

        return GetScope(user, permission).Allows(branch, assigned);
    }

    public static SessionPermissionScope GetScope(
        ICurrentUser user,
        string permission,
        string? unassignedPermission = null
    )
    {
        if (user.IsSystemProtectedAdmin)
            return new(true, null, false, false);

        if (!user.Id.HasValue || user.Id == Guid.Empty || !user.HasPermission(permission))
            return new(false, null, true, false);

        var scope = user.PermissionScopes?.GetValueOrDefault(permission);
        var allBranches = scope is "all_branches" or "all_tenants";
        var tenantWide = allBranches || scope is "own_tenant" or "hierarchy";
        var assignmentOnly = scope == "own";
        if (permission == View || unassignedPermission is not null)
        {
            var expansionPermission = unassignedPermission ?? ViewAll;
            var unassignedScope = user.PermissionScopes?.GetValueOrDefault(expansionPermission);
            assignmentOnly |=
                !user.HasPermission(expansionPermission)
                || string.Equals(unassignedScope, "own", StringComparison.OrdinalIgnoreCase);
        }

        // Null ScopeOverride on an assigned coach permission still grants access to explicitly assigned sessions/branches.
        var assignmentGrantsBranch = scope is null or "own" or "own_tenant" or "hierarchy";
        return new(tenantWide, null, assignmentOnly, assignmentGrantsBranch);
    }
}

public readonly record struct SessionPermissionScope(
    bool AllBranches,
    Guid? BranchId,
    bool AssignmentOnly,
    bool AssignmentGrantsBranch
)
{
    public bool Allows(Guid branch, bool assigned) =>
        (!AssignmentOnly || assigned)
        && (
            AllBranches
            || BranchId == branch
            || (BranchId is null && AssignmentGrantsBranch && assigned)
        );
}
