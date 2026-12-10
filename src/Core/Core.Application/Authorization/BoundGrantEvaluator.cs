namespace Core.Application.Authorization;

/// <summary>
/// Reference implementation of <see cref="IBoundGrantEvaluator"/> enforcing Option D Spec #2:
/// - Theorem 1 (Non-Escalation): bindings never leak across tenants, branches, departments, or pipelines.
/// - Disjunctive Normal Form (DNF): each grant is an AND-conjunction of all axes; grants combine via OR.
/// - Strict Partial-Order Dominance Pruning: only drop grant G2 when G1 dominates G2 on EVERY axis.
/// - Mandatory Restricted Resource Gate (2B): restricted resources are never bypassed by TenantAll without
///   explicit resource access or an audited restricted override.
/// </summary>
public sealed class BoundGrantEvaluator : IBoundGrantEvaluator
{
    /// <inheritdoc />
    public EffectiveGrantSet Evaluate(
        IEnumerable<BoundGrant> rawGrants,
        string actionCode,
        Guid targetTenantId,
        GrantCeiling? ceiling = null,
        IReadOnlySet<Guid>? callerHierarchyDescendants = null,
        DateTime? utcNow = null
    )
    {
        if (string.IsNullOrWhiteSpace(actionCode) || targetTenantId == Guid.Empty)
        {
            return new EffectiveGrantSet(actionCode ?? string.Empty, targetTenantId, []);
        }

        var normalizedAction = actionCode.Trim();
        var now = utcNow ?? DateTime.UtcNow;

        // If ceiling explicitly enumerates allowed actions and excludes this action, fail closed immediately.
        if (
            ceiling?.AllowedActionCodes is not null
            && !ceiling.AllowedActionCodes.Contains(normalizedAction)
        )
        {
            return new EffectiveGrantSet(normalizedAction, targetTenantId, []);
        }

        // If ceiling confines execution to a specific tenant (e.g., MembershipMode or Delegation), reject foreign tenants.
        if (
            ceiling?.ConfinedTenantId is Guid confinedTenantId
            && confinedTenantId != targetTenantId
        )
        {
            return new EffectiveGrantSet(normalizedAction, targetTenantId, []);
        }

        var surviving = new List<BoundGrant>();
        foreach (var raw in rawGrants)
        {
            if (raw is null || raw.RecordScope == RecordScopeKind.None)
            {
                continue;
            }

            if (!string.Equals(raw.ActionCode, normalizedAction, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // Expiry enforcement (fail closed on expired grants or delegations).
            if (
                raw.Provenance.ExpiresAtUtc is DateTime expiresAt
                && expiresAt <= now
            )
            {
                continue;
            }

            // Axis 1: TenantBinding check against targetTenantId (prevents Tenant A grant leaking into Tenant B).
            var effectiveBinding = raw.TenantBinding;
            if (ceiling?.IsMembershipMode == true)
            {
                // Standing membership mode NEVER allows descendant inheritance or PlatformAll bypass.
                if (
                    effectiveBinding.Kind == TenantBindingKind.TenantHierarchy
                    || effectiveBinding.Kind == TenantBindingKind.PlatformAll
                )
                {
                    if (effectiveBinding.BoundTenantId != targetTenantId)
                    {
                        continue;
                    }

                    effectiveBinding = TenantBinding.Membership(targetTenantId);
                }
            }

            if (!effectiveBinding.MatchesTenant(targetTenantId, callerHierarchyDescendants))
            {
                continue;
            }

            // Axis 2..4: Ceiling clamping (never widens).
            var effectiveOrg = raw.OrgConstraints.Intersect(ceiling?.OrgCeiling);
            if (effectiveOrg.IsUnsatisfiable)
            {
                continue;
            }

            var effectiveResource = raw.ResourceConstraints.Intersect(ceiling?.ResourceCeiling);
            if (effectiveResource.IsUnsatisfiable)
            {
                continue;
            }

            var effectiveScope = raw.RecordScope;
            var clamped = raw.CeilingApplied;
            if (ceiling?.MaxRecordScope is RecordScopeKind maxScope)
            {
                var clampedScope = ClampRecordScope(effectiveScope, maxScope);
                if (clampedScope == RecordScopeKind.None)
                {
                    continue;
                }

                if (clampedScope != effectiveScope)
                {
                    effectiveScope = clampedScope;
                    clamped = true;
                }
            }

            if (
                ceiling is not null
                && (
                    ceiling.AllowedActionCodes is not null
                    || ceiling.ConfinedTenantId.HasValue
                    || ceiling.IsMembershipMode
                    || ceiling.OrgCeiling is not null
                    || ceiling.ResourceCeiling is not null
                )
            )
            {
                clamped = true;
            }

            surviving.Add(
                raw with
                {
                    TenantBinding = effectiveBinding,
                    RecordScope = effectiveScope,
                    OrgConstraints = effectiveOrg,
                    ResourceConstraints = effectiveResource,
                    CeilingApplied = clamped,
                }
            );
        }

        if (surviving.Count <= 1)
        {
            return new EffectiveGrantSet(normalizedAction, targetTenantId, surviving);
        }

        var pruned = PruneDominatedGrants(surviving);
        return new EffectiveGrantSet(normalizedAction, targetTenantId, pruned);
    }

    /// <inheritdoc />
    public bool MatchesRecord(EffectiveGrantSet grantSet, RecordEvaluationContext record)
    {
        if (!grantSet.HasAnyGrant || record.TenantId == Guid.Empty)
        {
            return false;
        }

        if (record.TenantId != grantSet.TargetTenantId)
        {
            return false;
        }

        // 2B Mandatory Restricted Resource Gate:
        // Ordinary TenantAll NEVER silently bypasses a Restricted pipeline/project/resource.
        // The caller must hold either explicit resource membership OR an audited restricted-override grant.
        if (record.IsRestrictedResource && !record.HasExplicitResourceAccess)
        {
            if (
                !record.HasAuditedRestrictedOverride
                || !grantSet.HasRestrictedResourceOverride
            )
            {
                return false;
            }
        }

        // Explicit record sharing (e.g., CrmRecordManagerGrant) grants access when caller holds at least one
        // surviving action grant in this tenant and the record is not blocked by an unsatisfied restricted gate above.
        if (
            record.RecordId is Guid recId
            && record.ExplicitlySharedRecordIds?.Contains(recId) == true
        )
        {
            return true;
        }

        // DNF evaluation: OR across surviving BoundGrants; AND across every axis inside a single BoundGrant.
        foreach (var grant in grantSet.Grants)
        {
            if (MatchesSingleGrant(grant, record))
            {
                return true;
            }
        }

        return false;
    }

    private static bool MatchesSingleGrant(BoundGrant grant, RecordEvaluationContext record)
    {
        // Axis 3: Organizational constraints (AND)
        if (
            grant.OrgConstraints.AllowedBranchIds is not null
            && (
                !record.BranchId.HasValue
                || !grant.OrgConstraints.AllowedBranchIds.Contains(record.BranchId.Value)
            )
        )
        {
            return false;
        }

        if (
            grant.OrgConstraints.AllowedDepartmentIds is not null
            && (
                !record.DepartmentId.HasValue
                || !grant.OrgConstraints.AllowedDepartmentIds.Contains(record.DepartmentId.Value)
            )
        )
        {
            return false;
        }

        if (
            grant.OrgConstraints.AllowedSiteIds is not null
            && (
                !record.SiteId.HasValue
                || !grant.OrgConstraints.AllowedSiteIds.Contains(record.SiteId.Value)
            )
        )
        {
            return false;
        }

        if (
            grant.OrgConstraints.AllowedFacilityIds is not null
            && (
                !record.FacilityId.HasValue
                || !grant.OrgConstraints.AllowedFacilityIds.Contains(record.FacilityId.Value)
            )
        )
        {
            return false;
        }

        if (
            grant.OrgConstraints.AllowedResourceIds is not null
            && (
                !record.ResourceId.HasValue
                || !grant.OrgConstraints.AllowedResourceIds.Contains(record.ResourceId.Value)
            )
        )
        {
            return false;
        }

        // Axis 4: Resource constraints (AND)
        if (
            grant.ResourceConstraints.AllowedPipelineIds is not null
            && (
                !record.PipelineId.HasValue
                || !grant.ResourceConstraints.AllowedPipelineIds.Contains(record.PipelineId.Value)
            )
        )
        {
            return false;
        }

        if (
            grant.ResourceConstraints.AllowedProjectIds is not null
            && (
                !record.ProjectId.HasValue
                || !grant.ResourceConstraints.AllowedProjectIds.Contains(record.ProjectId.Value)
            )
        )
        {
            return false;
        }

        if (
            grant.ResourceConstraints.AllowedRecordIds is not null
            && (
                !record.RecordId.HasValue
                || !grant.ResourceConstraints.AllowedRecordIds.Contains(record.RecordId.Value)
            )
        )
        {
            return false;
        }

        // Axis 2: RecordScope predicate (AND with Axes 1, 3, 4)
        return grant.RecordScope switch
        {
            RecordScopeKind.TenantAll => true,

            // PipelineAll requires the record to belong to an authorized pipeline (bound either via
            // grant.ResourceConstraints.AllowedPipelineIds or HasExplicitResourceAccess).
            RecordScopeKind.PipelineAll => record.PipelineId.HasValue
                && (
                    grant.ResourceConstraints.AllowedPipelineIds is not null
                    || record.HasExplicitResourceAccess
                ),

            // Own: explicitly owned by caller (OwnerUserId == CallerUserId).
            // Never confuses CreatedBy with Owner when OwnerUserId is set to someone else.
            RecordScopeKind.Own => record.OwnerUserId.HasValue
                && record.OwnerUserId.Value == record.CallerUserId,

            // Unassigned: explicitly unassigned records for triage/claim queues.
            RecordScopeKind.Unassigned => !record.OwnerUserId.HasValue,

            // Team: caller is an active member of the record's OwnerTeamId.
            RecordScopeKind.Team => record.OwnerTeamId.HasValue
                && record.CallerMemberTeamIds?.Contains(record.OwnerTeamId.Value) == true,

            // ManagedTeams: caller leads the record's OwnerTeamId (IsLead == true).
            RecordScopeKind.ManagedTeams => record.OwnerTeamId.HasValue
                && record.CallerLedTeamIds?.Contains(record.OwnerTeamId.Value) == true,

            // DirectReports: record owner is a direct HRMS subordinate (depth = 1).
            RecordScopeKind.DirectReports => record.OwnerUserId.HasValue
                && record.CallerDirectReportUserIds?.Contains(record.OwnerUserId.Value) == true,

            // ReportingTree: indirect transitive subordinates are strictly READ-ONLY (never mutations).
            RecordScopeKind.ReportingTree => record.OwnerUserId.HasValue
                && (
                    record.CallerDirectReportUserIds?.Contains(record.OwnerUserId.Value) == true
                    || (
                        !record.IsMutationAction
                        && record.CallerReportingTreeUserIds?.Contains(record.OwnerUserId.Value)
                            == true
                    )
                ),

            // Branch: record belongs to one of the caller's authorized branches.
            RecordScopeKind.Branch => record.BranchId.HasValue
                && (
                    grant.OrgConstraints.AllowedBranchIds is not null
                    || record.CallerAssignedBranchIds?.Contains(record.BranchId.Value) == true
                ),

            // Department: record belongs to one of the caller's authorized departments.
            RecordScopeKind.Department => record.DepartmentId.HasValue
                && (
                    grant.OrgConstraints.AllowedDepartmentIds is not null
                    || record.CallerAssignedDepartmentIds?.Contains(record.DepartmentId.Value)
                        == true
                ),

            // OperationalUnit: matched via OrgConstraints (Site/Facility/Resource) already checked above.
            RecordScopeKind.OperationalUnit => !grant.OrgConstraints.IsUnrestricted,

            _ => false,
        };
    }

    /// <summary>
    /// Clamps <paramref name="scope"/> so it never exceeds <paramref name="ceiling"/>.
    /// When <paramref name="ceiling"/> is incomparable with <paramref name="scope"/> (e.g., Team vs Branch),
    /// fails closed to <see cref="RecordScopeKind.Own"/> unless <paramref name="ceiling"/> is <see cref="RecordScopeKind.None"/>.
    /// </summary>
    private static RecordScopeKind ClampRecordScope(
        RecordScopeKind scope,
        RecordScopeKind ceiling
    )
    {
        if (ceiling == RecordScopeKind.None || scope == RecordScopeKind.None)
        {
            return RecordScopeKind.None;
        }

        if (ScopeDominates(ceiling, scope))
        {
            return scope;
        }

        if (ScopeDominates(scope, ceiling))
        {
            return ceiling;
        }

        // Incomparable ceiling: cannot safely combine into a broader scope; fall back to Own when Own is permitted.
        return ceiling == RecordScopeKind.Unassigned ? RecordScopeKind.None : RecordScopeKind.Own;
    }

    /// <summary>
    /// Partial-order dominance check on <see cref="RecordScopeKind"/> ONLY.
    /// Incomparable scopes (e.g. <c>Team</c> vs <c>ManagedTeams</c>, <c>Branch</c> vs <c>Department</c>,
    /// <c>DirectReports</c> vs <c>Team</c>) return <see langword="false"/> so both stay in the DNF.
    /// </summary>
    public static bool ScopeDominates(RecordScopeKind wider, RecordScopeKind narrower)
    {
        if (wider == narrower)
        {
            return true;
        }

        if (wider == RecordScopeKind.TenantAll)
        {
            return narrower != RecordScopeKind.None;
        }

        if (wider == RecordScopeKind.ReportingTree && narrower == RecordScopeKind.DirectReports)
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Removes strictly redundant grants from the DNF without ever dropping incomparable grants.
    /// Grant A dominates Grant B iff A dominates B on RecordScope, OrgConstraints, ResourceConstraints,
    /// AND RestrictedResourceOverride capability.
    /// </summary>
    private static List<BoundGrant> PruneDominatedGrants(List<BoundGrant> grants)
    {
        var result = new List<BoundGrant>(grants.Count);
        for (var i = 0; i < grants.Count; i++)
        {
            var candidate = grants[i];
            var isDominated = false;

            for (var j = 0; j < grants.Count; j++)
            {
                if (i == j)
                {
                    continue;
                }

                var other = grants[j];
                if (!Dominates(other, candidate))
                {
                    continue;
                }

                // If mutually equivalent, keep the earlier index to stay deterministic.
                if (Dominates(candidate, other) && j > i)
                {
                    continue;
                }

                isDominated = true;
                break;
            }

            if (!isDominated)
            {
                result.Add(candidate);
            }
        }

        return result;
    }

    private static bool Dominates(BoundGrant wider, BoundGrant narrower) =>
        ScopeDominates(wider.RecordScope, narrower.RecordScope)
        && wider.OrgConstraints.IsSupersetOf(narrower.OrgConstraints)
        && wider.ResourceConstraints.IsSupersetOf(narrower.ResourceConstraints)
        && (
            wider.AllowsRestrictedResourceOverride
            || !narrower.AllowsRestrictedResourceOverride
        );
}
