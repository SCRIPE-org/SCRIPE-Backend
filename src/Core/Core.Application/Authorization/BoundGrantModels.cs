namespace Core.Application.Authorization;

/// <summary>
/// Canonical intra-tenant record visibility and action scope values (Option D Axis 2).
/// Strictly separated from inter-tenant boundaries (<c>own_tenant</c>, <c>hierarchy</c>, <c>all_tenants</c>).
/// </summary>
public enum RecordScopeKind
{
    /// <summary>No record access granted (fail-closed default).</summary>
    None = 0,

    /// <summary>Records explicitly owned by or assigned to the caller (never raw creator-only fallback).</summary>
    Own = 1,

    /// <summary>Unassigned records available for triage/claiming within the active tenant.</summary>
    Unassigned = 2,

    /// <summary>Records owned by or assigned to teams of which the caller is an active member.</summary>
    Team = 3,

    /// <summary>Records owned by teams led by the caller (<c>TeamMembership.IsLead == true</c>).</summary>
    ManagedTeams = 4,

    /// <summary>Records owned by the caller's direct HRMS subordinates (depth = 1, opt-in).</summary>
    DirectReports = 5,

    /// <summary>Records owned by the caller's transitive HRMS reporting subtree (read-only beyond depth 1).</summary>
    ReportingTree = 6,

    /// <summary>Records assigned to operational branches authorized for the caller.</summary>
    Branch = 7,

    /// <summary>Records assigned to organizational departments authorized for the caller.</summary>
    Department = 8,

    /// <summary>Records assigned to operational units (site/facility/resource) authorized for the caller.</summary>
    OperationalUnit = 9,

    /// <summary>All records within pipelines where the caller holds explicit pipeline-wide access.</summary>
    PipelineAll = 10,

    /// <summary>All non-restricted records within the bound tenant (subject to mandatory restricted-resource gates).</summary>
    TenantAll = 11,
}

/// <summary>
/// Canonical wire names and parser helpers for <see cref="RecordScopeKind"/>.
/// </summary>
public static class RecordScopeNames
{
    public const string None = "none";
    public const string Own = "own";
    public const string Unassigned = "unassigned";
    public const string Team = "team";
    public const string ManagedTeams = "managed_teams";
    public const string DirectReports = "direct_reports";
    public const string ReportingTree = "reporting_tree";
    public const string Branch = "branch";
    public const string Department = "department";
    public const string OperationalUnit = "operational_unit";
    public const string PipelineAll = "pipeline_all";
    public const string TenantAll = "tenant_all";

    /// <summary>All valid persisted canonical string tokens accepted on RolePermission.RecordScope and ScopeGrant.RecordScope.</summary>
    public static readonly IReadOnlySet<string> ValidCanonicalValues = new HashSet<string>(
        StringComparer.OrdinalIgnoreCase
    )
    {
        Own,
        Unassigned,
        Team,
        ManagedTeams,
        DirectReports,
        ReportingTree,
        Branch,
        Department,
        OperationalUnit,
        PipelineAll,
        TenantAll,
    };

    /// <summary>Parses a persisted or API record-scope token. Returns <see langword="false"/> for unrecognized tokens (fail-closed).</summary>
    public static bool TryParse(string? value, out RecordScopeKind kind)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            kind = RecordScopeKind.None;
            return false;
        }

        switch (value.Trim().ToLowerInvariant())
        {
            case None:
                kind = RecordScopeKind.None;
                return true;
            case Own:
                kind = RecordScopeKind.Own;
                return true;
            case Unassigned:
                kind = RecordScopeKind.Unassigned;
                return true;
            case Team:
                kind = RecordScopeKind.Team;
                return true;
            case ManagedTeams:
                kind = RecordScopeKind.ManagedTeams;
                return true;
            case DirectReports:
                kind = RecordScopeKind.DirectReports;
                return true;
            case ReportingTree:
                kind = RecordScopeKind.ReportingTree;
                return true;
            case Branch:
                kind = RecordScopeKind.Branch;
                return true;
            case Department:
                kind = RecordScopeKind.Department;
                return true;
            case OperationalUnit:
                kind = RecordScopeKind.OperationalUnit;
                return true;
            case PipelineAll:
                kind = RecordScopeKind.PipelineAll;
                return true;
            case TenantAll:
                kind = RecordScopeKind.TenantAll;
                return true;
            default:
                kind = RecordScopeKind.None;
                return false;
        }
    }

    /// <summary>Converts a <see cref="RecordScopeKind"/> to its canonical snake_case wire token.</summary>
    public static string ToCanonicalString(RecordScopeKind kind) =>
        kind switch
        {
            RecordScopeKind.Own => Own,
            RecordScopeKind.Unassigned => Unassigned,
            RecordScopeKind.Team => Team,
            RecordScopeKind.ManagedTeams => ManagedTeams,
            RecordScopeKind.DirectReports => DirectReports,
            RecordScopeKind.ReportingTree => ReportingTree,
            RecordScopeKind.Branch => Branch,
            RecordScopeKind.Department => Department,
            RecordScopeKind.OperationalUnit => OperationalUnit,
            RecordScopeKind.PipelineAll => PipelineAll,
            RecordScopeKind.TenantAll => TenantAll,
            _ => None,
        };
}

