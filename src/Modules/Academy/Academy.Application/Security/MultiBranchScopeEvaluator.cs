using Core.Application.Abstractions;

namespace Academy.Application.Security;

/// <summary>
/// Server-authoritative evaluator for multi-branch and operational organizational scopes.
/// Enforces the SCRIPE architectural rules:
/// 1. A staff member has exactly ONE home employment branch in HRMS, but may be granted
///    explicit scoped access to additional operational branches in Academy Operations.
/// 2. Employment home branch is employment truth, not an automatic blanket grant without operational permissions.
/// 3. Cross-tenant access is strictly rejected fail-closed (preventing horizontal IDOR).
/// 4. No caller-supplied boolean flags (e.g. isSupervisorOrDirector) are permitted; supervisory
///    authority is derived server-side from Identity PBAC grants.
/// </summary>
public static class MultiBranchScopeEvaluator
{
    /// <summary>
    /// Checks whether the user has tenant-wide administrative or directorial authority
    /// that grants access to all branches within the specified tenant.
    /// </summary>
    public static bool HasTenantWideBranchAccess(ICurrentUser user, Guid targetTenantId)
    {
        if (targetTenantId == Guid.Empty || !user.CanAccessTenant(targetTenantId))
        {
            return false;
        }

        // System Protected Admin / Super Admin / Tenant Admin authority
        if (user.IsSystemProtectedAdmin ||
            user.IsSuperAdmin ||
            (user.IsAdmin && user.CanAccessTenant(targetTenantId)) ||
            user.HasRole("TENANT_SUPER_ADMIN") ||
            user.HasRole("TenantAdmin") ||
            user.HasRole("PlatformSuperAdmin") ||
            user.HasRole("TENANT_ADMIN") ||
            user.HasRole("TENANT_OWNER") ||
            user.HasRole(AcademyRoleTemplateCatalog.TenantOwner) ||
            user.HasRole("AcademyDirector") ||
            user.HasRole(AcademyRoleTemplateCatalog.AcademyDirector) ||
            user.HasRole("ACADEMY_DIRECTOR"))
        {
            return true;
        }

        // Explicit permission scope override: if user has a permission scope indicating all_branches or own_tenant
        if (user.PermissionScopes != null)
        {
            foreach (var (perm, scope) in user.PermissionScopes)
            {
                if (perm.StartsWith("academy-", StringComparison.OrdinalIgnoreCase) &&
                    (string.Equals(scope, "all_branches", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(scope, "own_tenant", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(scope, "all_tenants", StringComparison.OrdinalIgnoreCase)))
                {
                    if (user.HasPermission(perm))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Evaluates whether an actor has authority to operate on an Academy resource located at targetBranchId
    /// within targetTenantId.
    /// </summary>
    /// <param name="user">The authenticated caller's identity context.</param>
    /// <param name="targetTenantId">The tenant ID owning the resource.</param>
    /// <param name="targetBranchId">The branch ID of the operational target.</param>
    /// <param name="staffHomeBranchId">The staff member's canonical HRMS employment home branch (if staff).</param>
    /// <param name="explicitBranchGrants">Server-resolved operational branch grants for this actor.</param>
    /// <returns>True if access is authorized; false if denied.</returns>
    public static bool CanAccessBranch(
        ICurrentUser user,
        Guid targetTenantId,
        Guid targetBranchId,
        Guid? staffHomeBranchId = null,
        IEnumerable<Guid>? explicitBranchGrants = null)
    {
        // 0. Boundary fail-closed check for empty/uninitialized identifiers
        if (targetTenantId == Guid.Empty || targetBranchId == Guid.Empty)
        {
            return false;
        }

        // 1. Cross-tenant fail-closed check (enforced strictly, preventing tenant leak)
        if (!user.CanAccessTenant(targetTenantId))
        {
            return false;
        }

        // 2. System Protected Admin / Super Admin / Tenant Admin / Director authority
        if (HasTenantWideBranchAccess(user, targetTenantId))
        {
            return true;
        }

        // 4. Explicit operational branch grants
        if (explicitBranchGrants != null)
        {
            foreach (var grant in explicitBranchGrants)
            {
                if (grant != Guid.Empty && grant == targetBranchId)
                {
                    return true;
                }
            }
        }

        // 5. User's claim branch_id matches targetBranchId
        var userBranchClaim = user.GetClaim("branch_id");
        if (!string.IsNullOrWhiteSpace(userBranchClaim) &&
            Guid.TryParse(userBranchClaim, out var claimBranchId) &&
            claimBranchId == targetBranchId)
        {
            return true;
        }

        // 6. Canonical HRMS employment home branch:
        // Must match target branch AND user must possess operational branch delivery/view permission.
        // Employment at a branch without Academy delivery permissions does NOT grant operational access.
        if (staffHomeBranchId.HasValue && staffHomeBranchId.Value != Guid.Empty && staffHomeBranchId.Value == targetBranchId)
        {
            var hasBranchDeliveryPermission =
                user.HasPermission("academy-sessions.view") ||
                user.HasPermission("academy-sessions.create") ||
                user.HasPermission("academy-groups.view") ||
                user.HasPermission("academy-attendance.view") ||
                user.HasPermission("academy-attendance.record");

            if (hasBranchDeliveryPermission)
            {
                return true;
            }
        }

        // 7. Unassigned branch access is strictly rejected fail-closed
        return false;
    }

    /// <summary>
    /// Evaluates whether an actor has authority to operate on a training group or session roster.
    /// Supervisory authority (Head Coach, Academy Director, Admin) is evaluated strictly via server-side PBAC.
    /// Delivery coaches are restricted to groups where they have a validated assignment.
    /// Cross-tenant access is strictly rejected fail-closed.
    /// </summary>
    public static bool CanCoachAccessGroup(
        ICurrentUser user,
        Guid targetTenantId,
        Guid targetGroupId,
        IEnumerable<Guid>? coachAssignedGroupIds)
    {
        // 0. Boundary checks
        if (targetTenantId == Guid.Empty || targetGroupId == Guid.Empty)
        {
            return false;
        }

        // 1. Cross-tenant isolation
        if (!user.CanAccessTenant(targetTenantId))
        {
            return false;
        }

        // 2. Server-authoritative supervisory bypass derived from PBAC grants (never caller booleans)
        var isSupervisor = user.HasPermission("academy-groups.manage") ||
                           user.HasPermission("academy-programs.manage") ||
                           user.HasPermission("academy-trials.review");

        if (isSupervisor)
        {
            return true;
        }

        // 3. Assigned coach verification
        if (coachAssignedGroupIds != null)
        {
            foreach (var groupId in coachAssignedGroupIds)
            {
                if (groupId != Guid.Empty && groupId == targetGroupId)
                {
                    return user.HasPermission("academy-groups.view") ||
                           user.HasPermission("academy-attendance.record") ||
                           user.HasPermission("academy-sessions.view");
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Evaluates whether an actor has authority to access an athlete record.
    /// Delivery coaches are restricted to athletes enrolled in groups assigned to that coach.
    /// Safeguarding officers and intake supervisors have server-verified PBAC authority.
    /// Cross-tenant access is strictly rejected fail-closed (preventing horizontal IDOR).
    /// </summary>
    public static bool CanCoachAccessAthlete(
        ICurrentUser user,
        Guid targetTenantId,
        Guid targetAthleteId,
        IEnumerable<Guid>? coachAssignedAthleteIds)
    {
        // 0. Boundary checks
        if (targetTenantId == Guid.Empty || targetAthleteId == Guid.Empty)
        {
            return false;
        }

        // 1. Cross-tenant isolation
        if (!user.CanAccessTenant(targetTenantId))
        {
            return false;
        }

        // 2. Server-authoritative supervisory/safeguarding bypass derived from PBAC grants
        var isSupervisorOrSafeguarding = user.HasPermission("academy-enrollments.manage") ||
                                       user.HasPermission("academy-safeguarding.view") ||
                                       user.HasPermission("compliance.dsr.view") ||
                                       user.HasPermission("academy-trials.review");

        if (isSupervisorOrSafeguarding)
        {
            return true;
        }

        // 3. Assigned delivery coach verification
        if (coachAssignedAthleteIds != null)
        {
            foreach (var athleteId in coachAssignedAthleteIds)
            {
                if (athleteId != Guid.Empty && athleteId == targetAthleteId)
                {
                    return user.HasPermission("academy-attendance.record") ||
                           user.HasPermission("academy-attendance.view") ||
                           user.HasPermission("academy-assessments.record");
                }
            }
        }

        return false;
    }
}
