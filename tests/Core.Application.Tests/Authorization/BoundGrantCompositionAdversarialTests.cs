using AstraFlow.Assertions;
using Core.Application.Authorization;
using Xunit;

namespace Core.Application.Tests.Authorization;

/// <summary>
/// Adversarial verification suite for Option D indivisible 8-tuple <see cref="BoundGrant"/>
/// composition semantics, Theorem 1 (Non-Escalation), Disjunctive Normal Form (DNF) dominance pruning,
/// Section 2B Mandatory Restricted Resource gates, ceiling clamping, and custody-vs-provenance invariants.
/// </summary>
public sealed class BoundGrantCompositionAdversarialTests
{
    private readonly BoundGrantEvaluator _evaluator = new();
    private readonly DateTime _utcNow = new(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);

    private readonly Guid _tenantA = Guid.NewGuid();
    private readonly Guid _tenantB = Guid.NewGuid();
    private readonly Guid _childTenantA1 = Guid.NewGuid();
    private readonly Guid _callerId = Guid.NewGuid();
    private readonly Guid _otherUserId = Guid.NewGuid();
    private readonly Guid _directReportId = Guid.NewGuid();
    private readonly Guid _indirectSubordinateId = Guid.NewGuid();

    private static GrantProvenance RoleProvenance(
        string label,
        Guid? tenantId = null,
        DateTime? expiresAtUtc = null,
        Guid? delegationId = null
    ) =>
        new(
            delegationId.HasValue ? GrantSourceKind.Delegation : GrantSourceKind.RolePermission,
            Guid.NewGuid(),
            label,
            tenantId,
            expiresAtUtc,
            delegationId
        );

    [Fact]
    public void CrossTenantGrantCombination_MustNotEscalateTenantAllFromTenantAToTenantB()
    {
        // Mandatory adversarial vector (TV-01):
        // Role A grants TenantAll in Tenant A; Role B grants Own in Tenant B.
        // Evaluating in Tenant B MUST preserve ONLY Own — never escalate to TenantAll.
        var grants = new[]
        {
            new BoundGrant(
                "crm.opportunities.read",
                TenantBinding.Exact(_tenantA),
                RecordScopeKind.TenantAll,
                OrgConstraintSet.Unrestricted,
                ResourceConstraintSet.Unrestricted,
                RoleProvenance("Role A (Tenant A Manager)", _tenantA)
            ),
            new BoundGrant(
                "crm.opportunities.read",
                TenantBinding.Exact(_tenantB),
                RecordScopeKind.Own,
                OrgConstraintSet.Unrestricted,
                ResourceConstraintSet.Unrestricted,
                RoleProvenance("Role B (Tenant B Rep)", _tenantB)
            ),
        };

        var effectiveInB = _evaluator.Evaluate(
            grants,
            "crm.opportunities.read",
            _tenantB,
            utcNow: _utcNow
        );

        effectiveInB.HasAnyGrant.Should().BeTrue();
        effectiveInB.HasUnconstrainedTenantAll.Should().BeFalse();
        effectiveInB.Grants.Count.Should().Be(1);
        effectiveInB.Grants[0].RecordScope.Should().Be(RecordScopeKind.Own);

        var otherUserRecordInB = new RecordEvaluationContext(
            TenantId: _tenantB,
            CallerUserId: _callerId,
            OwnerUserId: _otherUserId
        );
        var ownRecordInB = new RecordEvaluationContext(
            TenantId: _tenantB,
            CallerUserId: _callerId,
            OwnerUserId: _callerId
        );

        _evaluator.MatchesRecord(effectiveInB, otherUserRecordInB).Should().BeFalse();
        _evaluator.MatchesRecord(effectiveInB, ownRecordInB).Should().BeTrue();
    }

