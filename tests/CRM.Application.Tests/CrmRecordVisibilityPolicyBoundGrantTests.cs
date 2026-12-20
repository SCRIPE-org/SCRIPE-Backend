using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure.Database;
using CRM.Application.Authorization;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using CRM.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests;

/// <summary>
/// Verification suite for Option D CRM Bound Grant visibility resolution,
/// Section 2B Mandatory Restricted Pipeline ACL gates, explicit manager grant entity-type isolation,
/// and SQL-composable <see cref="CrmViewNarrowingComposer"/> strict narrowing invariants.
/// </summary>
public sealed class CrmRecordVisibilityPolicyBoundGrantTests
{
    private sealed class TestCrmDbContext(
        DbContextOptions<TestCrmDbContext> options,
        ICurrentUser? currentUser = null
    ) : CRMDbContext(options, new DatabaseOptions(), currentUser);

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _foreignTenantId = Guid.NewGuid();
    private readonly Guid _callerId = Guid.NewGuid();
    private readonly Guid _otherUserId = Guid.NewGuid();
    private readonly DateTime _utcNow = new(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);

    private TestCrmDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<TestCrmDbContext>()
            .UseInMemoryDatabase($"crm-bound-grant-tests-{Guid.NewGuid():N}")
            .Options;
        return new TestCrmDbContext(options, CreateCurrentUser([]));
    }

    private ICurrentUser CreateCurrentUser(
        IReadOnlyList<BoundGrant> grants,
        bool isSuperAdmin = false,
        bool isSystemProtectedAdmin = false,
        params string[] permissions
    )
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.Id.Returns(_callerId);
        user.TenantId.Returns(_tenantId);
        user.IsSuperAdmin.Returns(isSuperAdmin);
        user.IsSystemProtectedAdmin.Returns(isSystemProtectedAdmin);
        user.BoundGrants.Returns(grants);
        user.PermissionRecordScopes.Returns(new Dictionary<string, string>());
        user.HasPermission(Arg.Any<string>())
            .Returns(ci =>
                permissions.Contains(ci.Arg<string>(), StringComparer.OrdinalIgnoreCase)
            );
        return user;
    }

    private static BoundGrant MakeGrant(
        string action,
        Guid tenantId,
        RecordScopeKind scope,
        string sourceLabel = "CRM Role"
    ) =>
        new(
            action,
            TenantBinding.Exact(tenantId),
            scope,
            OrgConstraintSet.Unrestricted,
            ResourceConstraintSet.Unrestricted,
            new GrantProvenance(
                GrantSourceKind.RolePermission,
                Guid.NewGuid(),
                sourceLabel,
                tenantId
            )
        );

    [Fact]
    public async Task ResolveActiveGrantsAsync_TenantAllGrant_ShowsStandardDealsAndBlocksRestrictedPipelineWithoutAcl()
    {
        await using var db = CreateDbContext();
        var standardPipelineId = Guid.NewGuid();
        var restrictedPipelineId = Guid.NewGuid();

        db.Pipelines.AddRange(
            new CrmPipeline
            {
                Id = standardPipelineId,
                TenantId = _tenantId,
                Key = "standard",
                NameEn = "Standard",
                EntityType = "deal",
                AccessMode = CrmPipelineAccessMode.Standard,
            },
            new CrmPipeline
            {
                Id = restrictedPipelineId,
                TenantId = _tenantId,
                Key = "exec-ma",
                NameEn = "Executive M&A",
                EntityType = "deal",
                AccessMode = CrmPipelineAccessMode.Restricted,
            }
        );
        await db.SaveChangesAsync();

        var currentUser = CreateCurrentUser([
            MakeGrant(
                "crm.opportunities.read",
                _tenantId,
                RecordScopeKind.TenantAll,
                "Sales Director"
            ),
        ]);
        var policy = new CrmRecordVisibilityPolicy(db, currentUser, new BoundGrantEvaluator());

        var activeGrants = await policy.ResolveActiveGrantsAsync(
            _tenantId,
            _callerId,
            _utcNow,
            CrmGrantEntityType.Opportunity
        );

        activeGrants.HasTenantAll.Should().BeTrue();
        activeGrants.EffectiveScope.Should().Be(RecordScopeNames.TenantAll);
        activeGrants.RestrictedPipelineIds.Should().Contain(restrictedPipelineId);

        var standardDeal = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PipelineId = standardPipelineId,
            OwnerUserId = _otherUserId,
            Title = "Standard Deal",
        };
        var restrictedDeal = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PipelineId = restrictedPipelineId,
            OwnerUserId = _otherUserId,
            Title = "Confidential M&A Deal",
        };

        var predicate = policy
            .BuildVisibilityPredicate<CrmOpportunity>(_tenantId, _callerId, [], activeGrants)
            .Compile();

        policy.IsVisible(standardDeal, _tenantId, _callerId, [], activeGrants).Should().BeTrue();
        predicate(standardDeal).Should().BeTrue();

        // Section 2B Mandatory Restricted Pipeline Gate: TenantAll MUST NOT bypass Restricted pipeline
        policy
            .IsVisible(restrictedDeal, _tenantId, _callerId, [], activeGrants)
            .Should()
            .BeFalse();
        predicate(restrictedDeal).Should().BeFalse();
    }

    [Fact]
    public async Task ResolveActiveGrantsAsync_RestrictedPipelineWithExplicitAclOrOverride_PermitsAccess()
    {
        await using var db = CreateDbContext();
        var restrictedPipelineId = Guid.NewGuid();

        db.Pipelines.Add(
            new CrmPipeline
            {
                Id = restrictedPipelineId,
                TenantId = _tenantId,
                Key = "exec-ma",
                NameEn = "Executive M&A",
                EntityType = "deal",
                AccessMode = CrmPipelineAccessMode.Restricted,
            }
        );
        db.PipelineAccessEntries.Add(
            new CrmPipelineAccess
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                PipelineId = restrictedPipelineId,
                PrincipalKind = "User",
                PrincipalId = _callerId,
                AccessLevel = CrmPipelineAccessLevel.Manager,
                GrantedByUserId = Guid.NewGuid(),
                GrantedAtUtc = _utcNow.AddDays(-1),
            }
        );
        await db.SaveChangesAsync();

        var repUser = CreateCurrentUser([
            MakeGrant(
                "crm.opportunities.read",
                _tenantId,
                RecordScopeKind.Own,
                "Private Sales Rep"
            ),
        ]);
        var policy = new CrmRecordVisibilityPolicy(db, repUser, new BoundGrantEvaluator());

        var activeGrants = await policy.ResolveActiveGrantsAsync(
            _tenantId,
            _callerId,
            _utcNow,
            CrmGrantEntityType.Opportunity
        );

        var restrictedDeal = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PipelineId = restrictedPipelineId,
            OwnerUserId = _otherUserId,
            Title = "Authorized Restricted Deal",
        };

        policy.IsVisible(restrictedDeal, _tenantId, _callerId, [], activeGrants).Should().BeTrue();
        policy
            .BuildVisibilityPredicate<CrmOpportunity>(_tenantId, _callerId, [], activeGrants)
            .Compile()(restrictedDeal)
            .Should()
            .BeTrue();
    }

    [Fact]
    public async Task ResolveActiveGrantsAsync_ForeignTenantTenantAllGrant_DoesNotLeakIntoActiveTenant()
    {
        await using var db = CreateDbContext();

        var user = CreateCurrentUser([
            MakeGrant(
                "crm.opportunities.read",
                _foreignTenantId,
                RecordScopeKind.TenantAll,
                "Foreign Admin"
            ),
            MakeGrant("crm.opportunities.read", _tenantId, RecordScopeKind.Own, "Local Rep"),
        ]);
        var policy = new CrmRecordVisibilityPolicy(db, user, new BoundGrantEvaluator());

        var activeGrants = await policy.ResolveActiveGrantsAsync(
            _tenantId,
            _callerId,
            _utcNow,
            CrmGrantEntityType.Opportunity
        );

        activeGrants.HasTenantAll.Should().BeFalse();
        activeGrants.EffectiveScope.Should().Be(RecordScopeNames.Own);
    }

    [Fact]
    public async Task ResolveActiveGrantsAsync_TeamAndManagedTeamsAndHrmsSubordinates_PopulateVisibilitySets()
    {
        await using var db = CreateDbContext();
        var ledTeamId = Guid.NewGuid();
        var directReportId = Guid.NewGuid();

        var teamReader = Substitute.For<ITeamMembershipReader>();
        teamReader
            .GetMemberTeamIdsAsync(_tenantId, _callerId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>()));
        teamReader
            .GetLedTeamIdsAsync(_tenantId, _callerId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid> { ledTeamId }));

        var staffReader = Substitute.For<IStaffReader>();
        staffReader
            .GetSubordinateUserIdsAsync(_tenantId, _callerId, 1, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid> { directReportId }));

        var managerUser = CreateCurrentUser([
            MakeGrant("crm.leads.read", _tenantId, RecordScopeKind.ManagedTeams, "Sales Manager"),
            MakeGrant("crm.leads.read", _tenantId, RecordScopeKind.DirectReports, "People Manager"),
        ]);

        var policy = new CrmRecordVisibilityPolicy(
            db,
            managerUser,
            new BoundGrantEvaluator(),
            teamReader,
            staffReader
        );

        var activeGrants = await policy.ResolveActiveGrantsAsync(
            _tenantId,
            _callerId,
            _utcNow,
            CrmGrantEntityType.Lead
        );

        activeGrants.HasTenantAll.Should().BeFalse();
        activeGrants.GrantedTeamIds.Should().Contain(ledTeamId);
        activeGrants.GrantedOwnerUserIds.Should().Contain(directReportId);
    }

    [Fact]
    public async Task ResolveActiveGrantsAsync_ManagerGrantTargetEntityType_PreventsCrossEntityLeakage()
    {
        await using var db = CreateDbContext();
        var grantedOwnerId = Guid.NewGuid();

        db.RecordManagerGrants.Add(
            new CrmRecordManagerGrant
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                ManagerUserId = _callerId,
                ScopeKind = ManagerGrantScopeKind.OwnerUser,
                TargetOwnerUserId = grantedOwnerId,
                TargetEntityType = CrmGrantEntityType.Lead,
                GrantedByUserId = Guid.NewGuid(),
                GrantedAtUtc = _utcNow.AddHours(-1),
            }
        );
        await db.SaveChangesAsync();

        var user = CreateCurrentUser([
            MakeGrant("crm.leads.read", _tenantId, RecordScopeKind.Own),
            MakeGrant("crm.opportunities.read", _tenantId, RecordScopeKind.Own),
        ]);
        var policy = new CrmRecordVisibilityPolicy(db, user, new BoundGrantEvaluator());

        var leadGrants = await policy.ResolveActiveGrantsAsync(
            _tenantId,
            _callerId,
            _utcNow,
            CrmGrantEntityType.Lead
        );
        var oppGrants = await policy.ResolveActiveGrantsAsync(
            _tenantId,
            _callerId,
            _utcNow,
            CrmGrantEntityType.Opportunity
        );

        leadGrants.GrantedOwnerUserIds.Should().Contain(grantedOwnerId);
        oppGrants.GrantedOwnerUserIds.Should().NotContain(grantedOwnerId);
    }

    [Fact]
    public void ViewNarrowingComposer_CanOnlyNarrowNeverWidenVisibilityCeiling()
    {
        var policy = new CrmRecordVisibilityPolicy(null!);
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt(Arg.Any<string>()).Returns((Guid?)null);

        // Caller only has Own visibility (no TenantAll)
        var ownCeiling = policy.BuildVisibilityPredicate<CrmOpportunity>(
            _tenantId,
            _callerId,
            [],
            CrmActiveGrants.Empty
        );

        var otherUserOpp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PipelineId = Guid.NewGuid(),
            OwnerUserId = _otherUserId,
            Title = "Peer Deal",
        };
        var ownOpp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PipelineId = Guid.NewGuid(),
            OwnerUserId = _callerId,
            Title = "Own Deal",
        };

        // Even if client passes scope="all" or ownerUserId=_otherUserId, Own ceiling MUST NOT widen
        var attemptWidenByAll = CrmViewNarrowingComposer
            .ApplyNarrowing(
                ownCeiling,
                _callerId,
                [],
                CrmActiveGrants.Empty,
                idEncryption,
                scope: "all"
            )
            .Compile();

        var attemptWidenByOwner = CrmViewNarrowingComposer
            .ApplyNarrowing(
                ownCeiling,
                _callerId,
                [],
                CrmActiveGrants.Empty,
                idEncryption,
                ownerUserId: _otherUserId.ToString()
            )
            .Compile();

        attemptWidenByAll(otherUserOpp).Should().BeFalse();
        attemptWidenByAll(ownOpp).Should().BeTrue();
        attemptWidenByOwner(otherUserOpp).Should().BeFalse();
        attemptWidenByOwner(ownOpp).Should().BeFalse();

        // Conversely, a TenantAll manager narrowing by scope="mine" sees ONLY ownOpp
        var tenantAllGrants = new CrmActiveGrants(
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            HasTenantAll: true
        );
        var tenantAllCeiling = policy.BuildVisibilityPredicate<CrmOpportunity>(
            _tenantId,
            _callerId,
            [],
            tenantAllGrants
        );
        var managerMineFilter = CrmViewNarrowingComposer
            .ApplyNarrowing(
                tenantAllCeiling,
                _callerId,
                [],
                tenantAllGrants,
                idEncryption,
                scope: "mine"
            )
            .Compile();

        managerMineFilter(ownOpp).Should().BeTrue();
        managerMineFilter(otherUserOpp).Should().BeFalse();
    }
}