/// <summary>
/// Inter-tenant binding mode carried on every <see cref="BoundGrant"/> (Axis 1).
/// </summary>
public enum TenantBindingKind
{
    /// <summary>Bound strictly to a single explicit tenant ID.</summary>
    ExactTenant = 0,

    /// <summary>Bound to a root tenant and its verified descendant hierarchy.</summary>
    TenantHierarchy = 1,

    /// <summary>Bound to platform-wide scope (only valid for system-protected admin or verified platform grants).</summary>
    PlatformAll = 2,

    /// <summary>Standing cross-tenant membership: strictly exact target tenant, NEVER descendants.</summary>
    MembershipExactTenant = 3,
}

/// <summary>
/// Immutable tenant boundary attached to a single <see cref="BoundGrant"/>.
/// </summary>
public sealed record TenantBinding(TenantBindingKind Kind, Guid? BoundTenantId)
{
    public static TenantBinding Exact(Guid tenantId) =>
        new(TenantBindingKind.ExactTenant, tenantId);

    public static TenantBinding Hierarchy(Guid rootTenantId) =>
        new(TenantBindingKind.TenantHierarchy, rootTenantId);

    public static TenantBinding Membership(Guid memberTenantId) =>
        new(TenantBindingKind.MembershipExactTenant, memberTenantId);

    public static TenantBinding Platform() => new(TenantBindingKind.PlatformAll, null);

    /// <summary>
    /// Returns true if this binding authorizes access within <paramref name="targetTenantId"/>.
    /// </summary>
    public bool MatchesTenant(
        Guid targetTenantId,
        IReadOnlySet<Guid>? callerHierarchyDescendants = null
    )
    {
        if (targetTenantId == Guid.Empty)
        {
            return false;
        }

        return Kind switch
        {
            TenantBindingKind.ExactTenant => BoundTenantId.HasValue
                && BoundTenantId.Value == targetTenantId,
            TenantBindingKind.MembershipExactTenant => BoundTenantId.HasValue
                && BoundTenantId.Value == targetTenantId,
            TenantBindingKind.TenantHierarchy => BoundTenantId.HasValue
                && (
                    BoundTenantId.Value == targetTenantId
                    || (callerHierarchyDescendants?.Contains(targetTenantId) == true)
                ),
            TenantBindingKind.PlatformAll => true,
            _ => false,
        };
    }
}