    [Fact]
    public void CrossBranchGrantCombination_MustNotEscalateBranchScopeToForeignBranch()
    {
        // TV-02: Cairo Branch grant + Alexandria Own grant must NOT authorize another rep's record in Alexandria.
        var cairoBranch = Guid.NewGuid();
        var alexBranch = Guid.NewGuid();

        var grants = new[]
        {
            new BoundGrant(
                "crm.leads.read",
                TenantBinding.Exact(_tenantA),
                RecordScopeKind.Branch,
                new OrgConstraintSet(AllowedBranchIds: new HashSet<Guid> { cairoBranch }),
                ResourceConstraintSet.Unrestricted,
                RoleProvenance("Cairo Branch Lead", _tenantA)
            ),
            new BoundGrant(
                "crm.leads.read",
                TenantBinding.Exact(_tenantA),
                RecordScopeKind.Own,
                new OrgConstraintSet(AllowedBranchIds: new HashSet<Guid> { alexBranch }),
                ResourceConstraintSet.Unrestricted,
                RoleProvenance("Alexandria Rep", _tenantA)
            ),
        };

        var effective = _evaluator.Evaluate(grants, "crm.leads.read", _tenantA, utcNow: _utcNow);
        effective.Grants.Count.Should().Be(2);

        var otherRepInAlex = new RecordEvaluationContext(
            TenantId: _tenantA,
            CallerUserId: _callerId,
            OwnerUserId: _otherUserId,
            BranchId: alexBranch
        );
        var otherRepInCairo = new RecordEvaluationContext(
            TenantId: _tenantA,
            CallerUserId: _callerId,
            OwnerUserId: _otherUserId,
            BranchId: cairoBranch
        );
        var ownInAlex = new RecordEvaluationContext(
            TenantId: _tenantA,
            CallerUserId: _callerId,
            OwnerUserId: _callerId,
            BranchId: alexBranch
        );

        _evaluator.MatchesRecord(effective, otherRepInAlex).Should().BeFalse();
        _evaluator.MatchesRecord(effective, otherRepInCairo).Should().BeTrue();
        _evaluator.MatchesRecord(effective, ownInAlex).Should().BeTrue();
    }

    [Fact]
    public void CrossPipelineGrantCombination_MustPreservePerPipelineBoundaries()
    {
        // TV-03: PipelineAll on Pipeline A + Own on Pipeline B + no grant on Pipeline C.
        var pipelineA = Guid.NewGuid();
        var pipelineB = Guid.NewGuid();
        var pipelineC = Guid.NewGuid();

        var grants = new[]
        {
            new BoundGrant(
                "crm.opportunities.read",
                TenantBinding.Exact(_tenantA),
                RecordScopeKind.PipelineAll,
                OrgConstraintSet.Unrestricted,
                new ResourceConstraintSet(AllowedPipelineIds: new HashSet<Guid> { pipelineA }),
                RoleProvenance("Pipeline A Manager", _tenantA)
            ),
            new BoundGrant(
                "crm.opportunities.read",
                TenantBinding.Exact(_tenantA),
                RecordScopeKind.Own,
                OrgConstraintSet.Unrestricted,
                new ResourceConstraintSet(AllowedPipelineIds: new HashSet<Guid> { pipelineB }),
                RoleProvenance("Pipeline B Rep", _tenantA)
            ),
        };

        var effective = _evaluator.Evaluate(
            grants,
            "crm.opportunities.read",
            _tenantA,
            utcNow: _utcNow
        );

        _evaluator
            .MatchesRecord(
                effective,
                new RecordEvaluationContext(
                    _tenantA,
                    _callerId,
                    OwnerUserId: _otherUserId,
                    PipelineId: pipelineA
                )
            )
            .Should()
            .BeTrue();

        _evaluator
            .MatchesRecord(
                effective,
                new RecordEvaluationContext(
                    _tenantA,
                    _callerId,
                    OwnerUserId: _otherUserId,
                    PipelineId: pipelineB
                )
            )
            .Should()
            .BeFalse();

        _evaluator
            .MatchesRecord(
                effective,
                new RecordEvaluationContext(
                    _tenantA,
                    _callerId,
                    OwnerUserId: _callerId,
                    PipelineId: pipelineB
                )
            )
            .Should()
            .BeTrue();

        _evaluator
            .MatchesRecord(
                effective,
                new RecordEvaluationContext(
                    _tenantA,
                    _callerId,
                    OwnerUserId: _callerId,
                    PipelineId: pipelineC
                )
            )
            .Should()
            .BeFalse();
    }

