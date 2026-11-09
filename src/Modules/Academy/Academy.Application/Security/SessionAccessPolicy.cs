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

    public static bool CanAccess(ICurrentUser user, Guid tenant, Guid branch, string permission, bool assigned)
    {
        if (tenant == Guid.Empty || branch == Guid.Empty || user.TenantId != tenant || !user.HasPermission(permission))
            return false;

        if (user.IsSystemProtectedAdmin)
            return true;

        return GetScope(user, permission).Allows(branch, assigned);
    }

    public static SessionPermissionScope GetScope(ICurrentUser user, string permission, string? unassignedPermission = null)
    {
        var scope = user.PermissionScopes?.GetValueOrDefault(permission);
        if (user.IsSystemProtectedAdmin)
            return new(true, null, false, false);
        var branchClaimValue = user.GetClaim("branch_id");
        var branchClaim = Guid.TryParse(branchClaimValue, out var branch) && branch != Guid.Empty
            ? branch : (Guid?)null;
        if (!string.IsNullOrWhiteSpace(branchClaimValue) && branchClaim is null)
            return new(false, null, true, false);

        var allBranches = scope is "all_branches" or "all_tenants";
        var tenantWide = allBranches || (scope is "own_tenant" or "hierarchy" && branchClaim is null);
        var assignmentOnly = scope == "own";
        if (permission == View || unassignedPermission is not null)
        {
            var expansionPermission = unassignedPermission ?? ViewAll;
            var unassignedScope = user.PermissionScopes?.GetValueOrDefault(expansionPermission);
            assignmentOnly |= !user.HasPermission(expansionPermission) || unassignedScope == "own"
                || (unassignedScope is null && branchClaim is null);
            if (!assignmentOnly && branchClaim.HasValue && unassignedScope is not ("all_branches" or "all_tenants"))
            {
                allBranches = false;
                tenantWide = false;
            }
        }

        // A tenant grant does not expand a branch claim. Only an explicit all-branch scope can do so.
        return new(tenantWide, allBranches ? null : branchClaim, assignmentOnly, scope == "own");
    }
}

public readonly record struct SessionPermissionScope(
    bool AllBranches, Guid? BranchId, bool AssignmentOnly, bool AssignmentGrantsBranch)
{
    public bool Allows(Guid branch, bool assigned) =>
        (!AssignmentOnly || assigned) &&
        (AllBranches || BranchId == branch || (BranchId is null && AssignmentGrantsBranch && assigned));
}