/// <summary>
/// Organizational containment constraints bound to a single grant (Axis 3).
/// Null set on any dimension means unconstrained along that dimension; empty set means zero allowed targets (fail-closed).
/// </summary>
public sealed record OrgConstraintSet(
    IReadOnlySet<Guid>? AllowedBranchIds = null,
    IReadOnlySet<Guid>? AllowedDepartmentIds = null,
    IReadOnlySet<Guid>? AllowedSiteIds = null,
    IReadOnlySet<Guid>? AllowedFacilityIds = null,
    IReadOnlySet<Guid>? AllowedResourceIds = null
)
{
    public static readonly OrgConstraintSet Unrestricted = new();

    public bool IsUnrestricted =>
        AllowedBranchIds is null
        && AllowedDepartmentIds is null
        && AllowedSiteIds is null
        && AllowedFacilityIds is null
        && AllowedResourceIds is null;

    /// <summary>Returns true if any constrained dimension has become empty (impossible to satisfy).</summary>
    public bool IsUnsatisfiable =>
        AllowedBranchIds is { Count: 0 }
        || AllowedDepartmentIds is { Count: 0 }
        || AllowedSiteIds is { Count: 0 }
        || AllowedFacilityIds is { Count: 0 }
        || AllowedResourceIds is { Count: 0 };

    /// <summary>Intersects two organizational constraint sets (used for ceiling clamping).</summary>
    public OrgConstraintSet Intersect(OrgConstraintSet? other)
    {
        if (other is null || other.IsUnrestricted)
        {
            return this;
        }

        if (IsUnrestricted)
        {
            return other;
        }

        return new OrgConstraintSet(
            IntersectDimension(AllowedBranchIds, other.AllowedBranchIds),
            IntersectDimension(AllowedDepartmentIds, other.AllowedDepartmentIds),
            IntersectDimension(AllowedSiteIds, other.AllowedSiteIds),
            IntersectDimension(AllowedFacilityIds, other.AllowedFacilityIds),
            IntersectDimension(AllowedResourceIds, other.AllowedResourceIds)
        );
    }

    /// <summary>Returns true if this constraint set is at least as permissive as <paramref name="other"/> on every dimension.</summary>
    public bool IsSupersetOf(OrgConstraintSet other) =>
        IsDimensionSuperset(AllowedBranchIds, other.AllowedBranchIds)
        && IsDimensionSuperset(AllowedDepartmentIds, other.AllowedDepartmentIds)
        && IsDimensionSuperset(AllowedSiteIds, other.AllowedSiteIds)
        && IsDimensionSuperset(AllowedFacilityIds, other.AllowedFacilityIds)
        && IsDimensionSuperset(AllowedResourceIds, other.AllowedResourceIds);

    internal static IReadOnlySet<Guid>? IntersectDimension(
        IReadOnlySet<Guid>? a,
        IReadOnlySet<Guid>? b
    )
    {
        if (a is null)
            return b;
        if (b is null)
            return a;
        var intersection = new HashSet<Guid>(a);
        intersection.IntersectWith(b);
        return intersection;
    }

    internal static bool IsDimensionSuperset(
        IReadOnlySet<Guid>? wider,
        IReadOnlySet<Guid>? narrower
    )
    {
        if (wider is null)
            return true;
        if (narrower is null)
            return false;
        return narrower.IsSubsetOf(wider);
    }
}

/// <summary>
/// Resource-level containment constraints bound to a single grant (Axis 4: pipelines, projects, explicit records).
/// Null set means unconstrained along that dimension; empty set means zero allowed targets.
/// </summary>
public sealed record ResourceConstraintSet(
    IReadOnlySet<Guid>? AllowedPipelineIds = null,
    IReadOnlySet<Guid>? AllowedProjectIds = null,
    IReadOnlySet<Guid>? AllowedRecordIds = null
)
{
    public static readonly ResourceConstraintSet Unrestricted = new();

    public bool IsUnrestricted =>
        AllowedPipelineIds is null && AllowedProjectIds is null && AllowedRecordIds is null;

    public bool IsUnsatisfiable =>
        AllowedPipelineIds is { Count: 0 }
        || AllowedProjectIds is { Count: 0 }
        || AllowedRecordIds is { Count: 0 };

    public ResourceConstraintSet Intersect(ResourceConstraintSet? other)
    {
        if (other is null || other.IsUnrestricted)
        {
            return this;
        }

        if (IsUnrestricted)
        {
            return other;
        }

        return new ResourceConstraintSet(
            OrgConstraintSet.IntersectDimension(AllowedPipelineIds, other.AllowedPipelineIds),
            OrgConstraintSet.IntersectDimension(AllowedProjectIds, other.AllowedProjectIds),
            OrgConstraintSet.IntersectDimension(AllowedRecordIds, other.AllowedRecordIds)
        );
    }

    public bool IsSupersetOf(ResourceConstraintSet other) =>
        OrgConstraintSet.IsDimensionSuperset(AllowedPipelineIds, other.AllowedPipelineIds)
        && OrgConstraintSet.IsDimensionSuperset(AllowedProjectIds, other.AllowedProjectIds)
        && OrgConstraintSet.IsDimensionSuperset(AllowedRecordIds, other.AllowedRecordIds);
}

/// <summary>Origin source of a <see cref="BoundGrant"/>.</summary>
public enum GrantSourceKind
{
    RolePermission = 0,
    ScopeGrant = 1,
    Delegation = 2,
    TenantMembership = 3,
    OperationalScopeGrant = 4,
    RecordManagerGrant = 5,
    PipelineAccess = 6,
    SystemProtectedAdmin = 7,
}

/// <summary>Provenance metadata for explainability, auditability, and expiry enforcement.</summary>
public sealed record GrantProvenance(
    GrantSourceKind SourceKind,
    Guid? SourceId,
    string SourceLabel,
    Guid? SourceTenantId = null,
    DateTime? ExpiresAtUtc = null,
    Guid? DelegationId = null
);

/// <summary>
/// Indivisible 8-tuple Bound Grant (Option D Spec #2).
/// Every axis inside a single BoundGrant is AND-conjuncted; multiple BoundGrants combine in Disjunctive Normal Form (OR).
/// </summary>
public sealed record BoundGrant(
    string ActionCode,
    TenantBinding TenantBinding,
    RecordScopeKind RecordScope,
    OrgConstraintSet OrgConstraints,
    ResourceConstraintSet ResourceConstraints,
    GrantProvenance Provenance,
    bool CeilingApplied = false,
    bool AllowsRestrictedResourceOverride = false
);