    [Fact]
    public void RestrictedResourceGate_MustBlockTenantAllUnlessExplicitAccessOrAuditedOverride()
    {
        // TV-04: Section 2B Mandatory Restricted Resource Gate.
        var standardTenantAll = new BoundGrant(
            "crm.opportunities.read",
            TenantBinding.Exact(_tenantA),
            RecordScopeKind.TenantAll,
            OrgConstraintSet.Unrestricted,
            ResourceConstraintSet.Unrestricted,
            RoleProvenance("Sales VP", _tenantA),
            AllowsRestrictedResourceOverride: false
        );

        var overrideTenantAll = standardTenantAll with
        {
            AllowsRestrictedResourceOverride = true,
            Provenance = RoleProvenance("Compliance Officer", _tenantA),
        };

        var standardSet = _evaluator.Evaluate(
            [standardTenantAll],
            "crm.opportunities.read",
            _tenantA,
            utcNow: _utcNow
        );
        var overrideSet = _evaluator.Evaluate(
            [overrideTenantAll],
            "crm.opportunities.read",
            _tenantA,
            utcNow: _utcNow
        );

        // Restricted resource without explicit ACL -> BLOCKED even for TenantAll
        _evaluator
            .MatchesRecord(
                standardSet,
                new RecordEvaluationContext(
                    _tenantA,
                    _callerId,
                    OwnerUserId: _otherUserId,
                    IsRestrictedResource: true,
                    HasExplicitResourceAccess: false,
                    HasAuditedRestrictedOverride: false
                )
            )
            .Should()
            .BeFalse();

        // Restricted resource with explicit ACL -> ALLOWED
        _evaluator
            .MatchesRecord(
                standardSet,
                new RecordEvaluationContext(
                    _tenantA,
                    _callerId,
                    OwnerUserId: _otherUserId,
                    IsRestrictedResource: true,
                    HasExplicitResourceAccess: true
                )
            )
            .Should()
            .BeTrue();

        // Override grant without audited override flag -> still BLOCKED
        _evaluator
            .MatchesRecord(
                overrideSet,
                new RecordEvaluationContext(
                    _tenantA,
                    _callerId,
                    OwnerUserId: _otherUserId,
                    IsRestrictedResource: true,
                    HasExplicitResourceAccess: false,
                    HasAuditedRestrictedOverride: false
                )
            )
            .Should()
            .BeFalse();

        // Override grant WITH audited override flag -> ALLOWED
        _evaluator
            .MatchesRecord(
                overrideSet,
                new RecordEvaluationContext(
                    _tenantA,
                    _callerId,
                    OwnerUserId: _otherUserId,
                    IsRestrictedResource: true,
                    HasExplicitResourceAccess: false,
                    HasAuditedRestrictedOverride: true
                )
            )
            .Should()
            .BeTrue();
    }

    [Fact]
    public void PerActionScopeSplit_ReadTenantAllMustNotWidenUpdateOwn()
    {
        // TV-05: Per-action scope independence (.read = TenantAll, .update = Own).
        var grants = new[]
        {
            new BoundGrant(
                "crm.opportunities.read",
                TenantBinding.Exact(_tenantA),
                RecordScopeKind.TenantAll,
                OrgConstraintSet.Unrestricted,
                ResourceConstraintSet.Unrestricted,
                RoleProvenance("Collaborative Rep", _tenantA)
            ),
            new BoundGrant(
                "crm.opportunities.update",
                TenantBinding.Exact(_tenantA),
                RecordScopeKind.Own,
                OrgConstraintSet.Unrestricted,
                ResourceConstraintSet.Unrestricted,
                RoleProvenance("Collaborative Rep", _tenantA)
            ),
        };

        var readSet = _evaluator.Evaluate(
            grants,
            "crm.opportunities.read",
            _tenantA,
            utcNow: _utcNow
        );
        var updateSet = _evaluator.Evaluate(
            grants,
            "crm.opportunities.update",
            _tenantA,
            utcNow: _utcNow
        );

        var peerRecord = new RecordEvaluationContext(
            _tenantA,
            _callerId,
            OwnerUserId: _otherUserId
        );

        _evaluator.MatchesRecord(readSet, peerRecord).Should().BeTrue();
        _evaluator.MatchesRecord(updateSet, peerRecord).Should().BeFalse();
    }

