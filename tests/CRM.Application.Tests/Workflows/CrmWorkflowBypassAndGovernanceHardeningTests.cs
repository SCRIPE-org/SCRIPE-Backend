using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Domain.Enums;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Commands.Leads;
using CRM.Application.Commands.Opportunities;
using CRM.Application.Commands.Pipelines;
using CRM.Application.DTOs.Pipelines;
using CRM.Application.DTOs.Workflows;
using CRM.Application.Queries.Pipelines;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Events;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.DataExchange;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace CRM.Application.Tests.Workflows;

/// <summary>
/// Regression suite covering unified workflow enforcement across bypass paths, fail-closed
/// <c>pipe_role:*</c> queues, immutable principals, live CPQ quote verification, post-commit side
/// effects, template discovery, lazy seeding, and optimistic concurrency.
/// </summary>
public sealed class CrmWorkflowBypassAndGovernanceHardeningTests
{
    private static ICurrentUser BuildUser(
        Guid tenantId,
        Guid userId,
        string username,
        IReadOnlyList<string>? roles = null,
        params string[] permissions
    )
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.Id.Returns(userId);
        user.TenantId.Returns(tenantId);
        user.ContextTenantId.Returns(tenantId);
        user.EffectiveTenantId.Returns(tenantId);
        user.Username.Returns(username);
        user.IsSystemProtectedUser.Returns(false);
        user.IsSuperUser.Returns(false);
        user.Roles.Returns(roles ?? Array.Empty<string>());
        user.HasPermission(Arg.Any<string>())
            .Returns(ci =>
                permissions.Contains(ci.Arg<string>(), StringComparer.OrdinalIgnoreCase)
            );
        return user;
    }

    private static IIdEncryptionService CreateEncryptor()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString("D"));
        enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci => Guid.TryParse(ci.Arg<string>(), out var g) ? g : null);
        return enc;
    }

    private static IRestrictedFieldsResolver CreateEmptyFls()
    {
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        return fls;
    }

    private static ICrmRecordVisibilityPolicy AllowAllVisibility()
    {
        var vis = Substitute.For<ICrmRecordVisibilityPolicy>();
        vis.ResolveActiveGrantsAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(CrmActiveGrants.Empty);
        vis.CanViewRecordAsync(
                Arg.Any<ICrmScopedRecord>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        return vis;
    }

    [Fact]
    public void ResolveCallerWorkflowRoles_FailsClosedOnEmptyPipeRole_IgnoresJwtClaims_MatchesTeamIds()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var teamId = Guid.NewGuid();
        var enc = CreateEncryptor();

        var rolesJson = JsonSerializer.Serialize(
            new
            {
                crmRoles = new object[]
                {
                    new
                    {
                        key = "pipe_role:empty_queue",
                        nameEn = "Empty Approver Queue",
                        permissions = new[] { "crm.opportunities.stage" },
                    },
                    new
                    {
                        key = "pipe_role:name_claim_target",
                        nameEn = "Display Name Target",
                        memberNames = new[] { "Alice", "alice.spoof@club.org" },
                    },
                    new
                    {
                        key = "pipe_role:team_approvers",
                        nameEn = "Team Approvers",
                        memberTeamIds = new[] { teamId.ToString("D") },
                    },
                },
            }
        );

        var caller = BuildUser(
            tenantId,
            userId,
            "different.login",
            null,
            "crm.opportunities.stage"
        );
        caller.GetClaim("name").Returns("Alice");
        caller.GetClaim("full_name").Returns("Alice");
        caller.GetClaim("email").Returns("alice.spoof@club.org");

        var parsed = CrmWorkflowPrincipalResolver.ParseConfiguredRoles(rolesJson, enc);
        var resolved = CrmWorkflowPrincipalResolver.ResolveCallerWorkflowRoles(
            caller,
            parsed,
            enc,
            callerTeamIds: [teamId]
        );

        resolved.Should().NotContain("pipe_role:empty_queue");
        resolved.Should().NotContain("pipe_role:name_claim_target");
        resolved.Should().Contain("pipe_role:team_approvers");
    }

    [Fact]
    public void WorkflowEngine_PrincipalPipelineManager_AllowsOnlyWhenCallerManagesPipeline()
    {
        var engine = new UniversalWorkflowEngine();
        var spec = new WorkflowDefinitionSpec(
            Id: Guid.NewGuid().ToString("D"),
            Code: "restricted",
            EntityType: "deal",
            NameEn: "Restricted Deals",
            NameAr: "صفقات مقيدة",
            Version: 1,
            Stages:
            [
                new("proposal", 1, "in_progress", "Proposal"),
                new("negotiation", 2, "in_progress", "Negotiation"),
            ],
            Transitions:
            [
                new(
                    Id: "tr-mgr",
                    NameEn: "Manager Advance",
                    NameAr: "تقدم المدير",
                    FromStageKeys: ["proposal"],
                    ToStageKey: "negotiation",
                    Rules:
                    [
                        new(
                            "Restrict",
                            "restrict.roles_permissions",
                            new Dictionary<string, string>
                            {
                                ["principals"] = "principal:pipeline.manager",
                            }
                        ),
                    ]
                ),
            ]
        );

        var blockedCtx = new WorkflowEvaluationContext(
            CurrentStageKey: "proposal",
            TargetStageKey: "negotiation",
            ActorUserId: Guid.NewGuid(),
            IsPipelineManager: false
        );
        engine.EvaluateTransition(spec, blockedCtx).IsAllowed.Should().BeFalse();

        var allowedCtx = blockedCtx with { IsPipelineManager = true };
        engine.EvaluateTransition(spec, allowedCtx).IsAllowed.Should().BeTrue();
    }

    [Fact]
    public async Task CloseAndReopenOpportunity_EnforceConfiguredWorkflowTransitions()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var enc = CreateEncryptor();
        var fls = CreateEmptyFls();
        var vis = AllowAllVisibility();
        var uow = Substitute.For<ICRMUnitOfWork>();
        var idemp = Substitute.For<ICrmIdempotencyStore>();

        var pipelineId = Guid.NewGuid();
        var negStage = new CrmPipelineStage
        {
            Id = Guid.NewGuid(),
            PipelineId = pipelineId,
            TenantId = tenantId,
            StageKey = "default.negotiation",
            LabelEn = "Negotiation",
            SortOrder = 1,
            StatusCategory = "in_progress",
        };
        var wonStage = new CrmPipelineStage
        {
            Id = Guid.NewGuid(),
            PipelineId = pipelineId,
            TenantId = tenantId,
            StageKey = "default.closed_won",
            LabelEn = "Closed Won",
            SortOrder = 2,
            StatusCategory = "done",
        };
        var pipeline = new CrmPipeline
        {
            Id = pipelineId,
            TenantId = tenantId,
            Key = "default",
            EntityType = "deal",
            IsDefault = true,
            NameEn = "Default",
            NameAr = "قياسي",
            Stages = [negStage, wonStage],
            TransitionsJson = JsonSerializer.Serialize(
                new object[]
                {
                    new
                    {
                        id = "tr-win",
                        fromStageKeys = new[] { "default.negotiation" },
                        toStageKey = "default.closed_won",
                        direction = "forward",
                        nameEn = "Close Won",
                        nameAr = "إغلاق رابح",
                        catalogRules = new object[]
                        {
                            new
                            {
                                category = "Restrict",
                                ruleTypeKey = "restrict.roles_permissions",
                                parameters = new Dictionary<string, string>
                                {
                                    ["principals"] = "principal:pipeline.manager",
                                },
                            },
                        },
                    },
                    new
                    {
                        id = "tr-reopen",
                        fromStageKeys = new[] { "default.closed_won" },
                        toStageKey = "default.negotiation",
                        direction = "backward",
                        allowRollback = true,
                        nameEn = "Reopen Deal",
                        nameAr = "إعادة فتح الصفقة",
                        catalogRules = new object[]
                        {
                            new
                            {
                                category = "Restrict",
                                ruleTypeKey = "restrict.roles_permissions",
                                parameters = new Dictionary<string, string>
                                {
                                    ["principals"] = "principal:pipeline.manager",
                                },
                            },
                        },
                    },
                }
            ),
        };

        var opp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PipelineId = pipelineId,
            StageId = negStage.Id,
            StageKey = negStage.StageKey,
            StageLabelEnSnapshot = "Negotiation",
            LastActiveStageKey = negStage.StageKey,
            CanonicalContactId = Guid.NewGuid(),
            OwnerUserId = userId,
            Title = "Enterprise SaaS",
            Status = OpportunityStatus.Open,
            EstimatedAmount = 10000m,
            CurrencyCode = "SAR",
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        oppRepo.GetByIdWithTrackingAsync(opp.Id, Arg.Any<CancellationToken>()).Returns(opp);
        var pipeRepo = Substitute.For<ICrmPipelineRepository>();
        pipeRepo.GetByIdWithStagesAsync(pipelineId, Arg.Any<CancellationToken>()).Returns(pipeline);

        var caller = BuildUser(
            tenantId,
            userId,
            "rep@club.org",
            null,
            "crm.opportunities.close",
            "crm.opportunities.reopen"
        );

        var closeHandler = new CloseOpportunityCommandHandler(
            oppRepo,
            uow,
            idemp,
            caller,
            vis,
            enc,
            fls,
            pipelineRepository: pipeRepo
        );

        var closeRes = await closeHandler.Handle(
            new CloseOpportunityCommand(
                opp.Id.ToString("D"),
                OpportunityStatus.Won,
                CloseNotes: "Done closing deal",
                IdempotencyKey: "close-idem-key-123456"
            ),
            CancellationToken.None
        );

        closeRes.IsFailure.Should().BeTrue();
        closeRes.Error.Code.Should().Be("CRM_STAGE_OVERRIDE_FORBIDDEN");

        opp.CloseWon(
            "Won as manager",
            DateTime.UtcNow,
            userId,
            DealKind.NewBusiness,
            null,
            null,
            null
        );
        var reopenHandler = new ReopenOpportunityCommandHandler(
            oppRepo,
            pipeRepo,
            uow,
            idemp,
            caller,
            vis,
            enc,
            fls
        );
        var reopenRes = await reopenHandler.Handle(
            new ReopenOpportunityCommand(
                opp.Id.ToString("D"),
                "Need commercial changes",
                IdempotencyKey: "reopen-idem-key-123456"
            ),
            CancellationToken.None
        );

        reopenRes.IsFailure.Should().BeTrue();
        reopenRes.Error.Code.Should().Be("CRM_STAGE_OVERRIDE_FORBIDDEN");
    }

    [Fact]
    public async Task MoveOpportunityStage_QueriesLiveCatalogQuote_AndDefersPostCommitSideEffectsOnSaveFailure()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var enc = CreateEncryptor();
        var fls = CreateEmptyFls();
        var vis = AllowAllVisibility();
        var idemp = Substitute.For<ICrmIdempotencyStore>();

        var pipelineId = Guid.NewGuid();
        var stg1 = new CrmPipelineStage
        {
            Id = Guid.NewGuid(),
            PipelineId = pipelineId,
            TenantId = tenantId,
            StageKey = "default.qualification",
            LabelEn = "Qualification",
            SortOrder = 1,
            StatusCategory = "in_progress",
        };
        var stg2 = new CrmPipelineStage
        {
            Id = Guid.NewGuid(),
            PipelineId = pipelineId,
            TenantId = tenantId,
            StageKey = "default.proposal",
            LabelEn = "Proposal",
            SortOrder = 2,
            StatusCategory = "in_progress",
        };
        var pipeline = new CrmPipeline
        {
            Id = pipelineId,
            TenantId = tenantId,
            Key = "default",
            EntityType = "deal",
            IsDefault = true,
            NameEn = "Default",
            NameAr = "قياسي",
            Stages = [stg1, stg2],
            TransitionsJson = JsonSerializer.Serialize(
                new object[]
                {
                    new
                    {
                        id = "tr-prop",
                        fromStageKeys = new[] { "default.qualification" },
                        toStageKey = "default.proposal",
                        direction = "forward",
                        domainEventKey = "DealProposalSent",
                        nameEn = "Proposal",
                        nameAr = "العرض",
                        catalogRules = new object[]
                        {
                            new
                            {
                                category = "Validate",
                                ruleTypeKey = "validate.active_quote",
                                parameters = new Dictionary<string, string>(),
                            },
                            new
                            {
                                category = "PerformAction",
                                ruleTypeKey = "action.create_followup_task",
                                parameters = new Dictionary<string, string>
                                {
                                    ["taskSubject"] = "Send formal quote PDF",
                                    ["dueInDays"] = "2",
                                },
                            },
                            new
                            {
                                category = "PerformAction",
                                ruleTypeKey = "action.emit_event_webhook",
                                parameters = new Dictionary<string, string>(),
                            },
                        },
                    },
                }
            ),
        };

        var opp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PipelineId = pipelineId,
            StageId = stg1.Id,
            StageKey = stg1.StageKey,
            StageLabelEnSnapshot = "Qualification",
            OwnerUserId = ownerId,
            CanonicalContactId = Guid.NewGuid(),
            Title = "Club Annual License",
            Status = OpportunityStatus.Open,
            EstimatedAmount = 50000m,
            CurrencyCode = "SAR",
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        oppRepo.GetByIdWithTrackingAsync(opp.Id, Arg.Any<CancellationToken>()).Returns(opp);
        var pipeRepo = Substitute.For<ICrmPipelineRepository>();
        pipeRepo.GetByIdWithStagesAsync(pipelineId, Arg.Any<CancellationToken>()).Returns(pipeline);

        var quoteReader = Substitute.For<ICatalogQuoteLookupReader>();
        quoteReader
            .HasActiveQuoteAsync(
                tenantId,
                opp.CanonicalContactId,
                opp.Id,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var notifier = Substitute.For<INotificationService>();
        var followUpSvc = Substitute.For<ICrmFollowUpTaskService>();
        followUpSvc
            .CreateFollowUpWorkItemAsync(
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<Guid>(),
                Arg.Any<DateTime?>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Guid.NewGuid());
        var uow = Substitute.For<ICRMUnitOfWork>();

        var caller = BuildUser(
            tenantId,
            userId,
            "closer@club.org",
            null,
            "crm.opportunities.stage"
        );
        var deps = new CrmStageGovernanceDependencies(
            followUpTaskService: followUpSvc,
            notificationService: notifier,
            catalogQuoteLookupReader: quoteReader
        );

        var handler = new MoveOpportunityStageCommandHandler(
            oppRepo,
            pipeRepo,
            uow,
            idemp,
            caller,
            vis,
            enc,
            fls,
            activityRepository: Substitute.For<ICrmSalesActivityRepository>(),
            governanceDependencies: deps
        );

        // 1. Blocked when CatalogPricing reports no active quote
        var noQuoteRes = await handler.Handle(
            new MoveOpportunityStageCommand(
                opp.Id.ToString("D"),
                stg2.StageKey,
                IdempotencyKey: "quote-block-key-1234"
            ),
            CancellationToken.None
        );
        noQuoteRes.IsFailure.Should().BeTrue();
        noQuoteRes.Error.Code.Should().Be("CRM_ACTIVE_QUOTE_REQUIRED");

        // 2. When SaveChangesAsync fails, post-commit notifications & WorkManagement tasks do NOT execute
        quoteReader
            .HasActiveQuoteAsync(
                tenantId,
                opp.CanonicalContactId,
                opp.Id,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        uow.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns<int>(_ => throw new InvalidOperationException("Simulated DB failure"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.Handle(
                new MoveOpportunityStageCommand(
                    opp.Id.ToString("D"),
                    stg2.StageKey,
                    IdempotencyKey: "quote-fail-save-1234"
                ),
                CancellationToken.None
            )
        );

        await notifier
            .DidNotReceiveWithAnyArgs()
            .SendAsync(
                default!,
                default!,
                default,
                default,
                null,
                null,
                default,
                null,
                null,
                default,
                null,
                null,
                null,
                null,
                null
            );
        await followUpSvc
            .DidNotReceiveWithAnyArgs()
            .CreateFollowUpWorkItemAsync(
                default!,
                default,
                default!,
                default,
                default,
                null,
                default!,
                default!,
                default
            );

        // 3. When SaveChangesAsync succeeds, Outbox DomainEvent is queued and post-commit actions fire
        opp.StageId = stg1.Id;
        opp.StageKey = stg1.StageKey;
        opp.ClearDomainEvents();
        uow.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        var okRes = await handler.Handle(
            new MoveOpportunityStageCommand(
                opp.Id.ToString("D"),
                stg2.StageKey,
                IdempotencyKey: "quote-ok-save-123456"
            ),
            CancellationToken.None
        );
        okRes.IsSuccess.Should().BeTrue();
        opp.DomainEvents.Should().Contain(e => e is CrmWorkflowTransitionEvent);
        await followUpSvc
            .Received(1)
            .CreateFollowUpWorkItemAsync(
                "crm.opportunity",
                opp.Id,
                "Send formal quote PDF",
                Arg.Any<string?>(),
                ownerId,
                Arg.Any<DateTime?>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
        await notifier
            .Received(1)
            .SendAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                NotificationType.Info,
                NotificationTarget.User,
                ownerId,
                tenantId,
                NotificationCategory.General,
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>()
            );
    }

    [Fact]
    public async Task Pipelines_LazySeed_Templates_And_OptimisticConcurrency_WorkAsExpected()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var enc = CreateEncryptor();
        var caller = BuildUser(
            tenantId,
            userId,
            "admin@club.org",
            null,
            "crm.pipelines.read",
            "crm.pipelines.manage"
        );

        var pipeRepo = Substitute.For<ICrmPipelineRepository>();
        var defaultPipe = new CrmPipeline
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Key = "default",
            EntityType = "deal",
            IsDefault = true,
            NameEn = "Standard",
            NameAr = "قياسي",
            Stages = [],
        };
        defaultPipe.AdvanceRowVersion();
        pipeRepo
            .GetAllPipelinesAsync(Arg.Any<CancellationToken>())
            .Returns(Array.Empty<CrmPipeline>(), new[] { defaultPipe });

        var getAllHandler = new GetAllPipelinesQueryHandler(pipeRepo, caller, enc);
        var listRes = await getAllHandler.Handle(
            new GetAllPipelinesQuery(),
            CancellationToken.None
        );
        listRes.IsSuccess.Should().BeTrue();
        listRes.Value.Should().HaveCount(1);
        await pipeRepo.Received(1).EnsureSeedCatalogAsync(tenantId, Arg.Any<CancellationToken>());

        var tplProvider = Substitute.For<ICrmPipelineTemplateProvider>();
        tplProvider.GetTemplates().Returns(new List<PipelineDefinitionDto>());
        var tplHandler = new GetPipelineTemplatesQueryHandler(tplProvider, caller);
        var tplRes = await tplHandler.Handle(
            new GetPipelineTemplatesQuery(),
            CancellationToken.None
        );
        tplRes.IsSuccess.Should().BeTrue();

        pipeRepo
            .GetByIdWithStagesTrackingAsync(defaultPipe.Id, Arg.Any<CancellationToken>())
            .Returns(defaultPipe);
        var updateHandler = new UpdatePipelineCommandHandler(
            pipeRepo,
            Substitute.For<ICRMUnitOfWork>(),
            caller,
            enc
        );
        var conflictRes = await updateHandler.Handle(
            new UpdatePipelineCommand(
                defaultPipe.Id.ToString("D"),
                "Updated",
                null,
                [],
                ExpectedRowVersion: Convert.ToBase64String(new byte[] { 9, 9, 9, 9 })
            ),
            CancellationToken.None
        );
        conflictRes.IsFailure.Should().BeTrue();
        conflictRes.Error.Code.Should().Be("CRM_CONCURRENCY_CONFLICT");
    }

    [Fact]
    public async Task QualifyConvertUpdateLead_And_MoveLeadStage_EnforceWorkflowAndApprovals()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var approverId = Guid.NewGuid();
        var enc = CreateEncryptor();
        var fls = CreateEmptyFls();
        var vis = AllowAllVisibility();
        var uow = Substitute.For<ICRMUnitOfWork>();
        var idemp = Substitute.For<ICrmIdempotencyStore>();

        var pipelineId = Guid.NewGuid();
        var sNew = new CrmPipelineStage
        {
            Id = Guid.NewGuid(),
            PipelineId = pipelineId,
            TenantId = tenantId,
            StageKey = "lead.new",
            LabelEn = "New",
            SortOrder = 1,
            StatusCategory = "todo",
        };
        var sWorking = new CrmPipelineStage
        {
            Id = Guid.NewGuid(),
            PipelineId = pipelineId,
            TenantId = tenantId,
            StageKey = "lead.working",
            LabelEn = "Working",
            SortOrder = 2,
            StatusCategory = "in_progress",
        };
        var sQual = new CrmPipelineStage
        {
            Id = Guid.NewGuid(),
            PipelineId = pipelineId,
            TenantId = tenantId,
            StageKey = "lead.qualified",
            LabelEn = "Qualified",
            SortOrder = 3,
            StatusCategory = "in_progress",
        };
        var sConv = new CrmPipelineStage
        {
            Id = Guid.NewGuid(),
            PipelineId = pipelineId,
            TenantId = tenantId,
            StageKey = "lead.converted",
            LabelEn = "Converted",
            SortOrder = 4,
            StatusCategory = "done",
        };
        var leadPipeline = new CrmPipeline
        {
            Id = pipelineId,
            TenantId = tenantId,
            Key = "lead.default",
            EntityType = "lead",
            IsDefault = true,
            NameEn = "Lead Workflow",
            NameAr = "مسار العملاء",
            Stages = [sNew, sWorking, sQual, sConv],
            TransitionsJson = JsonSerializer.Serialize(
                new object[]
                {
                    new
                    {
                        id = "tr-l-work",
                        fromStageKeys = new[] { "lead.new" },
                        toStageKey = "lead.working",
                        direction = "forward",
                        nameEn = "Work Lead",
                        nameAr = "متابعة",
                        catalogRules = new object[]
                        {
                            new
                            {
                                category = "Restrict",
                                ruleTypeKey = "restrict.roles_permissions",
                                parameters = new Dictionary<string, string>
                                {
                                    ["principals"] = "principal:pipeline.manager",
                                },
                            },
                        },
                    },
                    new
                    {
                        id = "tr-l-qual",
                        fromStageKeys = new[] { "lead.new" },
                        toStageKey = "lead.qualified",
                        direction = "forward",
                        nameEn = "Qualify Lead",
                        nameAr = "تأهيل",
                        catalogRules = new object[]
                        {
                            new
                            {
                                category = "Restrict",
                                ruleTypeKey = "restrict.approval_required",
                                parameters = new Dictionary<string, string>
                                {
                                    ["principals"] = "pipe_role:deal_desk",
                                },
                            },
                        },
                    },
                    new
                    {
                        id = "tr-l-conv",
                        fromStageKeys = new[] { "lead.qualified" },
                        toStageKey = "lead.converted",
                        direction = "forward",
                        nameEn = "Convert Lead",
                        nameAr = "تحويل",
                        catalogRules = new object[]
                        {
                            new
                            {
                                category = "Restrict",
                                ruleTypeKey = "restrict.roles_permissions",
                                parameters = new Dictionary<string, string>
                                {
                                    ["principals"] = "principal:pipeline.manager",
                                },
                            },
                        },
                    },
                }
            ),
        };

        var settingsJson = JsonSerializer.Serialize(
            new
            {
                crmRoles = new object[]
                {
                    new
                    {
                        key = "pipe_role:deal_desk",
                        nameEn = "Deal Desk",
                        memberUserIds = new[] { approverId.ToString("D") },
                        maxApprovalThresholdAmount = 50000m,
                    },
                },
            }
        );

        var settingsRepo = Substitute.For<ICrmSettingsRepository>();
        settingsRepo
            .GetOrCreateTenantSettingsAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmTenantSettings { TenantId = tenantId, CustomFieldsConfigJson = settingsJson }
            );

        var deps = new CrmStageGovernanceDependencies(settingsRepository: settingsRepo);

        var lead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PipelineId = pipelineId,
            StageKey = "lead.new",
            Title = "Big Stadium Lead",
            OwnerUserId = userId,
            Status = LeadStatus.New,
            EstimatedValue = 120000m,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        var leadRepo = Substitute.For<ICrmLeadRepository>();
        leadRepo.GetByIdAsync(lead.Id, Arg.Any<CancellationToken>()).Returns(lead);
        leadRepo.GetByIdWithTrackingAsync(lead.Id, Arg.Any<CancellationToken>()).Returns(lead);
        var pipeRepo = Substitute.For<ICrmPipelineRepository>();
        pipeRepo
            .GetByIdWithStagesAsync(pipelineId, Arg.Any<CancellationToken>())
            .Returns(leadPipeline);
        pipeRepo
            .EnsureDefaultPipelineAsync(Arg.Any<CancellationToken>())
            .Returns(
                new CrmPipeline
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Key = "default",
                    EntityType = "deal",
                    NameEn = "Deal",
                    Stages =
                    [
                        new CrmPipelineStage
                        {
                            Id = Guid.NewGuid(),
                            StageKey = "default.discovery",
                            LabelEn = "Discovery",
                            SortOrder = 1,
                            StatusCategory = "todo",
                        },
                    ],
                }
            );

        // Generic user holding crm.approvals.decide but NOT pipe_role:deal_desk cannot bypass MoveLeadStage or QualifyLead!
        var genericApprover = BuildUser(
            tenantId,
            userId,
            "rep@club.org",
            null,
            "crm.leads.update",
            "crm.leads.qualify",
            "crm.approvals.decide",
            "crm.opportunities.create"
        );

        var moveHandler = new MoveLeadStageCommandHandler(
            leadRepo,
            pipeRepo,
            uow,
            genericApprover,
            enc,
            fls,
            visibilityPolicy: vis,
            governanceDependencies: deps
        );
        var moveBlocked = await moveHandler.Handle(
            new MoveLeadStageCommand(lead.Id.ToString("D"), "lead.qualified"),
            CancellationToken.None
        );
        moveBlocked.IsFailure.Should().BeTrue();
        moveBlocked.Error.Code.Should().Be("CRM_APPROVAL_REQUIRED");

        // Even real pipe_role:deal_desk user with 50k cap is blocked at 120k value on MoveLeadStage!
        var cappedApprover = BuildUser(
            tenantId,
            approverId,
            "desk@club.org",
            null,
            "crm.leads.update",
            "crm.leads.qualify",
            "crm.approvals.decide"
        );
        var cappedMoveHandler = new MoveLeadStageCommandHandler(
            leadRepo,
            pipeRepo,
            uow,
            cappedApprover,
            enc,
            fls,
            visibilityPolicy: vis,
            governanceDependencies: deps
        );
        var cappedBlocked = await cappedMoveHandler.Handle(
            new MoveLeadStageCommand(lead.Id.ToString("D"), "lead.qualified"),
            CancellationToken.None
        );
        cappedBlocked.IsFailure.Should().BeTrue();
        cappedBlocked.Error.Code.Should().Be("CRM_APPROVAL_REQUIRED");

        var qualHandler = new QualifyLeadCommandHandler(
            leadRepo,
            uow,
            idemp,
            genericApprover,
            vis,
            enc,
            fls,
            pipelineRepository: pipeRepo,
            governanceDependencies: deps
        );
        var qualBlocked = await qualHandler.Handle(
            new QualifyLeadCommand(
                lead.Id.ToString("D"),
                QualificationDecision.Qualified,
                IdempotencyKey: "qual-wf-key-12345"
            ),
            CancellationToken.None
        );
        qualBlocked.IsFailure.Should().BeTrue();
        qualBlocked.Error.Code.Should().Be("CRM_APPROVAL_REQUIRED");

        var updateHandler = new UpdateLeadCommandHandler(
            leadRepo,
            uow,
            genericApprover,
            vis,
            enc,
            fls,
            idemp,
            pipelineRepository: pipeRepo,
            governanceDependencies: deps
        );
        var updateBlocked = await updateHandler.Handle(
            new UpdateLeadCommand(
                lead.Id.ToString("D"),
                ExpectedRowVersion: Convert.ToBase64String(lead.RowVersion!),
                MarkWorking: true
            ),
            CancellationToken.None
        );
        updateBlocked.IsFailure.Should().BeTrue();
        updateBlocked.Error.Code.Should().Be("CRM_STAGE_OVERRIDE_FORBIDDEN");

        lead.Status = LeadStatus.Qualified;
        lead.StageKey = "lead.qualified";
        var convertHandler = new ConvertLeadToOpportunityCommandHandler(
            leadRepo,
            Substitute.For<ICrmOpportunityRepository>(),
            pipeRepo,
            Substitute.For<ICrmAccountContactRefRepository>(),
            Substitute.For<ICrmPersonContactRefRepository>(),
            Substitute.For<ICrmContactOperationCorrelationRepository>(),
            uow,
            idemp,
            genericApprover,
            vis,
            enc,
            fls,
            governanceDependencies: deps
        );
        var convertBlocked = await convertHandler.Handle(
            new ConvertLeadToOpportunityCommand(
                lead.Id.ToString("D"),
                "Deal",
                1000m,
                IdempotencyKey: "conv-wf-key-12345"
            ),
            CancellationToken.None
        );
        convertBlocked.IsFailure.Should().BeTrue();
        convertBlocked.Error.Code.Should().Be("CRM_STAGE_OVERRIDE_FORBIDDEN");
    }

    [Fact]
    public void DataExchangeWorkflowHelper_BlocksDisallowedImportTransitions()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var oppPipe = new CrmPipeline
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Key = "default",
            EntityType = "deal",
            NameEn = "Default",
            Stages =
            [
                new CrmPipelineStage
                {
                    Id = Guid.NewGuid(),
                    StageKey = "default.discovery",
                    LabelEn = "Discovery",
                    SortOrder = 1,
                    StatusCategory = "todo",
                },
                new CrmPipelineStage
                {
                    Id = Guid.NewGuid(),
                    StageKey = "default.negotiation",
                    LabelEn = "Negotiation",
                    SortOrder = 2,
                    StatusCategory = "in_progress",
                },
            ],
            TransitionsJson = JsonSerializer.Serialize(
                new object[]
                {
                    new
                    {
                        id = "tr-imp",
                        fromStageKeys = new[] { "default.discovery" },
                        toStageKey = "default.negotiation",
                        direction = "forward",
                        nameEn = "Advance",
                        catalogRules = new object[]
                        {
                            new
                            {
                                category = "Restrict",
                                ruleTypeKey = "restrict.roles_permissions",
                                parameters = new Dictionary<string, string>
                                {
                                    ["permissions"] = "crm.opportunities.stage.override",
                                },
                            },
                        },
                    },
                }
            ),
        };

        var opp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PipelineId = oppPipe.Id,
            StageKey = "default.discovery",
            EstimatedAmount = 100m,
        };
        var row = new Core.Application.DataExchange.DataExchangeRowPayload(
            SheetName: "Opportunities",
            RowNumber: 1,
            ExternalKey: "ext-1",
            Values: new Dictionary<string, string?> { ["StageKey"] = "default.negotiation" },
            ResolvedLookups: new Dictionary<string, Guid>()
        );
        var execCtx = new Core.Application.DataExchange.DataExchangeExecutionContext(
            TenantId: tenantId,
            ActorUserId: userId,
            JobId: Guid.NewGuid(),
            Mode: Core.Application.DataExchange.DataExchangeImportMode.Update,
            MappedFields: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "StageKey" },
            OnboardingMode: default,
            AllowCreateMissingLookups: false,
            TimeZoneId: "UTC",
            CancellationToken: CancellationToken.None
        );
        var caller = BuildUser(tenantId, userId, "rep@club.org", null, "crm.opportunities.update");

        var blocked = CrmDataExchangeWorkflowHelper.EvaluateOpportunityImportStageTransition(
            row,
            execCtx,
            opp,
            oppPipe,
            oppPipe.Stages.Last(),
            effectiveContactId: Guid.NewGuid(),
            parsedAmount: null,
            parsedCloseDate: null,
            caller
        );

        blocked.Should().NotBeNull();
        blocked!.Success.Should().BeFalse();
        blocked.ErrorCode.Should().Be("CRM_STAGE_OVERRIDE_FORBIDDEN");

        var leadPipe = new CrmPipeline
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Key = "lead.default",
            EntityType = "lead",
            NameEn = "Leads",
            Stages =
            [
                new CrmPipelineStage
                {
                    Id = Guid.NewGuid(),
                    StageKey = "lead.new",
                    LabelEn = "New",
                    SortOrder = 1,
                    StatusCategory = "todo",
                },
                new CrmPipelineStage
                {
                    Id = Guid.NewGuid(),
                    StageKey = "lead.qualified",
                    LabelEn = "Qualified",
                    SortOrder = 2,
                    StatusCategory = "in_progress",
                },
            ],
            TransitionsJson = JsonSerializer.Serialize(
                new object[]
                {
                    new
                    {
                        id = "tr-lead-imp",
                        fromStageKeys = new[] { "lead.new" },
                        toStageKey = "lead.qualified",
                        direction = "forward",
                        nameEn = "Qualify",
                        catalogRules = new object[]
                        {
                            new
                            {
                                category = "Restrict",
                                ruleTypeKey = "restrict.approval_required",
                                parameters = new Dictionary<string, string>
                                {
                                    ["principals"] = "pipe_role:deal_desk",
                                },
                            },
                        },
                    },
                }
            ),
        };
        var lead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PipelineId = leadPipe.Id,
            StageKey = "lead.new",
            Status = LeadStatus.New,
        };
        var leadBlocked = CrmDataExchangeWorkflowHelper.EvaluateLeadImportStatusTransition(
            row,
            execCtx,
            lead,
            leadPipe,
            LeadStatus.Qualified,
            QualificationDecision.Qualified,
            null,
            caller
        );

        leadBlocked.Should().NotBeNull();
        leadBlocked!.Success.Should().BeFalse();
        leadBlocked.ErrorCode.Should().Be("CRM_APPROVAL_REQUIRED");
    }
}
