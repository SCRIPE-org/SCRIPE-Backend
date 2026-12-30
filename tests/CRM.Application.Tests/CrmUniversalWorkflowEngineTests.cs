using AstraFlow.Assertions;
using Core.Application.Abstractions;
using CRM.Application.Abstractions;
using CRM.Application.Commands.Leads;
using CRM.Application.Commands.Opportunities;
using CRM.Application.Commands.Pipelines;
using CRM.Application.Common;
using CRM.Application.DTOs.Pipelines;
using CRM.Application.DTOs.Workflows;
using CRM.Application.Mapping;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Persistence.Seeding;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests;

public sealed class CrmUniversalWorkflowEngineTests
{
    private readonly UniversalWorkflowEngine _engine = new();

    private static WorkflowDefinitionSpec CreateSampleDealWorkflow(
        params WorkflowRuleSpec[] proposalRules
    )
    {
        return new WorkflowDefinitionSpec(
            Id: "wf-deal-enterprise",
            Code: "deal.enterprise",
            EntityType: "deal",
            NameEn: "Enterprise Sponsorship Workflow",
            NameAr: "مسار رعاية المؤسسات",
            Version: 3,
            Stages: new List<WorkflowStageSpec>
            {
                new(
                    "default.discovery",
                    1,
                    "todo",
                    "Discovery",
                    "استكشاف",
                    15,
                    5,
                    false,
                    new[] { "estimatedAmount" }
                ),
                new(
                    "default.qualification",
                    2,
                    "in_progress",
                    "Qualification",
                    "تأهيل",
                    35,
                    7,
                    false
                ),
                new(
                    "default.proposal",
                    3,
                    "in_progress",
                    "Proposal",
                    "عرض السعر",
                    75,
                    10,
                    false,
                    new[] { "canonicalContactId" }
                ),
                new("default.won", 4, "done", "Closed Won", "مغلق ناجح", 100, 0, false),
            },
            Transitions: new List<WorkflowTransitionSpec>
            {
                new(
                    Id: "tr-multi-to-proposal",
                    NameEn: "Submit Sponsorship Proposal",
                    NameAr: "تقديم عرض الرعاية",
                    FromStageKeys: new[] { "default.discovery", "default.qualification" },
                    ToStageKey: "default.proposal",
                    DomainEventKey: "ProposalSubmittedEvent",
                    AllowRollback: true,
                    Rules: proposalRules
                ),
                new(
                    Id: "tr-back-locked",
                    NameEn: "Locked Rollback",
                    NameAr: "تراجع مقفل",
                    FromStageKeys: new[] { "default.won" },
                    ToStageKey: "default.proposal",
                    AllowRollback: false
                ),
            }
        );
    }

    [Fact]
    public void EvaluateTransition_MultiSourceTransition_ShouldAllowFromAnyListedSourceStage()
    {
        var wf = CreateSampleDealWorkflow(
            new WorkflowRuleSpec("ValidateDetails", "validate.verified_contact")
        );

        var fromDiscovery = _engine.EvaluateTransition(
            wf,
            new WorkflowEvaluationContext(
                CurrentStageKey: "default.discovery",
                TargetStageKey: "default.proposal",
                HasVerifiedContact: true
            )
        );

        fromDiscovery.IsAllowed.Should().BeTrue();
        fromDiscovery.MatchedTransition!.Id.Should().Be("tr-multi-to-proposal");
        fromDiscovery.DomainEventToEmit.Should().Be("ProposalSubmittedEvent");

        var fromQualification = _engine.EvaluateTransition(
            wf,
            new WorkflowEvaluationContext(
                CurrentStageKey: "default.qualification",
                TargetStageKey: "default.proposal",
                HasVerifiedContact: true
            )
        );

        fromQualification.IsAllowed.Should().BeTrue();
        fromQualification.MatchedTransition!.Id.Should().Be("tr-multi-to-proposal");
    }

    [Fact]
    public void EvaluateTransition_RestrictRules_ApprovalSubtasksSeparationOfDutiesAndPriorStatus_ShouldEnforceCorrectly()
    {
        var actorId = Guid.NewGuid();
        var wf = CreateSampleDealWorkflow(
            new WorkflowRuleSpec("Restrict", "restrict.approval_required"),
            new WorkflowRuleSpec("Restrict", "restrict.subtasks_completed"),
            new WorkflowRuleSpec("Restrict", "restrict.separation_of_duties"),
            new WorkflowRuleSpec(
                "Restrict",
                "restrict.prior_status",
                new Dictionary<string, string> { ["requiredStageKey"] = "default.discovery" }
            ),
            new WorkflowRuleSpec(
                "Restrict",
                "restrict.field_value",
                new Dictionary<string, string>
                {
                    ["fieldKey"] = "estimatedAmount",
                    ["operator"] = "greater_than",
                    ["value"] = "50000",
                }
            )
        );

        // 1. Blocked when approval missing
        var noApproval = _engine.EvaluateTransition(
            wf,
            new WorkflowEvaluationContext(
                CurrentStageKey: "default.qualification",
                TargetStageKey: "default.proposal",
                HasManagerApproval: false
            )
        );
        noApproval.IsAllowed.Should().BeFalse();
        noApproval.ErrorCode.Should().Be("CRM_APPROVAL_REQUIRED");

        // 2. Blocked when activities incomplete
        var incompleteTasks = _engine.EvaluateTransition(
            wf,
            new WorkflowEvaluationContext(
                CurrentStageKey: "default.qualification",
                TargetStageKey: "default.proposal",
                HasManagerApproval: true,
                AllActivitiesCompleted: false
            )
        );
        incompleteTasks.IsAllowed.Should().BeFalse();
        incompleteTasks.ErrorCode.Should().Be("CRM_ACTIVITIES_INCOMPLETE");

        // 3. Blocked when Separation of Duties (same actor as last transition)
        var sameActor = _engine.EvaluateTransition(
            wf,
            new WorkflowEvaluationContext(
                CurrentStageKey: "default.qualification",
                TargetStageKey: "default.proposal",
                ActorUserId: actorId,
                LastTransitionActorUserId: actorId,
                HasManagerApproval: true,
                AllActivitiesCompleted: true
            )
        );
        sameActor.IsAllowed.Should().BeFalse();
        sameActor.ErrorCode.Should().Be("CRM_SEPARATION_OF_DUTIES");

        // 4. Allowed when all Restrict rules are satisfied
        var valid = _engine.EvaluateTransition(
            wf,
            new WorkflowEvaluationContext(
                CurrentStageKey: "default.qualification",
                TargetStageKey: "default.proposal",
                ActorUserId: actorId,
                LastTransitionActorUserId: Guid.NewGuid(),
                HasManagerApproval: true,
                AllActivitiesCompleted: true,
                VisitedStageKeys: new[] { "default.discovery" },
                RecordFields: new Dictionary<string, string?> { ["estimatedAmount"] = "125000" }
            )
        );
        valid.IsAllowed.Should().BeTrue();
    }

