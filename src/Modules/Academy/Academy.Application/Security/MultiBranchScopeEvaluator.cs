using Core.Application.Abstractions;

namespace Academy.Application.Security;

/// <summary>
/// Server-authoritative evaluator for multi-branch organizational scopes.
/// Enforces the SCRIPE architectural rule:
/// A staff member has exactly ONE home employment branch in HRMS, but may be granted
/// explicit scoped access to additional operational branches in Academy Operations.
/// Operations on ungranted branches are rejected fail-closed.
/// Cross-tenant operations are strictly rejected.
/// </summary>
public static class MultiBranchScopeEvaluator
{
    /// <summary>
    /// Evaluates whether an actor has authority to operate on a resource located at targetBranchId
    /// within targetTenantId.
    /// </summary>
    /// <param name="user">The authenticated caller's identity context.</param>
    /// <param name="staffHomeBranchId">The staff member's canonical HRMS employment home branch (if staff).</param>
    /// <param name="explicitBranchGrants">Explicitly granted branch IDs for this actor.</param>
    /// <param name="targetTenantId">The tenant ID owning the resource.</param>
    /// <param name="targetBranchId">The branch ID of the operational target.</param>
    /// <returns>True if access is authorized; false if denied.</returns>
    public static bool CanAccessBranch(
        ICurrentUser user,
        Guid? staffHomeBranchId,
        IEnumerable<Guid>? explicitBranchGrants,
        Guid targetTenantId,
        Guid targetBranchId)
    {
        // 0. Boundary fail-closed check for empty/uninitialized identifiers
        if (targetTenantId == Guid.Empty || targetBranchId == Guid.Empty)
        {
            return false;
        }

        // 1. Cross-tenant fail-closed check
        if (!user.CanAccessTenant(targetTenantId))
        {
            return false;
        }

        // 2. God-mode system protected admin bypass
        if (user.IsSystemProtectedAdmin)
        {
            return true;
        }

        // 3. Check canonical home employment branch (must not be Guid.Empty)
        if (staffHomeBranchId.HasValue && staffHomeBranchId.Value != Guid.Empty && staffHomeBranchId.Value == targetBranchId)
        {
            return true;
        }

        // 4. Check explicit multi-branch grants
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

        // 5. Unassigned branch access is strictly rejected fail-closed
        return false;
    }

    /// <summary>
    /// Evaluates whether an actor has authority to operate on a training group or session roster.
    /// Coaches are restricted to groups where they are assigned.
    /// Directors, Head Coaches, and Tenant Admins have supervisor bypass.
    /// Cross-tenant access is strictly rejected fail-closed.
    /// </summary>
    public static bool CanCoachAccessGroup(
        ICurrentUser user,
        Guid targetTenantId,
        IEnumerable<Guid>? coachAssignedGroupIds,
        Guid targetGroupId,
        bool isSupervisorOrDirector = false)
    {
        if (targetTenantId == Guid.Empty || targetGroupId == Guid.Empty)
        {
            return false;
        }

        if (!user.CanAccessTenant(targetTenantId))
        {
            return false;
        }

        if (user.IsSystemProtectedAdmin || isSupervisorOrDirector)
        {
            return true;
        }

        if (coachAssignedGroupIds != null)
        {
            foreach (var groupId in coachAssignedGroupIds)
            {
                if (groupId != Guid.Empty && groupId == targetGroupId)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Evaluates whether an actor has authority to access an athlete record.
    /// Delivery coaches are restricted to athletes enrolled in groups assigned to that coach.
    /// Supervisors and safeguarding officers have broader access.
    /// Cross-tenant access is strictly rejected fail-closed (preventing horizontal IDOR).
    /// </summary>
    public static bool CanCoachAccessAthlete(
        ICurrentUser user,
        Guid targetTenantId,
        IEnumerable<Guid>? coachAssignedAthleteIds,
        Guid targetAthleteId,
        bool isSupervisorOrDirector = false)
    {
        if (targetTenantId == Guid.Empty || targetAthleteId == Guid.Empty)
        {
            return false;
        }

        if (!user.CanAccessTenant(targetTenantId))
        {
            return false;
        }

        if (user.IsSystemProtectedAdmin || isSupervisorOrDirector)
        {
            return true;
        }

        if (coachAssignedAthleteIds != null)
        {
            foreach (var athleteId in coachAssignedAthleteIds)
            {
                if (athleteId != Guid.Empty && athleteId == targetAthleteId)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