/// <summary>
/// Upper-bound ceiling applied during evaluation (PAT scopes, API key scopes, delegation ceiling,
/// or standing MembershipMode tenant confinement). Ceilings can only narrow, NEVER widen.
/// </summary>
public sealed record GrantCeiling(
    IReadOnlySet<string>? AllowedActionCodes = null,
    Guid? ConfinedTenantId = null,
    bool IsMembershipMode = false,
    RecordScopeKind? MaxRecordScope = null,
    OrgConstraintSet? OrgCeiling = null,
    ResourceConstraintSet? ResourceCeiling = null
);

/// <summary>
/// Evaluated, ceiling-clamped, dominance-pruned Disjunctive Normal Form (DNF) grant set
/// for a specific <c>(ActionCode, TargetTenantId)</c>.
/// </summary>
public sealed record EffectiveGrantSet(
    string ActionCode,
    Guid TargetTenantId,
    IReadOnlyList<BoundGrant> Grants
)
{
    public bool HasAnyGrant => Grants.Count > 0;

    /// <summary>
    /// True if at least one surviving grant provides unconstrained tenant-wide visibility/action
    /// on standard (non-restricted) resources within <see cref="TargetTenantId"/>.
    /// </summary>
    public bool HasUnconstrainedTenantAll =>
        Grants.Any(g =>
            g.RecordScope == RecordScopeKind.TenantAll
            && g.OrgConstraints.IsUnrestricted
            && g.ResourceConstraints.IsUnrestricted
        );

    /// <summary>
    /// True if any surviving grant carries an audited restricted-resource override privilege.
    /// </summary>
    public bool HasRestrictedResourceOverride =>
        Grants.Any(g => g.AllowsRestrictedResourceOverride);
}

/// <summary>
/// Domain record and caller relationship context supplied to <see cref="IBoundGrantEvaluator.MatchesRecord"/>.
/// </summary>
public sealed record RecordEvaluationContext(
    Guid TenantId,
    Guid CallerUserId,
    Guid? OwnerUserId = null,
    Guid? OwnerTeamId = null,
    Guid? CreatedByUserId = null,
    Guid? BranchId = null,
    Guid? DepartmentId = null,
    Guid? SiteId = null,
    Guid? FacilityId = null,
    Guid? ResourceId = null,
    Guid? PipelineId = null,
    Guid? ProjectId = null,
    Guid? RecordId = null,
    bool IsRestrictedResource = false,
    bool HasExplicitResourceAccess = false,
    bool HasAuditedRestrictedOverride = false,
    IReadOnlySet<Guid>? CallerMemberTeamIds = null,
    IReadOnlySet<Guid>? CallerLedTeamIds = null,
    IReadOnlySet<Guid>? CallerDirectReportUserIds = null,
    IReadOnlySet<Guid>? CallerReportingTreeUserIds = null,
    IReadOnlySet<Guid>? CallerAssignedBranchIds = null,
    IReadOnlySet<Guid>? CallerAssignedDepartmentIds = null,
    IReadOnlySet<Guid>? ExplicitlySharedRecordIds = null,
    bool IsMutationAction = false
);

/// <summary>
/// Evaluates indivisible 8-tuple <see cref="BoundGrant"/> sets using strict Disjunctive Normal Form (DNF),
/// ceiling clamping, dominance pruning, and mandatory restricted-resource enforcement.
/// </summary>
public interface IBoundGrantEvaluator
{
    /// <summary>
    /// Filters, clamps, and prunes <paramref name="rawGrants"/> for <paramref name="actionCode"/>
    /// in <paramref name="targetTenantId"/> without ever flattening incomparable scopes across bindings.
    /// </summary>
    EffectiveGrantSet Evaluate(
        IEnumerable<BoundGrant> rawGrants,
        string actionCode,
        Guid targetTenantId,
        GrantCeiling? ceiling = null,
        IReadOnlySet<Guid>? callerHierarchyDescendants = null,
        DateTime? utcNow = null
    );

    /// <summary>
    /// Evaluates whether <paramref name="record"/> is authorized by at least one surviving <see cref="BoundGrant"/>
    /// in <paramref name="grantSet"/> while enforcing mandatory restricted-resource isolation (2B) and
    /// indirect reporting-tree read-only invariants.
    /// </summary>
    bool MatchesRecord(EffectiveGrantSet grantSet, RecordEvaluationContext record);
}