    [Fact]
    public void EvaluateTransition_BuyingCommitteeAndPostActions_ShouldValidateRoleAndEmitActions()
    {
        var wf = CreateSampleDealWorkflow(
            new WorkflowRuleSpec(
                "RequestInput",
                "input.prompt_fields",
                new Dictionary<string, string>
                {
                    ["fields"] = "custom:sponsor_tier,primaryContactRole",
                }
            ),
            new WorkflowRuleSpec("RequestInput", "input.require_reason_and_note"),
            new WorkflowRuleSpec(
                "ValidateDetails",
                "validate.buying_committee_role",
                new Dictionary<string, string> { ["role"] = "DecisionMaker" }
            ),
            new WorkflowRuleSpec(
                "ValidateDetails",
                "validate.financial_forecast",
                new Dictionary<string, string> { ["minAmount"] = "10000" }
            ),
            new WorkflowRuleSpec("PerformAction", "action.create_followup_task"),
            new WorkflowRuleSpec(
                "PerformAction",
                "action.emit_event_webhook",
                new Dictionary<string, string> { ["eventKey"] = "DealWonEvent" }
            )
        );

        // Missing DecisionMaker role in Buying Committee -> blocked
        var missingRole = _engine.EvaluateTransition(
            wf,
            new WorkflowEvaluationContext(
                CurrentStageKey: "default.qualification",
                TargetStageKey: "default.proposal",
                Reason: "Executive sponsor aligned",
                AuditNote: "Verified commercial terms",
                BuyingCommitteeRoles: new[] { "Technical" },
                EstimatedAmount: 50000m,
                TargetCloseDate: DateTime.UtcNow.AddDays(15)
            )
        );

        missingRole.IsAllowed.Should().BeFalse();
        missingRole.ErrorCode.Should().Be("CRM_BUYING_COMMITTEE_ROLE_REQUIRED");

        // With DecisionMaker present -> allowed and returns post-actions + prompt fields
        var allowed = _engine.EvaluateTransition(
            wf,
            new WorkflowEvaluationContext(
                CurrentStageKey: "default.qualification",
                TargetStageKey: "default.proposal",
                Reason: "Executive sponsor aligned",
                AuditNote: "Verified commercial terms",
                BuyingCommitteeRoles: new[] { "DecisionMaker", "Legal" },
                EstimatedAmount: 50000m,
                TargetCloseDate: DateTime.UtcNow.AddDays(15)
            )
        );

        allowed.IsAllowed.Should().BeTrue();
        allowed.RequiredPromptFields.Should().Contain("custom:sponsor_tier");
        allowed.RequiredPromptFields.Should().Contain("primaryContactRole");
        allowed.PostActionsToExecute.Should().Contain("action.create_followup_task");
        allowed.DomainEventToEmit.Should().Be("DealWonEvent");
    }

    [Fact]
    public void PlanStageReplacement_ShouldValidateAndReindexRemainingStages()
    {
        var wf = CreateSampleDealWorkflow();

        var plan = _engine.PlanStageReplacement(
            wf,
            stageKeyToRemove: "default.qualification",
            replacementStageKey: "default.discovery",
            activeRecordCount: 12
        );

        plan.IsValid.Should().BeTrue();
        plan.MigratedRecordCount.Should().Be(12);
        plan.RemainingStages.Should().HaveCount(3);
        plan.RemainingStages[0].SortOrder.Should().Be(1);
        plan.RemainingStages[1].SortOrder.Should().Be(2);
        plan.RemainingStages[2].SortOrder.Should().Be(3);
    }

    [Fact]
    public void CrmLead_MoveWorkflowStage_ShouldSynchronizeLeadStatusFromStageCategory()
    {
        var lead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            Title = "Academy Kit Sponsorship",
            Status = LeadStatus.New,
        };

        lead.MoveWorkflowStage(
            "lead.scouting_review",
            "in_progress",
            "Scouting Review",
            "مراجعة الكشافة"
        );
        lead.StageKey.Should().Be("lead.scouting_review");
        lead.Status.Should().Be(LeadStatus.Working);
        lead.EnteredStageAtUtc.Should().NotBeNull();

        lead.MoveWorkflowStage("lead.qualified", "in_progress", "Qualified", "مؤهل");
        lead.Status.Should().Be(LeadStatus.Qualified);

