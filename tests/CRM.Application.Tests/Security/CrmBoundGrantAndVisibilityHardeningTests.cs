using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Authorization;
using Core.Application.DataExchange;
using Core.Infrastructure.Database;
using CRM.Application.Abstractions;
using CRM.Application.Commands.Opportunities;
using CRM.Application.Commands.Pipelines;
using CRM.Application.Commands.Settings;
using CRM.Application.DTOs.Pipelines;
using CRM.Application.Queries.Accounts;
using CRM.Application.Queries.Activities;
using CRM.Application.Queries.Contacts;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.DataExchange;
using CRM.Infrastructure.Persistence;
using CRM.Infrastructure.Persistence.Repositories;
using CRM.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace CRM.Application.Tests.Security;

/// <summary>
/// Regression tests verifying Option D OWD persistence, parent_inherited activity defaults,
/// conjunctive activity isolation, restricted lead pipelines and downgrade guards, 404 oracle containment,
/// FLS contact search gating, ReportingTree write isolation, and closed-deal contact locks.
/// </summary>
public sealed class CrmBoundGrantAndVisibilityHardeningTests
{
    private static PostgreSqlCRMDbContext CreateCrmDb(Guid tenantId)
    {
        var dbUser = Substitute.For<ICurrentUser>();
        dbUser.TenantId.Returns(tenantId);
        dbUser.ContextTenantId.Returns(tenantId);
        dbUser.EffectiveTenantId.Returns(tenantId);
        dbUser.IsAuthenticated.Returns(true);
        dbUser.IsSuperUser.Returns(true);

        var options = new DbContextOptionsBuilder<PostgreSqlCRMDbContext>()
            .UseInMemoryDatabase("crm-hardening-" + Guid.NewGuid().ToString("N"))
            .Options;

        return new PostgreSqlCRMDbContext(
            options,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            dbUser
        );
    }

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
        user.BoundGrants.Returns(grants);
        user.Permissions.Returns(permissions);
        user.HasPermission(Arg.Any<string>())
            .Returns(ci =>
                permissions.Contains(ci.Arg<string>(), StringComparer.OrdinalIgnoreCase)
            );
        return user;
    }

    private static IIdEncryptionService CreatePassthroughEncryption()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString("D"));
        enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci => Guid.TryParse(ci.Arg<string>(), out var parsed) ? parsed : (Guid?)null);
        return enc;
    }

    private static BoundGrant MakeGrant(
        string actionCode,
        Guid tenantId,
        RecordScopeKind scope,
        string label = "Role"
    ) =>
        new(
            ActionCode: actionCode,
            TenantBinding: TenantBinding.Exact(tenantId),
            RecordScope: scope,
            OrgConstraints: OrgConstraintSet.Unrestricted,
            ResourceConstraints: ResourceConstraintSet.Unrestricted,
            Provenance: new GrantProvenance(GrantSourceKind.RolePermission, Guid.NewGuid(), label)
        );

    [Fact]
    public async Task CrmSettingsRepository_PersistsAllOwdAndInboundTeamFields()
    {
        var tenantId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        await using var db = CreateCrmDb(tenantId);
        var repo = new CrmSettingsRepository(db);

        await repo.UpdateTenantSettingsAsync(
            new CrmTenantSettings { TenantId = tenantId },
            CancellationToken.None
        );

        await repo.UpdateTenantSettingsAsync(
            new CrmTenantSettings
            {
                TenantId = tenantId,
                LeadVisibilityDefault = "team",
                OpportunityVisibilityDefault = "own",
                AccountVisibilityDefault = "tenant_all",
                ContactVisibilityDefault = "tenant_all",
                ActivityVisibilityDefault = "parent_inherited",
                DefaultInboundTeamId = teamId,
            },
            CancellationToken.None
        );

        db.ChangeTracker.Clear();
        var reloaded = await db.TenantSettings.SingleAsync(s => s.TenantId == tenantId);
        reloaded.LeadVisibilityDefault.Should().Be("team");
        reloaded.OpportunityVisibilityDefault.Should().Be("own");
        reloaded.AccountVisibilityDefault.Should().Be("tenant_all");
        reloaded.ContactVisibilityDefault.Should().Be("tenant_all");
        reloaded.ActivityVisibilityDefault.Should().Be("parent_inherited");
        reloaded.DefaultInboundTeamId.Should().Be(teamId);
    }

    [Fact]
    public async Task UpdateTenantSettings_AllowsParentInheritedForActivitiesOnly()
    {
        var tenantId = Guid.NewGuid();
        await using var db = CreateCrmDb(tenantId);
        var repo = new CrmSettingsRepository(db);
        var caller = CreateCaller(
            tenantId,
            Guid.NewGuid(),
            Array.Empty<BoundGrant>(),
            "crm.settings.manage"
        );
        var handler = new UpdateCrmTenantSettingsCommandHandler(repo, caller);

        var ok = await handler.Handle(
            new UpdateCrmTenantSettingsCommand(
                BaseCurrencyCode: "SAR",
                DefaultDealCurrencyCode: "SAR",
                AutoConvertAmountsToBase: true,
                ShowDualCurrencyBadges: false,
                StageGateStrictness: "strict",
                RequireVerifiedContactOnProposal: true,
                RequireCloseNotesOnWin: true,
                DefaultLeadSource: "Inbound",
                SlaLeadResponseHours: 24,
                StalledDealThresholdDays: 14,
                ActivityVisibilityDefault: "parent_inherited"
            ),
            CancellationToken.None
        );
        ok.IsSuccess.Should().BeTrue();
        ok.Value.TenantSettings.ActivityVisibilityDefault.Should().Be("parent_inherited");

        var invalid = await handler.Handle(
            new UpdateCrmTenantSettingsCommand(
                BaseCurrencyCode: "SAR",
                DefaultDealCurrencyCode: "SAR",
                AutoConvertAmountsToBase: true,
                ShowDualCurrencyBadges: false,
                StageGateStrictness: "strict",
                RequireVerifiedContactOnProposal: true,
                RequireCloseNotesOnWin: true,
                DefaultLeadSource: "Inbound",
                SlaLeadResponseHours: 24,
                StalledDealThresholdDays: 14,
                LeadVisibilityDefault: "parent_inherited"
            ),
            CancellationToken.None
        );
        invalid.IsSuccess.Should().BeFalse();
        invalid.Error.Code.Should().Be("CRM_INVALID_VISIBILITY_DEFAULT");
    }

    [Fact]
    public async Task RestrictedLeadPipeline_BlocksTenantAllWithoutAcl_AndDowngradeRequiresOverride()
    {
        var tenantId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var restrictedPipelineId = Guid.NewGuid();
        var utcNow = DateTime.UtcNow;
        await using var db = CreateCrmDb(tenantId);

        db.Pipelines.Add(
            new CrmPipeline
            {
                Id = restrictedPipelineId,
                TenantId = tenantId,
                Key = "restricted-leads",
                EntityType = "lead",
                NameEn = "VIP Leads",
                AccessMode = CrmPipelineAccessMode.Restricted,
                Stages =
                [
                    new CrmPipelineStage
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        PipelineId = restrictedPipelineId,
                        StageKey = "lead.new",
                        LabelEn = "New",
                        SortOrder = 1,
                    },
                ],
            }
        );
        var lead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            OwnerUserId = callerId,
            PipelineId = restrictedPipelineId,
            Title = "VIP Intake",
        };
        db.Leads.Add(lead);
        await db.SaveChangesAsync();

        var caller = CreateCaller(
            tenantId,
            callerId,
            [MakeGrant("crm.leads.read", tenantId, RecordScopeKind.TenantAll)],
            "crm.leads.read",
            "crm.pipelines.manage"
        );
        var policy = new CrmRecordVisibilityPolicy(db, caller, new BoundGrantEvaluator());

        var canViewBeforeAcl = await policy.CanViewRecordAsync(
            lead,
            tenantId,
            callerId,
            Array.Empty<Guid>(),
            utcNow,
            CrmGrantEntityType.Lead
        );
        canViewBeforeAcl.Should().BeFalse();

        // Downgrading Restricted -> Standard without crm.pipelines.restricted.override is forbidden
        var updateHandler = new UpdatePipelineCommandHandler(
            new CrmPipelineRepository(db),
            Substitute.For<ICRMUnitOfWork>(),
            caller,
            CreatePassthroughEncryption()
        );
        var downgradeDenied = await updateHandler.Handle(
            new UpdatePipelineCommand(
                restrictedPipelineId.ToString("D"),
                "VIP Leads",
                null,
                [new UpdatePipelineStageItemDto("lead.new", 1, "New", null, null, null)],
                AccessMode: "Standard"
            ),
            CancellationToken.None
        );
        downgradeDenied.IsSuccess.Should().BeFalse();

        // Adding Viewer ACL unlocks read visibility without elevating to ManagedPipelineIds
        db.PipelineAccessEntries.Add(
            new CrmPipelineAccess
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PipelineId = restrictedPipelineId,
                PrincipalKind = "User",
                PrincipalId = callerId,
                AccessLevel = CrmPipelineAccessLevel.Viewer,
                GrantedByUserId = Guid.NewGuid(),
                GrantedAtUtc = utcNow.AddMinutes(-1),
            }
        );
        await db.SaveChangesAsync();

        var grantsWithViewerAcl = await policy.ResolveActiveGrantsAsync(
            tenantId,
            callerId,
            utcNow,
            CrmGrantEntityType.Lead
        );
        grantsWithViewerAcl.AccessiblePipelineIds.Should().Contain(restrictedPipelineId);
        grantsWithViewerAcl.ManagedPipelineIds.Should().NotContain(restrictedPipelineId);
        policy
            .IsVisible(lead, tenantId, callerId, Array.Empty<Guid>(), grantsWithViewerAcl)
            .Should()
            .BeTrue();
    }

    [Fact]
    public async Task ReportingTree_AllowsRead_ButRefusesWriteAction()
    {
        var tenantId = Guid.NewGuid();
        var directorId = Guid.NewGuid();
        var repId = Guid.NewGuid();
        var utcNow = DateTime.UtcNow;
        await using var db = CreateCrmDb(tenantId);

        var staffReader = Substitute.For<IStaffReader>();
        staffReader
            .GetSubordinateUserIdsAsync(tenantId, directorId, 10, Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid> { repId });

        var caller = CreateCaller(
            tenantId,
            directorId,
            [
                MakeGrant("crm.opportunities.read", tenantId, RecordScopeKind.ReportingTree),
                MakeGrant("crm.opportunities.update", tenantId, RecordScopeKind.ReportingTree),
            ],
            "crm.opportunities.read",
            "crm.opportunities.update"
        );
        var policy = new CrmRecordVisibilityPolicy(
            db,
            caller,
            new BoundGrantEvaluator(),
            staffReader: staffReader
        );

        var subordinateOpp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PipelineId = Guid.NewGuid(),
            OwnerUserId = repId,
            Title = "Subordinate Deal",
        };

        var canRead = await policy.CanViewRecordAsync(
            subordinateOpp,
            tenantId,
            directorId,
            Array.Empty<Guid>(),
            utcNow,
            CrmGrantEntityType.Opportunity
        );
        var canWrite = await policy.CanPerformActionOnRecordAsync(
            subordinateOpp,
            tenantId,
            directorId,
            Array.Empty<Guid>(),
            utcNow,
            ["crm.opportunities.update"],
            CrmGrantEntityType.Opportunity
        );

        canRead.Should().BeTrue();
        canWrite.Should().BeFalse();
    }

    [Fact]
    public async Task ConjunctiveActivityIsolation_BlocksHiddenOpportunityActivityOnVisibleAccount()
    {
        var tenantId = Guid.NewGuid();
        var repId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var sharedAccountId = Guid.NewGuid();
        var restrictedPipelineId = Guid.NewGuid();
        var hiddenOppId = Guid.NewGuid();
        var visibleActivityId = Guid.NewGuid();
        var hiddenActivityId = Guid.NewGuid();
        var utcNow = DateTime.UtcNow;

        await using var db = CreateCrmDb(tenantId);

        db.AccountContactRefs.Add(
            new CrmAccountContactRef
            {
                Id = sharedAccountId,
                TenantId = tenantId,
                CanonicalContactId = Guid.NewGuid(),
                OwnerUserId = repId,
            }
        );
        db.Pipelines.Add(
            new CrmPipeline
            {
                Id = restrictedPipelineId,
                TenantId = tenantId,
                Key = "exec-restricted",
                EntityType = "deal",
                NameEn = "Restricted",
                AccessMode = CrmPipelineAccessMode.Restricted,
            }
        );
        db.Opportunities.Add(
            new CrmOpportunity
            {
                Id = hiddenOppId,
                TenantId = tenantId,
                PipelineId = restrictedPipelineId,
                AccountId = sharedAccountId,
                OwnerUserId = otherUserId,
                Title = "Confidential M&A",
                StageKey = "qualification",
                StageLabelEnSnapshot = "Qualification",
            }
        );
        db.SalesActivities.AddRange(
            new CrmSalesActivity
            {
                Id = visibleActivityId,
                TenantId = tenantId,
                AccountId = sharedAccountId,
                ActivityKind = SalesActivityKind.Note,
                Summary = "Public account check-in",
                ActorUserId = repId,
                ActorDisplaySnapshot = "Rep",
                OccurredAtUtc = utcNow.AddMinutes(-10),
            },
            new CrmSalesActivity
            {
                Id = hiddenActivityId,
                TenantId = tenantId,
                AccountId = sharedAccountId,
                OpportunityId = hiddenOppId,
                ActivityKind = SalesActivityKind.Note,
                Summary = "Secret M&A term sheet",
                ActorUserId = otherUserId,
                ActorDisplaySnapshot = "Exec",
                OccurredAtUtc = utcNow.AddMinutes(-5),
            }
        );
        await db.SaveChangesAsync();

        var rep = CreateCaller(
            tenantId,
            repId,
            [
                MakeGrant("crm.accounts.read", tenantId, RecordScopeKind.TenantAll),
                MakeGrant("crm.opportunities.read", tenantId, RecordScopeKind.TenantAll),
                MakeGrant("crm.activities.read", tenantId, RecordScopeKind.TenantAll),
            ],
            "crm.accounts.read",
            "crm.opportunities.read",
            "crm.activities.read"
        );
        var policy = new CrmRecordVisibilityPolicy(db, rep, new BoundGrantEvaluator());

        var provider = new CrmActivityDataExchangeProvider(
            db,
            currentUser: rep,
            visibilityPolicy: policy
        );
        var exportedIds = new List<string>();
        await foreach (
            var row in provider.ExportRowsAsync(
                new DataExchangeExportQuery(
                    TenantId: tenantId,
                    Search: null,
                    SelectedColumns: null,
                    Filters: null,
                    RestrictedFields: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                    MaxRows: 50
                ),
                CancellationToken.None
            )
        )
        {
            if (row.TryGetValue("Id", out var rowId) && rowId != null)
            {
                exportedIds.Add(rowId);
            }
        }
        exportedIds.Should().Contain(visibleActivityId.ToString());
        exportedIds.Should().NotContain(hiddenActivityId.ToString());

        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());
        var activityRepo = new CrmSalesActivityRepository(db);
        var handler = new GetSalesActivitiesQueryHandler(
            activityRepo,
            new CrmLeadRepository(db),
            new CrmAccountContactRefRepository(db),
            new CrmOpportunityRepository(db),
            policy,
            Substitute.For<ICrmFollowUpTaskService>(),
            rep,
            CreatePassthroughEncryption(),
            fls
        );
        var timelineResult = await handler.Handle(
            new GetSalesActivitiesQuery(AccountId: sharedAccountId.ToString("D")),
            CancellationToken.None
        );
        timelineResult.IsSuccess.Should().BeTrue();
        timelineResult
            .Value.Items.Select(i => i.ActivityId)
            .Should()
            .Contain(visibleActivityId.ToString("D"));
        timelineResult
            .Value.Items.Select(i => i.ActivityId)
            .Should()
            .NotContain(hiddenActivityId.ToString("D"));
    }

    [Fact]
    public async Task SingleRecordById_OutOfScope_ReturnsNotFoundInsteadOfForbiddenOracle()
    {
        var tenantId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        await using var db = CreateCrmDb(tenantId);

        db.AccountContactRefs.Add(
            new CrmAccountContactRef
            {
                Id = accountId,
                TenantId = tenantId,
                CanonicalContactId = Guid.NewGuid(),
                OwnerUserId = otherUserId,
            }
        );
        db.PersonContactRefs.Add(
            new CrmPersonContactRef
            {
                Id = contactId,
                TenantId = tenantId,
                PersonContactId = Guid.NewGuid(),
                OwnerUserId = otherUserId,
            }
        );
        await db.SaveChangesAsync();

        var caller = CreateCaller(
            tenantId,
            callerId,
            [
                MakeGrant("crm.accounts.read", tenantId, RecordScopeKind.Own),
                MakeGrant("crm.contacts.read", tenantId, RecordScopeKind.Own),
            ],
            "crm.accounts.read",
            "crm.contacts.read"
        );
        var policy = new CrmRecordVisibilityPolicy(db, caller, new BoundGrantEvaluator());
        var enc = CreatePassthroughEncryption();
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        var contactRead = Substitute.For<ICrmContactDirectoryReadService>();
        var accRepo = new CrmAccountContactRefRepository(db);
        var contactRepo = new CrmPersonContactRefRepository(db);
        var oppRepo = new CrmOpportunityRepository(db);

        var accHandler = new GetAccountByIdQueryHandler(
            accRepo,
            contactRepo,
            oppRepo,
            policy,
            caller,
            enc,
            contactRead,
            fls
        );
        var accResult = await accHandler.Handle(
            new GetAccountByIdQuery(accountId.ToString("D")),
            CancellationToken.None
        );
        accResult.IsSuccess.Should().BeFalse();
        accResult.Error.Code.Should().Be("CRM_ACCOUNT_NOT_FOUND");

        var contactHandler = new GetContactByIdQueryHandler(
            contactRepo,
            accRepo,
            oppRepo,
            policy,
            caller,
            enc,
            contactRead,
            fls
        );
        var contactResult = await contactHandler.Handle(
            new GetContactByIdQuery(contactId.ToString("D")),
            CancellationToken.None
        );
        contactResult.IsSuccess.Should().BeFalse();
        contactResult.Error.Code.Should().Be("CRM_CONTACT_NOT_FOUND");
    }

    [Fact]
    public async Task GetContacts_RestrictedEmailPhone_DisablesEmailAndPhoneContactSearch()
    {
        var tenantId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        await using var db = CreateCrmDb(tenantId);

        var caller = CreateCaller(
            tenantId,
            callerId,
            [MakeGrant("crm.contacts.read", tenantId, RecordScopeKind.TenantAll)],
            "crm.contacts.read"
        );
        var contactRead = Substitute.For<ICrmContactDirectoryReadService>();
        contactRead
            .SearchContactIdsAsync(
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<Guid>());
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync("crm.contacts", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(["email", "phone"], StringComparer.OrdinalIgnoreCase));

        var handler = new GetContactsQueryHandler(
            new CrmPersonContactRefRepository(db),
            new CrmAccountContactRefRepository(db),
            new CrmRecordVisibilityPolicy(db, caller, new BoundGrantEvaluator()),
            caller,
            CreatePassthroughEncryption(),
            contactRead,
            fls
        );

        var res = await handler.Handle(
            new GetContactsQuery(Search: "vip@example.com"),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeTrue();
        await contactRead
            .Received(1)
            .SearchContactIdsAsync(
                "vip@example.com",
                "Person",
                true,
                false,
                false,
                500,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task DealContactRole_ClosedOpportunity_RejectsAddAndRemove()
    {
        var tenantId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var oppId = Guid.NewGuid();
        await using var db = CreateCrmDb(tenantId);

        db.Opportunities.Add(
            new CrmOpportunity
            {
                Id = oppId,
                TenantId = tenantId,
                PipelineId = Guid.NewGuid(),
                OwnerUserId = ownerId,
                Title = "Closed Deal",
                StageKey = "closed_won",
                StageLabelEnSnapshot = "Closed Won",
                Status = OpportunityStatus.Won,
                ClosedAtUtc = DateTime.UtcNow.AddDays(-1),
            }
        );
        await db.SaveChangesAsync();

        var caller = CreateCaller(
            tenantId,
            ownerId,
            [MakeGrant("crm.opportunities.update", tenantId, RecordScopeKind.Own)],
            "crm.opportunities.update"
        );
        var policy = new CrmRecordVisibilityPolicy(db, caller, new BoundGrantEvaluator());
        var enc = CreatePassthroughEncryption();
        var oppRepo = new CrmOpportunityRepository(db);
        var uow = Substitute.For<ICRMUnitOfWork>();

        var addHandler = new AddDealContactRoleCommandHandler(oppRepo, policy, uow, caller, enc);
        var addRes = await addHandler.Handle(
            new AddDealContactRoleCommand(
                oppId.ToString("D"),
                Guid.NewGuid().ToString("D"),
                "Decision Maker"
            ),
            CancellationToken.None
        );
        addRes.IsSuccess.Should().BeFalse();
        addRes.Error.Code.Should().Be("CRM_DEAL_CLOSED");

        var removeHandler = new RemoveDealContactRoleCommandHandler(
            oppRepo,
            policy,
            uow,
            caller,
            enc
        );
        var removeRes = await removeHandler.Handle(
            new RemoveDealContactRoleCommand(oppId.ToString("D"), Guid.NewGuid().ToString("D")),
            CancellationToken.None
        );
        removeRes.IsSuccess.Should().BeFalse();
        removeRes.Error.Code.Should().Be("CRM_DEAL_CLOSED");
    }
}