    [Fact]
    public void TenantHierarchyBinding_PreservesBoundOwnScopeWhenDrillingIntoDescendantTenant()
    {
        // TV-06: TenantHierarchy binding authorizes descendant tenant while strictly preserving RecordScope = Own.
        var grants = new[]
        {
            new BoundGrant(
                "crm.leads.read",
                TenantBinding.Hierarchy(_tenantA),
                RecordScopeKind.Own,
                OrgConstraintSet.Unrestricted,
                ResourceConstraintSet.Unrestricted,
                RoleProvenance("Regional Rep", _tenantA)
            ),
        };

        var descendants = new HashSet<Guid> { _childTenantA1 };

        var effectiveInChild = _evaluator.Evaluate(
            grants,
            "crm.leads.read",
            _childTenantA1,
            callerHierarchyDescendants: descendants,
            utcNow: _utcNow
        );
        var effectiveInUnrelated = _evaluator.Evaluate(
            grants,
            "crm.leads.read",
            _tenantB,
            callerHierarchyDescendants: descendants,
            utcNow: _utcNow
        );

        effectiveInChild.HasAnyGrant.Should().BeTrue();
        effectiveInChild.Grants[0].RecordScope.Should().Be(RecordScopeKind.Own);
        effectiveInUnrelated.HasAnyGrant.Should().BeFalse();

        _evaluator
            .MatchesRecord(
                effectiveInChild,
                new RecordEvaluationContext(_childTenantA1, _callerId, OwnerUserId: _otherUserId)
            )
            .Should()
            .BeFalse();
        _evaluator
            .MatchesRecord(
                effectiveInChild,
                new RecordEvaluationContext(_childTenantA1, _callerId, OwnerUserId: _callerId)
            )
            .Should()
            .BeTrue();
    }

    [Fact]
    public void ReportingTreeScope_IndirectSubordinatesAreStrictlyReadOnly()
    {
        // TV-07: ReportingTree permits reads across transitive subordinates, but blocks mutations on indirect subordinates.
        var grants = new[]
        {
            new BoundGrant(
                "crm.opportunities.update",
                TenantBinding.Exact(_tenantA),
                RecordScopeKind.ReportingTree,
                OrgConstraintSet.Unrestricted,
                ResourceConstraintSet.Unrestricted,
                RoleProvenance("Regional Director", _tenantA)
            ),
        };

        var effective = _evaluator.Evaluate(
            grants,
            "crm.opportunities.update",
            _tenantA,
            utcNow: _utcNow
        );

        var directSet = new HashSet<Guid> { _directReportId };
        var treeSet = new HashSet<Guid> { _directReportId, _indirectSubordinateId };

        // Indirect subordinate READ -> ALLOWED
        _evaluator
            .MatchesRecord(
                effective,
                new RecordEvaluationContext(
                    _tenantA,
                    _callerId,
                    OwnerUserId: _indirectSubordinateId,
                    CallerDirectReportUserIds: directSet,
                    CallerReportingTreeUserIds: treeSet,
                    IsMutationAction: false
                )
            )
            .Should()
            .BeTrue();

        // Indirect subordinate MUTATION -> BLOCKED
        _evaluator
            .MatchesRecord(
                effective,
                new RecordEvaluationContext(
                    _tenantA,
                    _callerId,
                    OwnerUserId: _indirectSubordinateId,
                    CallerDirectReportUserIds: directSet,
                    CallerReportingTreeUserIds: treeSet,
                    IsMutationAction: true
                )
            )
            .Should()
            .BeFalse();

        // Direct subordinate MUTATION -> ALLOWED
        _evaluator
            .MatchesRecord(
                effective,
                new RecordEvaluationContext(
                    _tenantA,
                    _callerId,
                    OwnerUserId: _directReportId,
                    CallerDirectReportUserIds: directSet,
                    CallerReportingTreeUserIds: treeSet,
                    IsMutationAction: true
                )
            )
            .Should()
            .BeTrue();
    }