        lead.MoveWorkflowStage(
            "lead.converted",
            "done",
            "Converted",
            "تم التحويل",
            triggersDealConversion: true
        );
        lead.Status.Should().Be(LeadStatus.Converted);
    }

    [Fact]
    public async Task UpdateDefaultPipeline_WithAutoRowVersionAndMultiSourceTransitions_ShouldSucceed()
    {
        var tenantId = Guid.NewGuid();
        var pipelineRepo = Substitute.For<ICrmPipelineRepository>();
        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        var uow = Substitute.For<ICRMUnitOfWork>();
        var currentUser = Substitute.For<ICurrentUser>();
        var idEnc = Substitute.For<IIdEncryptionService>();

        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.HasPermission("crm.pipelines.manage").Returns(true);
        idEnc.Encrypt(Arg.Any<Guid>()).Returns("enc_id");

        var pipeline = new CrmPipeline
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Key = "default",
            NameEn = "Default Pipeline",
            Stages = new List<CrmPipelineStage>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    StageKey = "default.discovery",
                    SortOrder = 1,
                    LabelEn = "Discovery",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    StageKey = "default.proposal",
                    SortOrder = 2,
                    LabelEn = "Proposal",
                },
            },
        };
        pipelineRepo.GetDefaultPipelineAsync(Arg.Any<CancellationToken>()).Returns(pipeline);
        oppRepo
            .GetOpenWithoutContactAsync(Arg.Any<CancellationToken>())
            .Returns(new List<CrmOpportunity>());

        var handler = new UpdateDefaultPipelineCommandHandler(
            pipelineRepo,
            oppRepo,
            uow,
            currentUser,
            idEnc
        );
        var cmd = new UpdateDefaultPipelineCommand(
            NameEn: "Dynamic 3-Stage Pipeline",
            NameAr: "مسار ديناميكي",
            Stages: new List<UpdatePipelineStageItemDto>
            {
                new(
                    "default.discovery",
                    1,
                    "Discovery",
                    "استكشاف",
                    20,
                    null,
                    StatusCategory: "todo",
                    SlaTargetDays: 5,
                    CanvasX: 120,
                    CanvasY: 160
                ),
                new(
                    "default.qualification",
                    2,
                    "Qualification",
                    "تأهيل",
                    50,
                    null,
                    StatusCategory: "in_progress",
                    SlaTargetDays: 7,
                    CanvasX: 380,
                    CanvasY: 160
                ),
                new(
                    "default.proposal",
                    3,
                    "Proposal",
                    "عرض السعر",
                    85,
                    new[] { "canonicalContactId", "validate:buying_committee_role" },
                    StatusCategory: "done",
                    SlaTargetDays: 10,
                    CanvasX: 640,
                    CanvasY: 160,
                    TriggerDealConversion: true
                ),
            },
            ExpectedRowVersion: "auto",
            AllowDynamicStages: true,
            TransitionsJson: "[{\"id\":\"tr-multi\",\"fromStageKeys\":[\"default.discovery\",\"default.qualification\"],\"toStageKey\":\"default.proposal\",\"nameEn\":\"Submit Proposal\",\"domainEventKey\":\"DealWonEvent\",\"triggers\":[\"quote_accepted\"],\"catalogRules\":[{\"id\":\"r-1\",\"category\":\"ValidateDetails\",\"ruleTypeKey\":\"validate.buying_committee_role\",\"titleEn\":\"Require Decision Maker\"}]}]"
        );

        var res = await handler.Handle(cmd, CancellationToken.None);
        res.IsSuccess.Should().BeTrue();
        res.Value.Version.Should().Be(2);
        res.Value.Stages.Should().HaveCount(3);
        res.Value.Stages[0].StatusCategory.Should().Be("todo");
        res.Value.Stages[0].SlaTargetDays.Should().Be(5);
        res.Value.Stages[2].TriggerDealConversion.Should().HaveValue().Which.Should().BeTrue();

        pipeline.Transitions.Should().HaveCount(1);
        var persistedTransition = pipeline.Transitions.First();
        persistedTransition.NameEn.Should().Be("Submit Proposal");
        persistedTransition.DomainEventKey.Should().Be("DealWonEvent");
        persistedTransition.TriggersJson.Should().Contain("quote_accepted");
        persistedTransition.Rules.Should().HaveCount(1);
        persistedTransition.Rules.First().RuleTypeKey.Should().Be("validate.buying_committee_role");
    }

    [Fact]
    public void PermittedExitFieldKeys_ShouldAllowCustomFieldKeysAndLeadExitKeys()
    {
        CRM.Application.Common.PermittedExitFieldKeys.IsValid("custom:sponsorshipTier")
            .Should()
            .BeTrue();
        CRM.Application.Common.PermittedExitFieldKeys.IsValid("leadPhoneOrEmail").Should().BeTrue();
        CRM.Application.Common.PermittedExitFieldKeys.IsValid("leadBantNotes").Should().BeTrue();
        CRM.Application.Common.PermittedExitFieldKeys.IsValid("custom:").Should().BeFalse();
    }

    [Fact]
    public async Task MoveOpportunityStage_WhenTransitionDeletedFromConfiguredGraph_ShouldBlockAdjacentMoveWithNotAllowed()
    {
        var tenantId = Guid.NewGuid();
        var oppId = Guid.NewGuid();
        var pipeline = new CrmPipeline
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Key = "default",
            NameEn = "Default Pipeline",
            TransitionsJson =
                "[{\"id\":\"t-2-3\",\"fromStageKey\":\"default.qualification\",\"toStageKey\":\"default.proposal\"}]",
            Stages = new List<CrmPipelineStage>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    StageKey = "default.discovery",
                    SortOrder = 1,
                    LabelEn = "Discovery",
                    RequiredExitFieldsJson = "[\"custom:sponsorTier\"]",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    StageKey = "default.qualification",
                    SortOrder = 2,
                    LabelEn = "Qualification",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    StageKey = "default.proposal",
                    SortOrder = 3,
                    LabelEn = "Proposal",
                },
            },
        };

        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = tenantId,
            Title = "Strict Graph Deal",
            PipelineId = pipeline.Id,
            StageId = pipeline.Stages.First().Id,
            StageKey = "default.discovery",
            StageLabelEnSnapshot = "Discovery",
            Status = OpportunityStatus.Open,
            ExitChecklistJson = "{\"customFields\":{\"sponsorTier\":\"Gold\"}}",
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        var pipeRepo = Substitute.For<ICrmPipelineRepository>();
        var uow = Substitute.For<ICRMUnitOfWork>();
        var idemp = Substitute.For<ICrmIdempotencyStore>();
        var user = Substitute.For<ICurrentUser>();
        var vis = Substitute.For<ICrmRecordVisibilityPolicy>();
        var idEnc = Substitute.For<IIdEncryptionService>();
        var rest = Substitute.For<IRestrictedFieldsResolver>();

        user.EffectiveTenantId.Returns(tenantId);
        user.Id.Returns(Guid.NewGuid());
        user.HasPermission("crm.opportunities.stage").Returns(true);
        user.HasPermission("crm.opportunities.stage.override").Returns(true);
        idEnc.TryDecrypt(Arg.Any<string>()).Returns(oppId);
        idEnc.Encrypt(Arg.Any<Guid>()).Returns("enc_id");
        oppRepo.GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>()).Returns(opp);
        pipeRepo
            .GetByIdWithStagesAsync(pipeline.Id, Arg.Any<CancellationToken>())
            .Returns(pipeline);
        vis.CanViewRecordAsync(
                Arg.Any<CrmOpportunity>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        rest.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());

        var handler = new MoveOpportunityStageCommandHandler(
            oppRepo,
            pipeRepo,
            uow,
            idemp,
            user,
            vis,
            idEnc,
            rest,
            workflowEngine: _engine
        );

        var blockedResult = await handler.Handle(
            new MoveOpportunityStageCommand(
                OpportunityId: "enc_id",
                TargetStageKey: "default.qualification",
                IdempotencyKey: Guid.NewGuid().ToString()
            ),
            CancellationToken.None
        );

        blockedResult.IsSuccess.Should().BeFalse();
        blockedResult.Error.Code.Should().Be("CRM_WORKFLOW_TRANSITION_NOT_ALLOWED");
    }

    [Fact]
    public async Task MoveLeadStage_WithCustomStageAndDealConversionTrigger_ShouldUpdateStageAndSignalConversion()
    {
        var tenantId = Guid.NewGuid();
        var leadId = Guid.NewGuid();
        var pipeline = new CrmPipeline
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Key = "lead-inbound",
            EntityType = "lead",
            NameEn = "Inbound Lead Qualification",
            IsActive = true,
            TransitionsJson =
                "[{\"id\":\"t-lead-1\",\"fromStageKey\":\"lead.new\",\"toStageKey\":\"lead.qualified\",\"triggerDealConversion\":true}]",
            Stages = new List<CrmPipelineStage>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    StageKey = "lead.new",
                    SortOrder = 1,
                    LabelEn = "New Inquiry",
                    StatusCategory = "todo",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    StageKey = "lead.qualified",
                    SortOrder = 2,
                    LabelEn = "Qualified Sponsor",
                    StatusCategory = "done",
                    TriggerDealConversion = true,
                },
            },
        };

        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = tenantId,
            Title = "New Stadium Naming Lead",
            Status = LeadStatus.New,
            StageKey = "lead.new",
            Email = "sponsor@example.com",
        };

        var leadRepo = Substitute.For<ICrmLeadRepository>();
        var pipeRepo = Substitute.For<ICrmPipelineRepository>();
        var uow = Substitute.For<ICRMUnitOfWork>();
        var user = Substitute.For<ICurrentUser>();
        var idEnc = Substitute.For<IIdEncryptionService>();
        var rest = Substitute.For<IRestrictedFieldsResolver>();

        user.EffectiveTenantId.Returns(tenantId);
        user.Id.Returns(Guid.NewGuid());
        user.HasPermission("crm.leads.update").Returns(true);
        idEnc.TryDecrypt(Arg.Any<string>()).Returns(leadId);
        idEnc.Encrypt(Arg.Any<Guid>()).Returns("enc_lead");
        leadRepo.GetByIdAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);
        leadRepo.GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);
        pipeRepo.GetActivePipelineAsync("lead", Arg.Any<CancellationToken>()).Returns(pipeline);
        rest.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());

        var handler = new CRM.Application.Commands.Leads.MoveLeadStageCommandHandler(
            leadRepo,
            pipeRepo,
            uow,
            user,
            idEnc,
            rest,
            _engine
        );

        var result = await handler.Handle(
            new CRM.Application.Commands.Leads.MoveLeadStageCommand(
                LeadId: "enc_lead",
                TargetStageKey: "lead.qualified",
                IdempotencyKey: Guid.NewGuid().ToString()
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.StageKey.Should().Be("lead.qualified");
        result.Value.TriggerDealConversion.Should().BeTrue();
        lead.Status.Should().Be(LeadStatus.Converted);
    }

    [Fact]
    public async Task MoveOpportunityStage_WithRelationalBuyingCommitteeRoleAndPromptedCustomField_ShouldValidateBoth()
    {
        var tenantId = Guid.NewGuid();
        var oppId = Guid.NewGuid();
        var pipelineId = Guid.NewGuid();
        var transitionId = Guid.NewGuid();

        var pipeline = new CrmPipeline
        {
            Id = pipelineId,
            TenantId = tenantId,
            Key = "default",
            NameEn = "Enterprise Pipeline",
            Stages = new List<CrmPipelineStage>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    StageKey = "default.discovery",
                    SortOrder = 1,
                    LabelEn = "Discovery",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    StageKey = "default.qualification",
                    SortOrder = 2,
                    LabelEn = "Qualification",
                },
            },
            Transitions = new List<CrmPipelineTransition>
            {
                new()
                {
                    Id = transitionId,
                    TenantId = tenantId,
                    PipelineId = pipelineId,
                    NameEn = "Advance to Qualification",
                    FromStageKeysJson = "[\"default.discovery\"]",
                    ToStageKey = "default.qualification",
                    Rules = new List<CrmPipelineRule>
                    {
                        new()
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            TransitionId = transitionId,
                            Category = "ValidateDetails",
                            RuleTypeKey = "validate.buying_committee_role",
                            TitleEn = "Require Decision Maker",
                            ConfigurationJson = "{\"role\":\"DecisionMaker\"}",
                            SortOrder = 1,
                        },
                        new()
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            TransitionId = transitionId,
                            Category = "RequestInput",
                            RuleTypeKey = "input.prompt_fields",
                            TitleEn = "Prompt Sponsor Tier",
                            ConfigurationJson = "{\"fields\":\"custom:sponsorTier\"}",
                            SortOrder = 2,
                        },
                    },
                },
            },
        };

        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = tenantId,
            Title = "Relational Committee & Prompt Test",
            PipelineId = pipelineId,
            StageId = pipeline.Stages.First().Id,
            StageKey = "default.discovery",
            StageLabelEnSnapshot = "Discovery",
            Status = OpportunityStatus.Open,
            PrimaryContactRole = null, // Not on scalar property; comes from relational CrmDealContactRole!
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        var pipeRepo = Substitute.For<ICrmPipelineRepository>();
        var uow = Substitute.For<ICRMUnitOfWork>();
        var idemp = Substitute.For<ICrmIdempotencyStore>();
        var user = Substitute.For<ICurrentUser>();
        var vis = Substitute.For<ICrmRecordVisibilityPolicy>();
        var idEnc = Substitute.For<IIdEncryptionService>();
        var rest = Substitute.For<IRestrictedFieldsResolver>();

        user.EffectiveTenantId.Returns(tenantId);
        user.Id.Returns(Guid.NewGuid());
        user.HasPermission("crm.opportunities.stage").Returns(true);
        idEnc.TryDecrypt(Arg.Any<string>()).Returns(oppId);
        idEnc.Encrypt(Arg.Any<Guid>()).Returns("enc_id");
        oppRepo.GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>()).Returns(opp);
        oppRepo
            .GetContactRolesAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(
                new List<CrmDealContactRole>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        OpportunityId = oppId,
                        StakeholderRole = "DecisionMaker",
                    },
                }
            );
        pipeRepo.GetByIdWithStagesAsync(pipelineId, Arg.Any<CancellationToken>()).Returns(pipeline);
        vis.CanViewRecordAsync(
                Arg.Any<CrmOpportunity>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        rest.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());

        var handler = new MoveOpportunityStageCommandHandler(
            oppRepo,
            pipeRepo,
            uow,
            idemp,
            user,
            vis,
            idEnc,
            rest,
            workflowEngine: _engine
        );

        // 1. Without prompted custom:sponsorTier -> fails with CRM_STAGE_EXIT_FIELD_REQUIRED
        var missingPrompt = await handler.Handle(
            new MoveOpportunityStageCommand(
                OpportunityId: "enc_id",
                TargetStageKey: "default.qualification",
                IdempotencyKey: Guid.NewGuid().ToString()
            ),
            CancellationToken.None
        );

        missingPrompt.IsSuccess.Should().BeFalse();
        missingPrompt.Error.Code.Should().Be("CRM_STAGE_EXIT_FIELD_REQUIRED");

        // 2. With prompted custom:sponsorTier provided in CustomFields -> succeeds using relational DecisionMaker contact role!
        var success = await handler.Handle(
            new MoveOpportunityStageCommand(
                OpportunityId: "enc_id",
                TargetStageKey: "default.qualification",
                CustomFields: new Dictionary<string, string>
                {
                    ["custom:sponsorTier"] = "Platinum",
                },
                IdempotencyKey: Guid.NewGuid().ToString()
            ),
            CancellationToken.None
        );

        success.IsSuccess.Should().BeTrue();
        success.Value.StageKey.Should().Be("default.qualification");
    }

    [Fact]
    public void EvaluateTransition_ApprovalMatrixAndAbacRecordPrincipals_ShouldEnforceTierQuorumAndPrincipals()
    {
        var ownerId = Guid.NewGuid();
        var wf = CreateSampleDealWorkflow(
            new WorkflowRuleSpec(
                "Restrict",
                "restrict.approval_matrix",
                new Dictionary<string, string>
                {
                    ["tier1MinAmount"] = "100000",
                    ["tier1Roles"] = "role:sales_manager",
                    ["tier2MinAmount"] = "500000",
                    ["tier2Roles"] = "role:commercial_director,role:finance_controller",
                    ["quorum"] = "all",
                }
            ),
            new WorkflowRuleSpec(
                "Restrict",
                "restrict.roles_permissions",
                new Dictionary<string, string>
                {
                    ["principals"] = "principal:record.owner,role:commercial_director",
                    ["quorum"] = "any",
                }
            ),
            new WorkflowRuleSpec(
                "Restrict",
                "restrict.field_value",
                new Dictionary<string, string>
                {
                    ["fieldKey"] = "sponsorRegion",
                    ["operator"] = "in",
                    ["value"] = "MENA,GCC,EU",
                }
            )
        );

        // 1. Deal below Tier 1 threshold (50,000) -> no approval matrix required, allowed when actor is Record Owner
        var belowTier1 = _engine.EvaluateTransition(
            wf,
            new WorkflowEvaluationContext(
                CurrentStageKey: "default.qualification",
                TargetStageKey: "default.proposal",
                ActorUserId: ownerId,
                RecordOwnerUserId: ownerId,
                EstimatedAmount: 50000m,
                RecordFields: new Dictionary<string, string?> { ["sponsorRegion"] = "GCC" }
            )
        );
        belowTier1.IsAllowed.Should().BeTrue();

        // 2. Deal in Tier 2 (650,000) with only 1 of 2 required quorum roles -> blocked with CRM_APPROVAL_MATRIX_REQUIRED
        var partialQuorum = _engine.EvaluateTransition(
            wf,
            new WorkflowEvaluationContext(
                CurrentStageKey: "default.qualification",
                TargetStageKey: "default.proposal",
                ActorUserId: ownerId,
                RecordOwnerUserId: ownerId,
                EstimatedAmount: 650000m,
                ApprovedByRoles: new[] { "role:commercial_director" },
                RecordFields: new Dictionary<string, string?> { ["sponsorRegion"] = "MENA" }
            )
        );
        partialQuorum.IsAllowed.Should().BeFalse();
        partialQuorum.ErrorCode.Should().Be("CRM_APPROVAL_MATRIX_REQUIRED");

        // 3. Deal in Tier 2 (650,000) with full unanimous quorum -> allowed
        var fullQuorum = _engine.EvaluateTransition(
            wf,
            new WorkflowEvaluationContext(
                CurrentStageKey: "default.qualification",
                TargetStageKey: "default.proposal",
                ActorUserId: ownerId,
                RecordOwnerUserId: ownerId,
                EstimatedAmount: 650000m,
                ApprovedByRoles: new[] { "role:commercial_director", "role:finance_controller" },
                RecordFields: new Dictionary<string, string?> { ["sponsorRegion"] = "MENA" }
            )
        );
        fullQuorum.IsAllowed.Should().BeTrue();
    }

    [Fact]
    public void WorkflowPipelineMapper_BuildSpec_ShouldPreserveStagePropertiesAndAllRuleParameters()
    {
        var tenantId = Guid.NewGuid();
        var pipelineId = Guid.NewGuid();
        var transitionId = Guid.NewGuid();

        var pipeline = new CrmPipeline
        {
            Id = pipelineId,
            TenantId = tenantId,
            Key = "enterprise.sponsorship",
            NameEn = "Enterprise Sponsorship",
            Stages = new List<CrmPipelineStage>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    StageKey = "stage.proposal",
                    SortOrder = 1,
                    LabelEn = "Proposal",
                    PropertiesJson =
                        "{\"lockedFields\":\"estimatedAmount,currency\",\"playbookTasks\":\"legal_review,finance_signoff\"}",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    StageKey = "stage.closed_won",
                    SortOrder = 2,
                    LabelEn = "Closed Won",
                    StatusCategory = "done",
                },
            },
            Transitions = new List<CrmPipelineTransition>
            {
                new()
                {
                    Id = transitionId,
                    TenantId = tenantId,
                    PipelineId = pipelineId,
                    NameEn = "Close Deal",
                    FromStageKeysJson = "[\"stage.proposal\"]",
                    ToStageKey = "stage.closed_won",
                    Rules = new List<CrmPipelineRule>
                    {
                        new()
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            TransitionId = transitionId,
                            Category = "Restrict",
                            RuleTypeKey = "restrict.approval_matrix",
                            TitleEn = "Multi-Tier Approval",
                            ConfigurationJson =
                                "{\"tier1MinAmount\":\"50000\",\"tier1Roles\":[\"role:sales_manager\"],\"tier2MinAmount\":\"250000\",\"tier2Roles\":[\"role:commercial_director\",\"pipe_role:finance_gatekeeper\"],\"quorum\":\"all\",\"allowedPrincipals\":[\"principal:record.owner\"]}",
                            SortOrder = 1,
                        },
                        new()
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            TransitionId = transitionId,
                            Category = "ValidateDetails",
                            RuleTypeKey = "validate.multi_condition",
                            TitleEn = "Multi Condition Check",
                            ConfigurationJson =
                                "{\"conditionJoin\":\"AND\",\"conditionsJson\":\"[{\\\"fieldKey\\\":\\\"estimatedAmount\\\",\\\"operator\\\":\\\"greater_than\\\",\\\"value\\\":\\\"10000\\\"}]\"}",
                            SortOrder = 2,
                        },
                    },
                },
            },
        };

        var spec = WorkflowPipelineMapper.BuildSpec(
            pipeline,
            pipeline.Stages.ToList(),
            out var referencedPermissions
        );

        ((object?)spec.Stages.First().Properties).Should().NotBeNull();
        spec.Stages.First().Properties!["lockedFields"].Should().Be("estimatedAmount,currency");
        spec.Stages.First()
            .Properties!["playbookTasks"]
            .Should()
            .Be("legal_review,finance_signoff");

        var matrixRule = spec
            .Transitions.First()
            .Rules!.First(r => r.RuleTypeKey == "restrict.approval_matrix");
        matrixRule.Parameters!["tier1MinAmount"].Should().Be("50000");
        matrixRule.Parameters!["tier1Roles"].Should().Be("role:sales_manager");
        matrixRule.Parameters!["tier2MinAmount"].Should().Be("250000");
        matrixRule
            .Parameters!["tier2Roles"]
            .Should()
            .Be("role:commercial_director,pipe_role:finance_gatekeeper");
        matrixRule.Parameters!["quorum"].Should().Be("all");
        matrixRule.Parameters!["principals"].Should().Be("principal:record.owner");

        var multiCondRule = spec
            .Transitions.First()
            .Rules!.First(r => r.RuleTypeKey == "validate.multi_condition");
        multiCondRule.Parameters!["conditionJoin"].Should().Be("AND");
        multiCondRule.Parameters!["conditionsJson"].Should().Contain("estimatedAmount");

        referencedPermissions.Should().Contain("role:sales_manager");
        referencedPermissions.Should().Contain("pipe_role:finance_gatekeeper");
        referencedPermissions.Should().Contain("principal:record.owner");
    }

    [Fact]
    public void EvaluateTransition_MultiConditionAndStagePlaybookCompleted_ShouldEnforceCorrectly()
    {
        var wf = CreateSampleDealWorkflow(
            new WorkflowRuleSpec(
                "ValidateDetails",
                "validate.multi_condition",
                new Dictionary<string, string>
                {
                    ["conditionJoin"] = "AND",
                    ["conditionsJson"] =
                        "[{\"fieldKey\":\"estimatedAmount\",\"operator\":\"greater_than\",\"value\":\"50000\"},{\"fieldKey\":\"sponsorRegion\",\"operator\":\"in\",\"value\":\"GCC,MENA\"}]",
                }
            ),
            new WorkflowRuleSpec("ValidateDetails", "validate.stage_playbook_completed")
        );

        // 1. Fails when multi-condition is not satisfied
        var failedCond = _engine.EvaluateTransition(
            wf,
            new WorkflowEvaluationContext(
                CurrentStageKey: "default.qualification",
                TargetStageKey: "default.proposal",
                AllActivitiesCompleted: true,
                RecordFields: new Dictionary<string, string?>
                {
                    ["estimatedAmount"] = "20000",
                    ["sponsorRegion"] = "GCC",
                }
            )
        );
        failedCond.IsAllowed.Should().BeFalse();
        failedCond.ErrorCode.Should().Be("CRM_FIELD_CONDITION_FAILED");

        // 2. Fails when stage playbook tasks are incomplete
        var failedPlaybook = _engine.EvaluateTransition(
            wf,
            new WorkflowEvaluationContext(
                CurrentStageKey: "default.qualification",
                TargetStageKey: "default.proposal",
                AllActivitiesCompleted: false,
                RecordFields: new Dictionary<string, string?>
                {
                    ["estimatedAmount"] = "120000",
                    ["sponsorRegion"] = "GCC",
                }
            )
        );
        failedPlaybook.IsAllowed.Should().BeFalse();
        failedPlaybook.ErrorCode.Should().Be("CRM_STAGE_PLAYBOOK_INCOMPLETE");

        // 3. Succeeds when both multi-condition and stage playbook are satisfied
        var passed = _engine.EvaluateTransition(
            wf,
            new WorkflowEvaluationContext(
                CurrentStageKey: "default.qualification",
                TargetStageKey: "default.proposal",
                AllActivitiesCompleted: true,
                RecordFields: new Dictionary<string, string?>
                {
                    ["estimatedAmount"] = "120000",
                    ["sponsorRegion"] = "GCC",
                }
            )
        );
        passed.IsAllowed.Should().BeTrue();
    }

    [Fact]
    public async Task UpdateOpportunity_WhenStageHasLockedFields_ShouldBlockUnlessFinanceGatekeeperOrOverride()
    {
        var tenantId = Guid.NewGuid();
        var oppId = Guid.NewGuid();
        var pipelineId = Guid.NewGuid();
        var stageId = Guid.NewGuid();

        var pipeline = new CrmPipeline
        {
            Id = pipelineId,
            TenantId = tenantId,
            Key = "default",
            NameEn = "Enterprise Pipeline",
            Stages = new List<CrmPipelineStage>
            {
                new()
                {
                    Id = stageId,
                    TenantId = tenantId,
                    StageKey = "default.negotiation",
                    SortOrder = 1,
                    LabelEn = "Negotiation",
                    PropertiesJson = "{\"lockedFields\":\"estimatedAmount,currency\"}",
                },
            },
        };

        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = tenantId,
            Title = "Locked Stage Deal",
            PipelineId = pipelineId,
            StageId = stageId,
            StageKey = "default.negotiation",
            StageLabelEnSnapshot = "Negotiation",
            Status = OpportunityStatus.Open,
            EstimatedAmount = 100000m,
            CurrencyCode = "SAR",
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        var oppRepo = Substitute.For<ICrmOpportunityRepository>();
        var pipeRepo = Substitute.For<ICrmPipelineRepository>();
        var contactRefRepo = Substitute.For<ICrmAccountContactRefRepository>();
        var corrRepo = Substitute.For<ICrmContactOperationCorrelationRepository>();
        var uow = Substitute.For<ICRMUnitOfWork>();
        var idemp = Substitute.For<ICrmIdempotencyStore>();
        var user = Substitute.For<ICurrentUser>();
        var vis = Substitute.For<ICrmRecordVisibilityPolicy>();
        var idEnc = Substitute.For<IIdEncryptionService>();
        var rest = Substitute.For<IRestrictedFieldsResolver>();

        user.EffectiveTenantId.Returns(tenantId);
        user.Id.Returns(Guid.NewGuid());
        user.HasPermission("crm.opportunities.update").Returns(true);
        idEnc.TryDecrypt(Arg.Any<string>()).Returns(oppId);
        idEnc.Encrypt(Arg.Any<Guid>()).Returns("enc_id");
        oppRepo.GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>()).Returns(opp);
        pipeRepo.GetByIdWithStagesAsync(pipelineId, Arg.Any<CancellationToken>()).Returns(pipeline);
        vis.CanViewRecordAsync(
                Arg.Any<CrmOpportunity>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        rest.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());

        var handler = new UpdateOpportunityCommandHandler(
            oppRepo,
            pipeRepo,
            contactRefRepo,
            corrRepo,
            uow,
            idemp,
            user,
            vis,
            idEnc,
            rest
        );

        // 1. Standard user trying to change locked EstimatedAmount -> blocked with CRM_STAGE_FIELD_LOCKED
        var blocked = await handler.Handle(
            new UpdateOpportunityCommand(
                OpportunityId: "enc_id",
                Title: "Locked Stage Deal",
                EstimatedAmount: 150000m,
                CurrencyCode: "SAR",
                IdempotencyKey: Guid.NewGuid().ToString()
            ),
            CancellationToken.None
        );

        blocked.IsSuccess.Should().BeFalse();
        blocked.Error.Code.Should().Be("CRM_STAGE_FIELD_LOCKED");

        // 2. Actor with pipe_role:finance_gatekeeper -> allowed to update locked field
        user.Roles.Returns(new[] { "pipe_role:finance_gatekeeper" });
        var allowed = await handler.Handle(
            new UpdateOpportunityCommand(
                OpportunityId: "enc_id",
                Title: "Locked Stage Deal",
                EstimatedAmount: 150000m,
                CurrencyCode: "SAR",
                IdempotencyKey: Guid.NewGuid().ToString()
            ),
            CancellationToken.None
        );

        allowed.IsSuccess.Should().BeTrue();
        opp.EstimatedAmount.Should().Be(150000m);
    }

    [Fact]
    public void WorkflowStudio_All12StagePortIds_ShouldRoundTripCleanly()
    {
        // Arrange: 12 ports: top-1..3, right-1..3, bottom-1..3, left-1..3
        var ports = new[]
        {
            ("top-1", "bottom-1"),
            ("top-2", "bottom-2"),
            ("top-3", "bottom-3"),
            ("right-1", "left-1"),
            ("right-2", "left-2"),
            ("right-3", "left-3"),
            ("bottom-1", "top-1"),
            ("bottom-2", "top-2"),
            ("bottom-3", "top-3"),
            ("left-1", "right-1"),
            ("left-2", "right-2"),
            ("left-3", "right-3"),
        };

        var stages = new List<CrmPipelineStage>
        {
            new()
            {
                Id = Guid.NewGuid(),
                StageKey = "stage_a",
                SortOrder = 1,
                LabelEn = "Stage A",
                StatusCategory = "todo",
            },
            new()
            {
                Id = Guid.NewGuid(),
                StageKey = "stage_b",
                SortOrder = 2,
                LabelEn = "Stage B",
                StatusCategory = "in_progress",
            },
        };

        var pipeline = new CrmPipeline
        {
            Id = Guid.NewGuid(),
            Key = "pipe_ports",
            EntityType = "deal",
            NameEn = "12-Port Test Pipeline",
            Stages = stages,
        };

        var jsonItems = new List<object>();
        for (var i = 0; i < ports.Length; i++)
        {
            var (sp, tp) = ports[i];
            jsonItems.Add(
                new
                {
                    id = $"tr-port-{i + 1}",
                    nameEn = $"Port Transition {i + 1} ({sp} -> {tp})",
                    fromStageKey = "stage_a",
                    fromStageKeys = new[] { "stage_a" },
                    toStageKey = "stage_b",
                    direction = "forward",
                    sourcePort = sp,
                    targetPort = tp,
                    rules = new { allowRollback = true },
                }
            );
        }
        pipeline.TransitionsJson = System.Text.Json.JsonSerializer.Serialize(jsonItems);

        // Act
        var spec = WorkflowPipelineMapper.BuildSpec(pipeline, stages, out _);

        // Assert
        spec.Transitions.Should().HaveCount(12);
        for (var i = 0; i < ports.Length; i++)
        {
            var (expectedSp, expectedTp) = ports[i];
            var tr = spec.Transitions[i];
            tr.Id.Should().Be($"tr-port-{i + 1}");
            tr.SourcePort.Should().Be(expectedSp);
            tr.TargetPort.Should().Be(expectedTp);
        }
    }

    [Fact]
    public void WorkflowStudio_ArbitraryCoordinates_ShouldPersistWithoutTruncation()
    {
        // Arrange: Negative coordinates and large coordinates (x > 1100)
        var stages = new List<CrmPipelineStage>
        {
            new()
            {
                Id = Guid.NewGuid(),
                StageKey = "pan_left",
                SortOrder = 1,
                LabelEn = "Pan Left",
                CanvasX = -650,
                CanvasY = -320,
            },
            new()
            {
                Id = Guid.NewGuid(),
                StageKey = "standard",
                SortOrder = 2,
                LabelEn = "Center",
                CanvasX = 460,
                CanvasY = 120,
            },
            new()
            {
                Id = Guid.NewGuid(),
                StageKey = "deep_right",
                SortOrder = 3,
                LabelEn = "Far Right",
                CanvasX = 3200,
                CanvasY = 1450,
            },
        };

        var pipeline = new CrmPipeline
        {
            Id = Guid.NewGuid(),
            Key = "pipe_coords",
            EntityType = "deal",
            NameEn = "Arbitrary Coords Pipeline",
            Stages = stages,
        };

        // Act
        var spec = WorkflowPipelineMapper.BuildSpec(pipeline, stages, out _);

        // Assert
        stages[0].CanvasX.Should().Be(-650);
        stages[0].CanvasY.Should().Be(-320);
        stages[1].CanvasX.Should().Be(460);
        stages[1].CanvasY.Should().Be(120);
        stages[2].CanvasX.Should().Be(3200);
        stages[2].CanvasY.Should().Be(1450);
    }

    [Fact]
    public void MultiParallelTransitions_ShouldEvaluateSpecificTransitionOrAutoSelectEligible()
    {
        // Arrange: 2 parallel transitions between "proposal" and "negotiation"
        var stages = new List<CrmPipelineStage>
        {
            new()
            {
                Id = Guid.NewGuid(),
                StageKey = "proposal",
                SortOrder = 1,
                LabelEn = "Proposal",
                StatusCategory = "in_progress",
            },
            new()
            {
                Id = Guid.NewGuid(),
                StageKey = "negotiation",
                SortOrder = 2,
                LabelEn = "Negotiation",
                StatusCategory = "in_progress",
            },
        };

        var pipeline = new CrmPipeline
        {
            Id = Guid.NewGuid(),
            Key = "pipe_parallel",
            EntityType = "deal",
            NameEn = "Parallel Transitions Pipeline",
            Stages = stages,
            TransitionsJson = System.Text.Json.JsonSerializer.Serialize(
                new object[]
                {
                    new
                    {
                        id = "tr-fast-track",
                        nameEn = "Fast-Track Approval",
                        fromStageKey = "proposal",
                        fromStageKeys = new[] { "proposal" },
                        toStageKey = "negotiation",
                        direction = "forward",
                        sourcePort = "right-1",
                        targetPort = "left-1",
                        rules = new { requiredPermission = "crm.user", allowRollback = true },
                    },
                    new
                    {
                        id = "tr-standard-review",
                        nameEn = "Standard Review",
                        fromStageKey = "proposal",
                        fromStageKeys = new[] { "proposal" },
                        toStageKey = "negotiation",
                        direction = "forward",
                        sourcePort = "right-2",
                        targetPort = "left-2",
                        rules = new { requiredPermission = (string?)null, allowRollback = true },
                    },
                }
            ),
        };

        var spec = WorkflowPipelineMapper.BuildSpec(pipeline, stages, out _);
        spec.Transitions.Should().HaveCount(2);

        // Case A: User without crm.user does NOT specify TransitionId -> Engine auto-selects eligible tr-standard-review!
        var ctxStandard = new WorkflowEvaluationContext(
            CurrentStageKey: "proposal",
            TargetStageKey: "negotiation",
            UserPermissions: new[] { "crm.opportunities.stage" }
        );
        var resultStandard = _engine.EvaluateTransition(spec, ctxStandard);
        resultStandard.IsAllowed.Should().BeTrue();
        resultStandard.MatchedTransition.Should().NotBeNull();
        resultStandard.MatchedTransition!.Id.Should().Be("tr-standard-review");

        // Case B: User WITH crm.user specifies TransitionId: "tr-fast-track" -> Executes fast track!
        var ctxFastUser = new WorkflowEvaluationContext(
            CurrentStageKey: "proposal",
            TargetStageKey: "negotiation",
            UserPermissions: new[] { "crm.opportunities.stage", "crm.user" },
            TransitionId: "tr-fast-track"
        );
        var resultFastUser = _engine.EvaluateTransition(spec, ctxFastUser);
        resultFastUser.IsAllowed.Should().BeTrue();
        resultFastUser.MatchedTransition!.Id.Should().Be("tr-fast-track");

        // Case C: User WITHOUT crm.user explicitly requests TransitionId: "tr-fast-track" -> Blocked!
        var ctxFastDenied = new WorkflowEvaluationContext(
            CurrentStageKey: "proposal",
            TargetStageKey: "negotiation",
            UserPermissions: new[] { "crm.opportunities.stage" },
            TransitionId: "tr-fast-track"
        );
        var resultFastDenied = _engine.EvaluateTransition(spec, ctxFastDenied);
        resultFastDenied.IsAllowed.Should().BeFalse();
        resultFastDenied.ErrorCode.Should().Be("CRM_STAGE_OVERRIDE_FORBIDDEN");
    }

    [Fact]
    public void CanonicalSeedCatalog_ShouldUseSpaciousCoordinates()
    {
        // Act: Create Deal pipeline seed
        var dealPipeline = CrmPipelineSeedCatalog.CreateDefaultDealPipeline(Guid.NewGuid());

        // Assert: Spacious coordinates dx = 460, dy = 300
        var discovery = dealPipeline.Stages.First(s => s.StageKey == "default.discovery");
        var qualification = dealPipeline.Stages.First(s => s.StageKey == "default.qualification");
        var solutionFit = dealPipeline.Stages.First(s => s.StageKey == "default.solution_fit");
        var proposal = dealPipeline.Stages.First(s => s.StageKey == "default.proposal");
        var negotiation = dealPipeline.Stages.First(s => s.StageKey == "default.negotiation");
        var closedWon = dealPipeline.Stages.First(s => s.StageKey == "default.closed_won");
        var closedLost = dealPipeline.Stages.First(s => s.StageKey == "default.closed_lost");

        discovery.CanvasX.Should().Be(80);
        discovery.CanvasY.Should().Be(120);

        qualification.CanvasX.Should().Be(540);
        (qualification.CanvasX!.Value - discovery.CanvasX!.Value).Should().Be(460); // dx = 460

        solutionFit.CanvasX.Should().Be(1000);
        (solutionFit.CanvasX!.Value - qualification.CanvasX!.Value).Should().Be(460); // dx = 460

        proposal.CanvasX.Should().Be(1460);
        negotiation.CanvasX.Should().Be(1920);

        closedWon.CanvasX.Should().Be(2380);
        closedWon.CanvasY.Should().Be(60);

        closedLost.CanvasX.Should().Be(2380);
        closedLost.CanvasY.Should().Be(360);
        (closedLost.CanvasY!.Value - closedWon.CanvasY!.Value).Should().Be(300); // dy = 300

        // Lead catalog
        var leadCatalog = CrmPipelineSeedCatalog.BuildLeadWorkflowCatalog(Guid.NewGuid());
        var leadDefault = leadCatalog.First(p => p.Key == "lead.default");
        var leadConv = leadDefault.Stages.First(s => s.StageKey == "lead.converted");
        var leadDisq = leadDefault.Stages.First(s => s.StageKey == "lead.disqualified");

        leadConv.CanvasY.Should().Be(60);
        leadDisq.CanvasY.Should().Be(360);
        (leadDisq.CanvasY!.Value - leadConv.CanvasY!.Value).Should().Be(300); // dy = 300
    }
}
