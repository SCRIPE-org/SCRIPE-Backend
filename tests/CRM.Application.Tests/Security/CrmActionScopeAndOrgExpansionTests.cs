using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure.Database;
using CRM.Application.Abstractions;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using CRM.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace CRM.Application.Tests.Security;

/// <summary>
/// Adversarial verification of per-action Bound Grant write enforcement, restricted pipeline
/// participant thresholds, and HRMS branch/department colleague scope expansion.
/// </summary>
public sealed class CrmActionScopeAndOrgExpansionTests
{
    private static PostgreSqlCRMDbContext CreateCrmDb(Guid tenantId)
    {
        var dbUser = Substitute.For<ICurrentUser>();
        dbUser.TenantId.Returns(tenantId);
        dbUser.ContextTenantId.Returns(tenantId);
        dbUser.EffectiveTenantId.Returns(tenantId);
        dbUser.IsAuthenticated.Returns(true);
        dbUser.IsSuperAdmin.Returns(true);

        var options = new DbContextOptionsBuilder<PostgreSqlCRMDbContext>()
            .UseInMemoryDatabase("crm-action-scope-" + Guid.NewGuid().ToString("N"))
            .Options;

        return new PostgreSqlCRMDbContext(
            options,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            dbUser
        );
    }

    private static BoundGrant MakeGrant(
        string actionCode,
        Guid tenantId,
        RecordScopeKind scope,
        string label
    ) =>
        new(
            ActionCode: actionCode,
            TenantBinding: TenantBinding.Exact(tenantId),
            RecordScope: scope,
            OrgConstraints: OrgConstraintSet.Unrestricted,
            ResourceConstraints: ResourceConstraintSet.Unrestricted,
            Provenance: new GrantProvenance(GrantSourceKind.RolePermission, Guid.NewGuid(), label)
        );

