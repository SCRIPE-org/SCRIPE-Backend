using AwesomeAssertions;
using Core.Application.Abstractions;
using CRM.Application.Abstractions;
using CRM.Application.Opportunities.Commands;
using CRM.Application.Pipelines.Commands;
using CRM.Application.Pipelines.DTOs;
using CRM.Application.Workflows;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests;

public sealed class CrmUniversalWorkflowEngineTests
{
    private readonly UniversalWorkflowEngine _engine = new();

    private static WorkflowDefinitionSpec CreateSampleDealWorkflow(params WorkflowRuleSpec[] proposalRules)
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
                new("default.discovery", 1, "todo", "Discovery", "استكشاف", 15, 5, false, new[] { "estimatedAmount" }),
                new("default.qualification", 2, "in_progress", "Qualification", "تأهيل", 35, 7, false),
                new("default.proposal", 3, "in_progress", "Proposal", "عرض السعر", 75, 10, false, new[] { "partyId" }),
                new("default.won", 4, "done", "Closed Won", "مغلق ناجح", 100, 0, false)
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
                    Rules: proposalRules),
                new(
                    Id: "tr-back-locked",
                    NameEn: "Locked Rollback",
                    NameAr: "تراجع مقفل",
                    FromStageKeys: new[] { "default.won" },
                    ToStageKey: "default.proposal",
                    AllowRollback: false)
            });
    }

    [Fact]
    public void EvaluateTransition_MultiSourceTransition_ShouldAllowFromAnyListedSourceStage()
    {
        var wf = CreateSampleDealWorkflow(
            new WorkflowRuleSpec("ValidateDetails", "validate.verified_party"));

        var fromDiscovery = _engine.EvaluateTransition(wf, new WorkflowEvaluationContext(
            CurrentStageKey: "default.discovery",
            TargetStageKey: "default.proposal",
            HasVerifiedParty: true));

        fromDiscovery.IsAllowed.Should().BeTrue();
        fromDiscovery.MatchedTransition!.Id.Should().Be("tr-multi-to-proposal");
        fromDiscovery.DomainEventToEmit.Should().Be("ProposalSubmittedEvent");

        var fromQualification = _engine.EvaluateTransition(wf, new WorkflowEvaluationContext(
            CurrentStageKey: "default.qualification",
            TargetStageKey: "default.proposal",
            HasVerifiedParty: true));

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
            new WorkflowRuleSpec("Restrict", "restrict.prior_status", new Dictionary<string, string>
            {
                ["requiredStageKey"] = "default.discovery"
            }),
            new WorkflowRuleSpec("Restrict", "restrict.field_value", new Dictionary<string, string>
            {
                ["fieldKey"] = "estimatedAmount",
                ["operator"] = "greater_than",
                ["value"] = "50000"
            }));

        // 1. Blocked when approval missing
        var noApproval = _engine.EvaluateTransition(wf, new WorkflowEvaluationContext(
            CurrentStageKey: "default.qualification",
            TargetStageKey: "default.proposal",
            HasManagerApproval: false));
        noApproval.IsAllowed.Should().BeFalse();
        noApproval.ErrorCode.Should().Be("CRM_APPROVAL_REQUIRED");

        // 2. Blocked when activities incomplete
        var incompleteTasks = _engine.EvaluateTransition(wf, new WorkflowEvaluationContext(
            CurrentStageKey: "default.qualification",
            TargetStageKey: "default.proposal",
            HasManagerApproval: true,
            AllActivitiesCompleted: false));
        incompleteTasks.IsAllowed.Should().BeFalse();
        incompleteTasks.ErrorCode.Should().Be("CRM_ACTIVITIES_INCOMPLETE");

        // 3. Blocked when Separation of Duties (same actor as last transition)
        var sameActor = _engine.EvaluateTransition(wf, new WorkflowEvaluationContext(
            CurrentStageKey: "default.qualification",
            TargetStageKey: "default.proposal",
            ActorUserId: actorId,
            LastTransitionActorUserId: actorId,
            HasManagerApproval: true,
            AllActivitiesCompleted: true));
        sameActor.IsAllowed.Should().BeFalse();
        sameActor.ErrorCode.Should().Be("CRM_SEPARATION_OF_DUTIES");

        // 4. Allowed when all Restrict rules are satisfied
        var valid = _engine.EvaluateTransition(wf, new WorkflowEvaluationContext(
            CurrentStageKey: "default.qualification",
            TargetStageKey: "default.proposal",
            ActorUserId: actorId,
            LastTransitionActorUserId: Guid.NewGuid(),
            HasManagerApproval: true,
            AllActivitiesCompleted: true,
            VisitedStageKeys: new[] { "default.discovery" },
            RecordFields: new Dictionary<string, string?> { ["estimatedAmount"] = "125000" }));
        valid.IsAllowed.Should().BeTrue();
    }

    [Fact]
    public void EvaluateTransition_BuyingCommitteeAndPostActions_ShouldValidateRoleAndEmitActions()
    {
        var wf = CreateSampleDealWorkflow(
            new WorkflowRuleSpec("RequestInput", "input.prompt_fields", new Dictionary<string, string>
            {
                ["fields"] = "custom:sponsor_tier,primaryContactRole"
            }),
            new WorkflowRuleSpec("RequestInput", "input.require_reason_and_note"),
            new WorkflowRuleSpec("ValidateDetails", "validate.buying_committee_role", new Dictionary<string, string>
            {
                ["role"] = "DecisionMaker"
            }),
            new WorkflowRuleSpec("ValidateDetails", "validate.financial_forecast", new Dictionary<string, string>
            {
                ["minAmount"] = "10000"
            }),
            new WorkflowRuleSpec("PerformAction", "action.create_followup_task"),
            new WorkflowRuleSpec("PerformAction", "action.emit_event_webhook", new Dictionary<string, string>
            {
                ["eventKey"] = "DealWonEvent"
            }));

        // Missing DecisionMaker role in Buying Committee -> blocked
        var missingRole = _engine.EvaluateTransition(wf, new WorkflowEvaluationContext(
            CurrentStageKey: "default.qualification",
            TargetStageKey: "default.proposal",
            Reason: "Executive sponsor aligned",
            AuditNote: "Verified commercial terms",
            BuyingCommitteeRoles: new[] { "Technical" },
            EstimatedAmount: 50000m,
            TargetCloseDate: DateTime.UtcNow.AddDays(15)));

        missingRole.IsAllowed.Should().BeFalse();
        missingRole.ErrorCode.Should().Be("CRM_BUYING_COMMITTEE_ROLE_REQUIRED");

        // With DecisionMaker present -> allowed and returns post-actions + prompt fields
        var allowed = _engine.EvaluateTransition(wf, new WorkflowEvaluationContext(
            CurrentStageKey: "default.qualification",
            TargetStageKey: "default.proposal",
            Reason: "Executive sponsor aligned",
            AuditNote: "Verified commercial terms",
            BuyingCommitteeRoles: new[] { "DecisionMaker", "Legal" },
            EstimatedAmount: 50000m,
            TargetCloseDate: DateTime.UtcNow.AddDays(15)));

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
            activeRecordCount: 12);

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
            Status = LeadStatus.New
        };

        lead.MoveWorkflowStage("lead.scouting_review", "in_progress", "Scouting Review", "مراجعة الكشافة");
        lead.StageKey.Should().Be("lead.scouting_review");
        lead.Status.Should().Be(LeadStatus.Working);
        lead.EnteredStageAtUtc.Should().NotBeNull();

        lead.MoveWorkflowStage("lead.qualified", "in_progress", "Qualified", "مؤهل");
        lead.Status.Should().Be(LeadStatus.Qualified);

        lead.MoveWorkflowStage("lead.converted", "done", "Converted", "تم التحويل");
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
                new() { Id = Guid.NewGuid(), TenantId = tenantId, StageKey = "default.discovery", SortOrder = 1, LabelEn = "Discovery" },
                new() { Id = Guid.NewGuid(), TenantId = tenantId, StageKey = "default.proposal", SortOrder = 2, LabelEn = "Proposal" }
            }
        };
        pipelineRepo.GetDefaultPipelineAsync(Arg.Any<CancellationToken>()).Returns(pipeline);
        oppRepo.GetOpenWithoutPartyAsync(Arg.Any<CancellationToken>()).Returns(new List<CrmOpportunity>());

        var handler = new UpdateDefaultPipelineCommandHandler(pipelineRepo, oppRepo, uow, currentUser, idEnc);
        var cmd = new UpdateDefaultPipelineCommand(
            NameEn: "Dynamic 3-Stage Pipeline",
            NameAr: "مسار ديناميكي",
            Stages: new List<UpdatePipelineStageItemDto>
            {
                new("default.discovery", 1, "Discovery", "استكشاف", 20, null, StatusCategory: "todo", SlaTargetDays: 5, CanvasX: 120, CanvasY: 160),
                new("default.qualification", 2, "Qualification", "تأهيل", 50, null, StatusCategory: "in_progress", SlaTargetDays: 7, CanvasX: 380, CanvasY: 160),
                new("default.proposal", 3, "Proposal", "عرض السعر", 85, new[] { "partyId", "validate:buying_committee_role" }, StatusCategory: "done", SlaTargetDays: 10, CanvasX: 640, CanvasY: 160, TriggerDealConversion: true)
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
        res.Value.Stages[2].TriggerDealConversion.Should().BeTrue();

        pipeline.Transitions.Should().HaveCount(1);
        var persistedTransition = pipeline.Transitions.First();
        persistedTransition.NameEn.Should().Be("Submit Proposal");
        persistedTransition.DomainEventKey.Should().Be("DealWonEvent");
        persistedTransition.TriggersJson.Should().Contain("quote_accepted");
        persistedTransition.Rules.Should().HaveCount(1);
        persistedTransition.Rules.First().RuleTypeKey.Should().Be("validate.buying_committee_role");
    }
}
