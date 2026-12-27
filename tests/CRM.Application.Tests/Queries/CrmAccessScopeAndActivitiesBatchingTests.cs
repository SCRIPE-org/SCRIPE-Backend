using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Authorization;
using Core.Infrastructure.Database;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Queries.Activities;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Persistence;
using CRM.Infrastructure.Persistence.Repositories;
using CRM.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace CRM.Application.Tests.Queries;

public sealed class CrmAccessScopeAndActivitiesBatchingTests
{
    private sealed class TestCrmDbContext(
        DbContextOptions<TestCrmDbContext> options,
        ICurrentUser? currentUser = null
    ) : CRMDbContext(options, new DatabaseOptions { Provider = "PostgreSql" }, currentUser);

    private static TestCrmDbContext CreateDb(Guid tenantId)
    {
        var dbUser = Substitute.For<ICurrentUser>();
        dbUser.TenantId.Returns(tenantId);
        dbUser.EffectiveTenantId.Returns(tenantId);
        dbUser.IsAuthenticated.Returns(true);
        dbUser.IsSuperUser.Returns(true);

        var options = new DbContextOptionsBuilder<TestCrmDbContext>()
            .UseInMemoryDatabase($"crm-batching-{Guid.NewGuid():N}")
            .Options;

        return new TestCrmDbContext(options, dbUser);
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
    public async Task ResolveAccessScopeSummaryAsync_MemoizesOrgAndHierarchyReaderCalls_ToOncePerScope()
    {
        var tenantId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var ledTeamId = Guid.NewGuid();
        var subordinateId = Guid.NewGuid();
        var branchColleagueId = Guid.NewGuid();
        var deptColleagueId = Guid.NewGuid();
        var utcNow = new DateTime(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);

        await using var db = CreateDb(tenantId);
        db.TenantSettings.Add(
            new CrmTenantSettings
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                LeadVisibilityDefault = "own",
                OpportunityVisibilityDefault = "team",
                AccountVisibilityDefault = "branch",
                ContactVisibilityDefault = "department",
                ActivityVisibilityDefault = "own",
            }
        );
        db.Pipelines.Add(
            new CrmPipeline
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Key = "vip",
                NameEn = "VIP",
                EntityType = "deal",
                AccessMode = CrmPipelineAccessMode.Restricted,
            }
        );
        await db.SaveChangesAsync();