    private static ICurrentUser CreateCaller(
        Guid tenantId,
        Guid userId,
        IReadOnlyList<BoundGrant> grants,
        params string[] permissions
    )
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.Id.Returns(userId);
        user.TenantId.Returns(tenantId);
        user.ContextTenantId.Returns(tenantId);
        user.EffectiveTenantId.Returns(tenantId);
        user.IsSystemProtectedAdmin.Returns(false);
        user.IsSuperAdmin.Returns(false);
        user.BoundGrants.Returns(grants);
        user.PermissionRecordScopes.Returns(new Dictionary<string, string>());
        user.HasPermission(Arg.Any<string>())
            .Returns(ci =>
                permissions.Contains(ci.Arg<string>(), StringComparer.OrdinalIgnoreCase)
            );
        return user;
    }

    [Fact]
    public async Task ReadTenantAll_WithWriteOwn_AllowsViewingCoworkerDeal_ButBlocksWriteActions()
    {
        var tenantId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var coworkerId = Guid.NewGuid();
        var pipelineId = Guid.NewGuid();
        var utcNow = DateTime.UtcNow;

        await using var db = CreateCrmDb(tenantId);

        var grants = new List<BoundGrant>
        {
            MakeGrant(
                "crm.opportunities.read",
                tenantId,
                RecordScopeKind.TenantAll,
                "Regional Viewer"
            ),
            MakeGrant("crm.opportunities.update", tenantId, RecordScopeKind.Own, "Sales Rep"),
            MakeGrant("crm.opportunities.stage", tenantId, RecordScopeKind.Own, "Sales Rep"),
            MakeGrant("crm.records.assign", tenantId, RecordScopeKind.Own, "Sales Rep"),
        };

        var caller = CreateCaller(
            tenantId,
            callerId,
            grants,
            "crm.opportunities.read",
            "crm.opportunities.update",
            "crm.opportunities.stage",
            "crm.records.assign"
        );

        ICrmRecordVisibilityPolicy policy = new CrmRecordVisibilityPolicy(
            db,
            caller,
            new BoundGrantEvaluator()
        );

        var coworkerDeal = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PipelineId = pipelineId,
            OwnerUserId = coworkerId,
            Title = "Coworker Deal",
        };
        var ownDeal = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PipelineId = pipelineId,
            OwnerUserId = callerId,
            Title = "Own Deal",
        };

        // Can read coworker deal (read = tenant_all)
        var canReadCoworker = await policy.CanViewRecordAsync(
            coworkerDeal,
            tenantId,
            callerId,
            Array.Empty<Guid>(),
            utcNow,
            CrmGrantEntityType.Opportunity
        );
        canReadCoworker.Should().BeTrue();

        // CANNOT update, move stage, or reassign coworker deal (write = own)
        var canUpdateCoworker = await policy.CanPerformActionOnRecordAsync(
            coworkerDeal,
            tenantId,
            callerId,
            Array.Empty<Guid>(),
            utcNow,
            ["crm.opportunities.update"],
            CrmGrantEntityType.Opportunity
        );
        var canStageCoworker = await policy.CanPerformActionOnRecordAsync(
            coworkerDeal,
            tenantId,
            callerId,
            Array.Empty<Guid>(),
            utcNow,
            ["crm.opportunities.stage"],
            CrmGrantEntityType.Opportunity
        );
        var canAssignCoworker = await policy.CanPerformActionOnRecordAsync(
            coworkerDeal,
            tenantId,
            callerId,
            Array.Empty<Guid>(),
            utcNow,
            ["crm.records.assign", "crm.opportunities.update"],
            CrmGrantEntityType.Opportunity
        );

        canUpdateCoworker.Should().BeFalse();
        canStageCoworker.Should().BeFalse();
        canAssignCoworker.Should().BeFalse();

        // CAN update own deal
        var canUpdateOwn = await policy.CanPerformActionOnRecordAsync(
            ownDeal,
            tenantId,
            callerId,
            Array.Empty<Guid>(),
            utcNow,
            ["crm.opportunities.update"],
            CrmGrantEntityType.Opportunity
        );
        canUpdateOwn.Should().BeTrue();
    }

    [Fact]
    public async Task RestrictedPipeline_ViewerAcl_AllowsRead_ButBlocksWriteActions()
    {
        var tenantId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var pipelineId = Guid.NewGuid();
        var utcNow = DateTime.UtcNow;

        await using var db = CreateCrmDb(tenantId);
        db.Pipelines.Add(
            new CrmPipeline
            {
                Id = pipelineId,
                TenantId = tenantId,
                Key = "exec-deals",
                NameEn = "Executive Deals",
                NameAr = "صفقات تنفيذية",
                AccessMode = CrmPipelineAccessMode.Restricted,
            }
        );
        db.PipelineAccessEntries.Add(
            new CrmPipelineAccess
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PipelineId = pipelineId,
                PrincipalKind = "User",
                PrincipalId = callerId,
                AccessLevel = CrmPipelineAccessLevel.Viewer,
                GrantedByUserId = Guid.NewGuid(),
                GrantedAtUtc = utcNow.AddDays(-1),
            }
        );
        await db.SaveChangesAsync();

        var grants = new List<BoundGrant>
        {
            MakeGrant("crm.opportunities.read", tenantId, RecordScopeKind.TenantAll, "Manager"),
            MakeGrant("crm.opportunities.update", tenantId, RecordScopeKind.TenantAll, "Manager"),
        };

        var caller = CreateCaller(
            tenantId,
            callerId,
            grants,
            "crm.opportunities.read",
            "crm.opportunities.update"
        );
        ICrmRecordVisibilityPolicy policy = new CrmRecordVisibilityPolicy(
            db,
            caller,
            new BoundGrantEvaluator()
        );

        var deal = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PipelineId = pipelineId,
            OwnerUserId = callerId,
            Title = "Restricted Deal",
        };

        var canRead = await policy.CanViewRecordAsync(
            deal,
            tenantId,
            callerId,
            Array.Empty<Guid>(),
            utcNow,
            CrmGrantEntityType.Opportunity
        );
        var canWrite = await policy.CanPerformActionOnRecordAsync(
            deal,
            tenantId,
            callerId,
            Array.Empty<Guid>(),
            utcNow,
            ["crm.opportunities.update"],
            CrmGrantEntityType.Opportunity
        );

        canRead.Should().BeTrue();
        canWrite.Should().BeFalse();
    }

    [Fact]
    public async Task BranchAndDepartmentScopes_ExpandViaStaffReader_AndIsolateOtherOrgUnits()
    {
        var tenantId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var sameBranchColleagueId = Guid.NewGuid();
        var sameDeptColleagueId = Guid.NewGuid();
        var outsiderId = Guid.NewGuid();
        var utcNow = DateTime.UtcNow;

        await using var db = CreateCrmDb(tenantId);

        var staffReader = Substitute.For<IStaffReader>();
        staffReader
            .GetColleagueUserIdsInSameBranchesAsync(
                tenantId,
                callerId,
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<Guid> { sameBranchColleagueId });
        staffReader
            .GetColleagueUserIdsInSameDepartmentsAsync(
                tenantId,
                callerId,
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<Guid> { sameDeptColleagueId });

        var branchGrants = new List<BoundGrant>
        {
            MakeGrant("crm.leads.read", tenantId, RecordScopeKind.Branch, "Branch Manager"),
        };
        var branchCaller = CreateCaller(tenantId, callerId, branchGrants, "crm.leads.read");
        var branchPolicy = new CrmRecordVisibilityPolicy(
            db,
            branchCaller,
            new BoundGrantEvaluator(),
            staffReader: staffReader
        );

        var branchActive = await branchPolicy.ResolveActiveGrantsAsync(
            tenantId,
            callerId,
            utcNow,
            CrmGrantEntityType.Lead
        );
        branchActive.GrantedOwnerUserIds.Should().Contain(sameBranchColleagueId);
        branchActive.GrantedOwnerUserIds.Should().NotContain(sameDeptColleagueId);
        branchActive.GrantedOwnerUserIds.Should().NotContain(outsiderId);

        var deptGrants = new List<BoundGrant>
        {
            MakeGrant("crm.leads.read", tenantId, RecordScopeKind.Department, "Dept Head"),
        };
        var deptCaller = CreateCaller(tenantId, callerId, deptGrants, "crm.leads.read");
        var deptPolicy = new CrmRecordVisibilityPolicy(
            db,
            deptCaller,
            new BoundGrantEvaluator(),
            staffReader: staffReader
        );

        var deptActive = await deptPolicy.ResolveActiveGrantsAsync(
            tenantId,
            callerId,
            utcNow,
            CrmGrantEntityType.Lead
        );
        deptActive.GrantedOwnerUserIds.Should().Contain(sameDeptColleagueId);
        deptActive.GrantedOwnerUserIds.Should().NotContain(sameBranchColleagueId);
        deptActive.GrantedOwnerUserIds.Should().NotContain(outsiderId);
    }

    [Fact]
    public async Task WriteActionWithoutExplicitScope_FailsClosedToOwn_EvenWhenTenantOwdIsTenantAll()
    {
        var tenantId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var coworkerId = Guid.NewGuid();
        var utcNow = DateTime.UtcNow;

        await using var db = CreateCrmDb(tenantId);
        db.TenantSettings.Add(
            new CrmTenantSettings
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                LeadVisibilityDefault = RecordScopeNames.TenantAll,
                OpportunityVisibilityDefault = RecordScopeNames.TenantAll,
            }
        );
        await db.SaveChangesAsync();

        var caller = CreateCaller(
            tenantId,
            callerId,
            Array.Empty<BoundGrant>(),
            "crm.leads.read",
            "crm.leads.update"
        );
        ICrmRecordVisibilityPolicy policy = new CrmRecordVisibilityPolicy(
            db,
            caller,
            new BoundGrantEvaluator()
        );

        var coworkerLead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            OwnerUserId = coworkerId,
            FirstName = "Test",
            LastName = "Lead",
        };

        var canRead = await policy.CanViewRecordAsync(
            coworkerLead,
            tenantId,
            callerId,
            Array.Empty<Guid>(),
            utcNow,
            CrmGrantEntityType.Lead
        );
        var canWrite = await policy.CanPerformActionOnRecordAsync(
            coworkerLead,
            tenantId,
            callerId,
            Array.Empty<Guid>(),
            utcNow,
            ["crm.leads.update"],
            CrmGrantEntityType.Lead
        );

        canRead.Should().BeTrue();
        canWrite.Should().BeFalse();
    }
}