    [Fact]
    public void DominancePruning_NeverDropsIncomparableScopesOrDistinctOverridePrivileges()
    {
        // TV-08: Team vs ManagedTeams, Branch vs Department, and override-bearing vs non-override grants must survive pruning.
        var branchA = Guid.NewGuid();
        var deptX = Guid.NewGuid();

        var incomparableGrants = new[]
        {
            new BoundGrant(
                "crm.leads.read",
                TenantBinding.Exact(_tenantA),
                RecordScopeKind.Team,
                OrgConstraintSet.Unrestricted,
                ResourceConstraintSet.Unrestricted,
                RoleProvenance("Team Member", _tenantA)
            ),
            new BoundGrant(
                "crm.leads.read",
                TenantBinding.Exact(_tenantA),
                RecordScopeKind.ManagedTeams,
                OrgConstraintSet.Unrestricted,
                ResourceConstraintSet.Unrestricted,
                RoleProvenance("Team Lead", _tenantA)
            ),
            new BoundGrant(
                "crm.leads.read",
                TenantBinding.Exact(_tenantA),
                RecordScopeKind.Branch,
                new OrgConstraintSet(AllowedBranchIds: new HashSet<Guid> { branchA }),
                ResourceConstraintSet.Unrestricted,
                RoleProvenance("Branch Scope", _tenantA)
            ),
            new BoundGrant(
                "crm.leads.read",
                TenantBinding.Exact(_tenantA),
                RecordScopeKind.Department,
                new OrgConstraintSet(AllowedDepartmentIds: new HashSet<Guid> { deptX }),
                ResourceConstraintSet.Unrestricted,
                RoleProvenance("Department Scope", _tenantA)
            ),
        };

        var evaluated = _evaluator.Evaluate(
            incomparableGrants,
            "crm.leads.read",
            _tenantA,
            utcNow: _utcNow
        );
        evaluated.Grants.Count.Should().Be(4);

        // TenantAll WITHOUT override must NOT dominate a narrower grant WITH override
        var overridePreservation = _evaluator.Evaluate(
            [
                new BoundGrant(
                    "crm.opportunities.read",
                    TenantBinding.Exact(_tenantA),
                    RecordScopeKind.TenantAll,
                    OrgConstraintSet.Unrestricted,
                    ResourceConstraintSet.Unrestricted,
                    RoleProvenance("VP Sales", _tenantA),
                    AllowsRestrictedResourceOverride: false
                ),
                new BoundGrant(
                    "crm.opportunities.read",
                    TenantBinding.Exact(_tenantA),
                    RecordScopeKind.Own,
                    OrgConstraintSet.Unrestricted,
                    ResourceConstraintSet.Unrestricted,
                    RoleProvenance("Audit Override", _tenantA),
                    AllowsRestrictedResourceOverride: true
                ),
            ],
            "crm.opportunities.read",
            _tenantA,
            utcNow: _utcNow
        );

        overridePreservation.Grants.Count.Should().Be(2);
        overridePreservation.HasRestrictedResourceOverride.Should().BeTrue();
    }

    [Fact]
    public void DelegationCeiling_ClampsRecordScopeAndIntersectsOrgConstraints()
    {
        // TV-09: Delegation ceiling clamps TenantAll -> ManagedTeams and intersects Branch constraints.
        var branchA = Guid.NewGuid();
        var branchB = Guid.NewGuid();

        var rawGrants = new[]
        {
            new BoundGrant(
                "crm.opportunities.read",
                TenantBinding.Exact(_tenantA),
                RecordScopeKind.TenantAll,
                new OrgConstraintSet(AllowedBranchIds: new HashSet<Guid> { branchA, branchB }),
                ResourceConstraintSet.Unrestricted,
                RoleProvenance("Delegated VP", _tenantA, delegationId: Guid.NewGuid())
            ),
        };

        var ceiling = new GrantCeiling(
            ConfinedTenantId: _tenantA,
            MaxRecordScope: RecordScopeKind.ManagedTeams,
            OrgCeiling: new OrgConstraintSet(AllowedBranchIds: new HashSet<Guid> { branchA })
        );

        var effective = _evaluator.Evaluate(
            rawGrants,
            "crm.opportunities.read",
            _tenantA,
            ceiling: ceiling,
            utcNow: _utcNow
        );

        effective.Grants.Count.Should().Be(1);
        effective.Grants[0].RecordScope.Should().Be(RecordScopeKind.ManagedTeams);
        effective.Grants[0].CeilingApplied.Should().BeTrue();
        effective.Grants[0].OrgConstraints.AllowedBranchIds.Should().Contain(branchA);
        effective.Grants[0].OrgConstraints.AllowedBranchIds.Should().NotContain(branchB);
    }