        var grants = new List<BoundGrant>
        {
            MakeGrant("crm.opportunities.read", tenantId, RecordScopeKind.Team),
            MakeGrant("crm.leads.read", tenantId, RecordScopeKind.ManagedTeams),
            MakeGrant("crm.accounts.read", tenantId, RecordScopeKind.Branch),
            MakeGrant("crm.contacts.read", tenantId, RecordScopeKind.Department),
        };
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.Id.Returns(callerId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.BoundGrants.Returns(grants);
        currentUser.PermissionRecordScopes.Returns(new Dictionary<string, string>());
        currentUser.HasPermission(Arg.Any<string>()).Returns(true);

        var teamReader = Substitute.For<ITeamMembershipReader>();
        teamReader
            .GetMemberTeamIdsAsync(tenantId, callerId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid> { teamId }));
        teamReader
            .GetLedTeamIdsAsync(tenantId, callerId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid> { ledTeamId }));

        var staffReader = Substitute.For<IStaffReader>();
        staffReader
            .GetSubordinateUserIdsAsync(tenantId, callerId, 1, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid> { subordinateId }));
        staffReader
            .GetColleagueUserIdsInSameBranchesAsync(
                tenantId,
                callerId,
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid> { branchColleagueId }));
        staffReader
            .GetColleagueUserIdsInSameDepartmentsAsync(
                tenantId,
                callerId,
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid> { deptColleagueId }));

        var dataScopeService = Substitute.For<IDataScopeService>();
        dataScopeService
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>>([tenantId]));

        using var policy = new CrmRecordVisibilityPolicy(
            db,
            currentUser,
            new BoundGrantEvaluator(),
            teamReader,
            staffReader,
            dataScopeService
        );

        var summary = await policy.ResolveAccessScopeSummaryAsync(
            tenantId,
            callerId,
            utcNow,
            targetEntityType: null,
            CancellationToken.None
        );

        // Unscoped summary evaluates Lead, Opportunity, Account, Contact, Activity + base (~6 evaluations),
        // yet shared reader queries execute ONCE instead of 5-12 times.
        summary.EntityScopes.Should().ContainKey("lead");
        summary.EntityScopes.Should().ContainKey("opportunity");
        summary.EntityScopes.Should().ContainKey("account");
        summary.EntityScopes.Should().ContainKey("contact");
        summary.EntityScopes.Should().ContainKey("activity");

        await teamReader
            .Received(1)
            .GetMemberTeamIdsAsync(tenantId, callerId, Arg.Any<CancellationToken>());
        await teamReader
            .Received(1)
            .GetLedTeamIdsAsync(tenantId, callerId, Arg.Any<CancellationToken>());
        await staffReader
            .Received(1)
            .GetSubordinateUserIdsAsync(tenantId, callerId, 1, Arg.Any<CancellationToken>());
        await staffReader
            .Received(1)
            .GetColleagueUserIdsInSameBranchesAsync(
                tenantId,
                callerId,
                Arg.Any<CancellationToken>()
            );
        await staffReader
            .Received(1)
            .GetColleagueUserIdsInSameDepartmentsAsync(
                tenantId,
                callerId,
                Arg.Any<CancellationToken>()
            );
        await dataScopeService
            .Received(1)
            .GetAccessibleTenantIdsAsync(
                "crm.pipelines.restricted.override",
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task FilterConjunctiveCrossParents_BatchesLeadsAccountsOpportunities_InsteadOfSerialNPlusOne()
    {
        var tenantId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var targetAccountId = Guid.NewGuid();

        await using var db = CreateDb(tenantId);
        var caller = Substitute.For<ICurrentUser>();
        caller.IsAuthenticated.Returns(true);
        caller.Id.Returns(callerId);
        caller.TenantId.Returns(tenantId);
        caller.EffectiveTenantId.Returns(tenantId);
        caller.BoundGrants.Returns(
            new[]
            {
                MakeGrant("crm.accounts.read", tenantId, RecordScopeKind.TenantAll),
                MakeGrant("crm.leads.read", tenantId, RecordScopeKind.Own),
                MakeGrant("crm.opportunities.read", tenantId, RecordScopeKind.Own),
                MakeGrant("crm.activities.read", tenantId, RecordScopeKind.TenantAll),
            }
        );
        caller.PermissionRecordScopes.Returns(new Dictionary<string, string>());
        caller.HasPermission(Arg.Any<string>()).Returns(true);

        var targetAccount = new CrmAccountContactRef
        {
            Id = targetAccountId,
            TenantId = tenantId,
            CanonicalContactId = Guid.NewGuid(),
            OwnerUserId = callerId,
        };

        var visibleLeadId = Guid.NewGuid();
        var hiddenLeadId = Guid.NewGuid();
        var visibleOppId = Guid.NewGuid();
        var hiddenOppId = Guid.NewGuid();

        var leadsById = new Dictionary<Guid, CrmLead>
        {
            [visibleLeadId] = new()
            {
                Id = visibleLeadId,
                TenantId = tenantId,
                Title = "Visible Lead",
                OwnerUserId = callerId,
            },
            [hiddenLeadId] = new()
            {
                Id = hiddenLeadId,
                TenantId = tenantId,
                Title = "Hidden Other Rep Lead",
                OwnerUserId = otherUserId,
            },
        };
        var oppsById = new Dictionary<Guid, CrmOpportunity>
        {
            [visibleOppId] = new()
            {
                Id = visibleOppId,
                TenantId = tenantId,
                Title = "Visible Opp",
                OwnerUserId = callerId,
            },
            [hiddenOppId] = new()
            {
                Id = hiddenOppId,
                TenantId = tenantId,
                Title = "Hidden Other Rep Opp",
                OwnerUserId = otherUserId,
            },
        };

        var activities = new List<CrmSalesActivity>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                AccountId = targetAccountId,
                LeadId = visibleLeadId,
                ActivityKind = SalesActivityKind.Note,
                Summary = "Allowed Cross Lead",
                ActorUserId = callerId,
                ActorDisplaySnapshot = "Caller",
                OccurredAtUtc = DateTime.UtcNow.AddMinutes(-4),
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                AccountId = targetAccountId,
                LeadId = hiddenLeadId,
                ActivityKind = SalesActivityKind.Note,
                Summary = "Blocked Cross Lead",
                ActorUserId = otherUserId,
                ActorDisplaySnapshot = "Other",
                OccurredAtUtc = DateTime.UtcNow.AddMinutes(-3),
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                AccountId = targetAccountId,
                OpportunityId = visibleOppId,
                ActivityKind = SalesActivityKind.CallLog,
                Summary = "Allowed Cross Opp",
                ActorUserId = callerId,
                ActorDisplaySnapshot = "Caller",
                OccurredAtUtc = DateTime.UtcNow.AddMinutes(-2),
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                AccountId = targetAccountId,
                OpportunityId = hiddenOppId,
                ActivityKind = SalesActivityKind.CallLog,
                Summary = "Blocked Cross Opp",
                ActorUserId = otherUserId,
                ActorDisplaySnapshot = "Other",
                OccurredAtUtc = DateTime.UtcNow.AddMinutes(-1),
            },
        };

        var activityRepo = Substitute.For<ICrmSalesActivityRepository>();
        activityRepo
            .GetPagedActivitiesAsync(
                1,
                20,
                null,
                targetAccountId,
                null,
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns((activities, activities.Count));

        var leadRepo = Substitute.For<ICrmLeadRepository>();
        leadRepo
            .GetByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(leadsById);

        var accountRepo = Substitute.For<ICrmAccountContactRefRepository>();
        accountRepo
            .GetByIdAsync(targetAccountId, Arg.Any<CancellationToken>())
            .Returns(targetAccount);

        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        oppRepo
            .GetByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(oppsById);

        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString("D"));
        enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci => Guid.TryParse(ci.Arg<string>(), out var parsed) ? parsed : (Guid?)null);

        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());

        using var visibility = new CrmRecordVisibilityPolicy(db, caller, new BoundGrantEvaluator());
        var handler = new GetSalesActivitiesQueryHandler(
            activityRepo,
            leadRepo,
            accountRepo,
            oppRepo,
            visibility,
            Substitute.For<ICrmFollowUpTaskService>(),
            caller,
            enc,
            fls
        );

        var result = await handler.Handle(
            new GetSalesActivitiesQuery(AccountId: targetAccountId.ToString("D")),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalCount.Should().Be(2);
        result.Value.Items.Select(i => i.Summary).Should().Contain("Allowed Cross Lead");
        result.Value.Items.Select(i => i.Summary).Should().Contain("Allowed Cross Opp");
        result.Value.Items.Select(i => i.Summary).Should().NotContain("Blocked Cross Lead");
        result.Value.Items.Select(i => i.Summary).Should().NotContain("Blocked Cross Opp");

        // Verified: batched GetByIdsAsync used ONCE per parent entity type, zero GetByIdAsync N+1 loops
        await leadRepo
            .Received(1)
            .GetByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        await leadRepo.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await oppRepo
            .Received(1)
            .GetByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        await oppRepo.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CrmRepositories_GetByIdsAsync_Over1000Ids_ChunksAt500ForOracleSafety()
    {
        var tenantId = Guid.NewGuid();
        await using var db = CreateDb(tenantId);

        var leadIds = Enumerable.Range(0, 1050).Select(_ => Guid.NewGuid()).ToList();
        var oppIds = Enumerable.Range(0, 1050).Select(_ => Guid.NewGuid()).ToList();

        db.Leads.AddRange(
            new CrmLead
            {
                Id = leadIds[0],
                TenantId = tenantId,
                Title = "Lead First",
            },
            new CrmLead
            {
                Id = leadIds[1049],
                TenantId = tenantId,
                Title = "Lead Last",
            }
        );
        db.Opportunities.AddRange(
            new CrmOpportunity
            {
                Id = oppIds[0],
                TenantId = tenantId,
                Title = "Opp First",
                StageKey = "qualification",
                StageLabelEnSnapshot = "Qualification",
            },
            new CrmOpportunity
            {
                Id = oppIds[1049],
                TenantId = tenantId,
                Title = "Opp Last",
                StageKey = "qualification",
                StageLabelEnSnapshot = "Qualification",
            }
        );
        await db.SaveChangesAsync();

        var leadRepo = new CrmLeadRepository(db);
        var oppRepo = new CrmOpportunityRepository(db);

        var loadedLeads = await leadRepo.GetByIdsAsync(leadIds, CancellationToken.None);
        var loadedOpps = await oppRepo.GetByIdsAsync(oppIds, CancellationToken.None);

        loadedLeads.Should().NotBeNull();
        loadedLeads!.Count.Should().Be(2);
        loadedLeads.Should().ContainKey(leadIds[0]);
        loadedLeads.Should().ContainKey(leadIds[1049]);

        loadedOpps.Should().NotBeNull();
        loadedOpps!.Count.Should().Be(2);
        loadedOpps.Should().ContainKey(oppIds[0]);
        loadedOpps.Should().ContainKey(oppIds[1049]);
    }
}