    [Fact]
    public void TokenActionCeiling_BlocksActionsOutsideAllowedActionCodes()
    {
        // TV-10: PAT / API Key ceiling restricts permitted action codes.
        var grants = new[]
        {
            new BoundGrant(
                "crm.opportunities.delete",
                TenantBinding.Exact(_tenantA),
                RecordScopeKind.TenantAll,
                OrgConstraintSet.Unrestricted,
                ResourceConstraintSet.Unrestricted,
                RoleProvenance("Admin", _tenantA)
            ),
        };

        var patCeiling = new GrantCeiling(
            AllowedActionCodes: new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "crm.opportunities.read",
            }
        );

        var effective = _evaluator.Evaluate(
            grants,
            "crm.opportunities.delete",
            _tenantA,
            ceiling: patCeiling,
            utcNow: _utcNow
        );

        effective.HasAnyGrant.Should().BeFalse();
    }

    [Fact]
    public void MembershipModeCeiling_StripsPlatformAllAndDescendantInheritance()
    {
        // TV-11: Standing MembershipMode confines strictly to ConfinedTenantId and strips PlatformAll / TenantHierarchy descendants.
        var grants = new[]
        {
            new BoundGrant(
                "crm.leads.read",
                TenantBinding.Platform(),
                RecordScopeKind.TenantAll,
                OrgConstraintSet.Unrestricted,
                ResourceConstraintSet.Unrestricted,
                RoleProvenance("Platform Admin")
            ),
            new BoundGrant(
                "crm.leads.read",
                TenantBinding.Hierarchy(_tenantA),
                RecordScopeKind.TenantAll,
                OrgConstraintSet.Unrestricted,
                ResourceConstraintSet.Unrestricted,
                RoleProvenance("Holding Admin", _tenantA)
            ),
        };

        var membershipCeiling = new GrantCeiling(
            ConfinedTenantId: _childTenantA1,
            IsMembershipMode: true
        );

        var effectiveInChild = _evaluator.Evaluate(
            grants,
            "crm.leads.read",
            _childTenantA1,
            ceiling: membershipCeiling,
            callerHierarchyDescendants: new HashSet<Guid> { _childTenantA1 },
            utcNow: _utcNow
        );

        effectiveInChild.HasAnyGrant.Should().BeFalse();
    }

    [Fact]
    public void MultiAxisOrgConstraints_RequireStrictConjunctionOfBranchAndDepartment()
    {
        // TV-12: Grant bound to Branch A AND Department X must fail when only one axis matches.
        var branchA = Guid.NewGuid();
        var branchB = Guid.NewGuid();
        var deptX = Guid.NewGuid();
        var deptY = Guid.NewGuid();

        var grants = new[]
        {
            new BoundGrant(
                "crm.accounts.read",
                TenantBinding.Exact(_tenantA),
                RecordScopeKind.TenantAll,
                new OrgConstraintSet(
                    AllowedBranchIds: new HashSet<Guid> { branchA },
                    AllowedDepartmentIds: new HashSet<Guid> { deptX }
                ),
                ResourceConstraintSet.Unrestricted,
                RoleProvenance("Branch A + Dept X Analyst", _tenantA)
            ),
        };

        var effective = _evaluator.Evaluate(grants, "crm.accounts.read", _tenantA, utcNow: _utcNow);

        _evaluator
            .MatchesRecord(
                effective,
                new RecordEvaluationContext(
                    _tenantA,
                    _callerId,
                    BranchId: branchA,
                    DepartmentId: deptX
                )
            )
            .Should()
            .BeTrue();

        _evaluator
            .MatchesRecord(
                effective,
                new RecordEvaluationContext(
                    _tenantA,
                    _callerId,
                    BranchId: branchA,
                    DepartmentId: deptY
                )
            )
            .Should()
            .BeFalse();

        _evaluator
            .MatchesRecord(
                effective,
                new RecordEvaluationContext(
                    _tenantA,
                    _callerId,
                    BranchId: branchB,
                    DepartmentId: deptX
                )
            )
            .Should()
            .BeFalse();
    }

    [Fact]
    public void UnassignedScope_MatchesOnlyNullOwnerRecords()
    {
        // TV-13: Unassigned triage scope matches OwnerUserId == null, never another rep's owned record.
        var grants = new[]
        {
            new BoundGrant(
                "crm.leads.read",
                TenantBinding.Exact(_tenantA),
                RecordScopeKind.Unassigned,
                OrgConstraintSet.Unrestricted,
                ResourceConstraintSet.Unrestricted,
                RoleProvenance("Inbound Triage Queue", _tenantA)
            ),
        };

        var effective = _evaluator.Evaluate(grants, "crm.leads.read", _tenantA, utcNow: _utcNow);

        _evaluator
            .MatchesRecord(
                effective,
                new RecordEvaluationContext(_tenantA, _callerId, OwnerUserId: null)
            )
            .Should()
            .BeTrue();

        _evaluator
            .MatchesRecord(
                effective,
                new RecordEvaluationContext(_tenantA, _callerId, OwnerUserId: _otherUserId)
            )
            .Should()
            .BeFalse();
    }

    [Fact]
    public void NoneScopeAndEmptyGrantSet_MustFailClosed()
    {
        // TV-14: RecordScopeKind.None and empty grant lists fail closed.
        var noneGrants = new[]
        {
            new BoundGrant(
                "crm.leads.read",
                TenantBinding.Exact(_tenantA),
                RecordScopeKind.None,
                OrgConstraintSet.Unrestricted,
                ResourceConstraintSet.Unrestricted,
                RoleProvenance("Denied", _tenantA)
            ),
        };

        var effective = _evaluator.Evaluate(
            noneGrants,
            "crm.leads.read",
            _tenantA,
            utcNow: _utcNow
        );
        effective.HasAnyGrant.Should().BeFalse();

        _evaluator
            .MatchesRecord(
                effective,
                new RecordEvaluationContext(_tenantA, _callerId, OwnerUserId: _callerId)
            )
            .Should()
            .BeFalse();
    }

    [Fact]
    public void ExpiredGrant_MustBePrunedAtEvaluationTime()
    {
        // TV-15: Any grant whose Provenance.ExpiresAtUtc <= utcNow is immediately dropped.
        var grants = new[]
        {
            new BoundGrant(
                "crm.opportunities.read",
                TenantBinding.Exact(_tenantA),
                RecordScopeKind.TenantAll,
                OrgConstraintSet.Unrestricted,
                ResourceConstraintSet.Unrestricted,
                RoleProvenance("Expired Manager Grant", _tenantA, expiresAtUtc: _utcNow)
            ),
        };

        var effective = _evaluator.Evaluate(
            grants,
            "crm.opportunities.read",
            _tenantA,
            utcNow: _utcNow
        );

        effective.HasAnyGrant.Should().BeFalse();
    }

    [Fact]
    public void OwnScope_ChecksOwnerCustodyNotCreatedByProvenance()
    {
        // TV-16: Own scope verifies OwnerUserId == CallerUserId, never CreatedByUserId when reassigned.
        var grants = new[]
        {
            new BoundGrant(
                "crm.opportunities.read",
                TenantBinding.Exact(_tenantA),
                RecordScopeKind.Own,
                OrgConstraintSet.Unrestricted,
                ResourceConstraintSet.Unrestricted,
                RoleProvenance("Private Sales Rep", _tenantA)
            ),
        };

        var effective = _evaluator.Evaluate(
            grants,
            "crm.opportunities.read",
            _tenantA,
            utcNow: _utcNow
        );

        var reassignedAway = new RecordEvaluationContext(
            TenantId: _tenantA,
            CallerUserId: _callerId,
            OwnerUserId: _otherUserId,
            CreatedByUserId: _callerId
        );

        var assignedToCaller = new RecordEvaluationContext(
            TenantId: _tenantA,
            CallerUserId: _callerId,
            OwnerUserId: _callerId,
            CreatedByUserId: _otherUserId
        );

        _evaluator.MatchesRecord(effective, reassignedAway).Should().BeFalse();
        _evaluator.MatchesRecord(effective, assignedToCaller).Should().BeTrue();
    }
}
