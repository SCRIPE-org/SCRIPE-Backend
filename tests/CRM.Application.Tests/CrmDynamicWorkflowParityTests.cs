using System.Text.Json;
using System.Text.Json.Nodes;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Commands.Opportunities;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.DTOs.Workflows;
using CRM.Application.Services;
using CRM.Domain.Constants;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Persistence.Seeding;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests;

/// <summary>
/// Parity tests for dynamic workflow transition rules, terminal/global rollback exemptions,
/// inline gate field satisfaction, and configured-transition exit-gate behavior.
/// </summary>
public class CrmDynamicWorkflowParityTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ICrmOpportunityRepository _opportunityRepository =
        Substitute.For<ICrmOpportunityRepository>();
    private readonly ICrmPipelineRepository _pipelineRepository =
        Substitute.For<ICrmPipelineRepository>();
    private readonly ICRMUnitOfWork _unitOfWork = Substitute.For<ICRMUnitOfWork>();
    private readonly ICrmIdempotencyStore _idempotencyStore =
        Substitute.For<ICrmIdempotencyStore>();
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy =
        Substitute.For<ICrmRecordVisibilityPolicy>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver =
        Substitute.For<IRestrictedFieldsResolver>();
    private readonly UniversalWorkflowEngine _workflowEngine = new();

    public CrmDynamicWorkflowParityTests()
    {
        _currentUser.Id.Returns(_userId);
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.IsSystemProtectedUser.Returns(false);
        _currentUser.HasPermission("crm.opportunities.stage").Returns(true);
        _currentUser.HasPermission("crm.opportunities.stage.override").Returns(false);

        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc_{ci.Arg<Guid>():N}");
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var raw = ci.Arg<string>();
                return raw.StartsWith("enc_") && Guid.TryParse(raw[4..], out var g) ? g : null;
            });

        _visibilityPolicy
            .CanViewRecordAsync(
                Arg.Any<CrmOpportunity>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());
    }

    private Task<Result<CrmOpportunityDto>> MoveAsync(
        Guid oppId,
        string targetStageKey,
        string? reason = null,
        bool? solutionFitConfirmed = null
    ) =>
        new MoveOpportunityStageCommandHandler(
            _opportunityRepository,
            _pipelineRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver,
            workflowEngine: _workflowEngine
        ).Handle(
            new MoveOpportunityStageCommand(
                OpportunityId: $"enc_{oppId:N}",
                TargetStageKey: targetStageKey,
                Reason: reason,
                SolutionFitConfirmed: solutionFitConfirmed,
                IdempotencyKey: Guid.NewGuid().ToString()
            ),
            CancellationToken.None
        );

    private CrmOpportunity CreateOpportunity(
        CrmPipeline pipeline,
        string stageKey,
        Guid? canonicalContactId = null,
        decimal estimatedAmount = 125000m,
        bool solutionFitConfirmed = false
    )
    {
        var stage = pipeline.Stages.First(s =>
            string.Equals(s.StageKey, stageKey, StringComparison.OrdinalIgnoreCase)
        );
        var opp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Dynamic Workflow Parity Deal",
            PipelineId = pipeline.Id,
            StageId = stage.Id,
            StageKey = stage.StageKey,
            StageLabelEnSnapshot = stage.LabelEn,
            Status = OpportunityStatus.Open,
            CanonicalContactId = canonicalContactId,
            EstimatedAmount = estimatedAmount,
            SolutionFitConfirmed = solutionFitConfirmed,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _pipelineRepository
            .GetByIdWithStagesAsync(pipeline.Id, Arg.Any<CancellationToken>())
            .Returns(pipeline);
        _opportunityRepository
            .GetByIdWithTrackingAsync(opp.Id, Arg.Any<CancellationToken>())
            .Returns(opp);
        return opp;
    }

    [Fact]
    public async Task MoveOpportunityStage_CanonicalPipeline_UnconfiguredBackwardMove_ShouldRejectWithNotAllowed()
    {
        var pipeline = CrmPipelineSeedCatalog.CreateDefaultDealPipeline(_tenantId);
        var opp = CreateOpportunity(pipeline, DefaultStageKeys.SolutionFit);

        var result = await MoveAsync(opp.Id, DefaultStageKeys.Discovery);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_WORKFLOW_TRANSITION_NOT_ALLOWED");
    }

    private static void AppendJsonTransition(CrmPipeline pipeline, object transition)
    {
        var transitions = JsonNode.Parse(pipeline.TransitionsJson!)!.AsArray();
        transitions.Add(JsonNode.Parse(JsonSerializer.Serialize(transition)));
        pipeline.TransitionsJson = transitions.ToJsonString();
    }

    [Fact]
    public async Task MoveOpportunityStage_WhenExplicitBackwardTransitionConfiguredWithPromptFalse_ShouldAllowWithNullReason()
    {
        var pipeline = CrmPipelineSeedCatalog.CreateDefaultDealPipeline(_tenantId);
        AppendJsonTransition(
            pipeline,
            new
            {
                id = "tr-sol-disc-back",
                nameEn = "Return to Discovery",
                fromStageKey = DefaultStageKeys.SolutionFit,
                fromStageKeys = new[] { DefaultStageKeys.SolutionFit },
                toStageKey = DefaultStageKeys.Discovery,
                direction = "backward",
                rules = new { allowRollback = true, promptForComment = false },
            }
        );

        var opp = CreateOpportunity(pipeline, DefaultStageKeys.SolutionFit);
        var result = await MoveAsync(opp.Id, DefaultStageKeys.Discovery, reason: null);

        result.IsSuccess.Should().BeTrue();
        result.Value.StageKey.Should().Be(DefaultStageKeys.Discovery);
    }

    [Fact]
    public async Task MoveOpportunityStage_SolutionFitToProposal_WithInlineSolutionFitConfirmed_ShouldSatisfyExitGateAndMoveToProposal()
    {
        var pipeline = CrmPipelineSeedCatalog.CreateDefaultDealPipeline(_tenantId);
        var opp = CreateOpportunity(
            pipeline,
            DefaultStageKeys.SolutionFit,
            canonicalContactId: Guid.NewGuid(),
            estimatedAmount: 150000m,
            solutionFitConfirmed: false
        );

        var missingGateResult = await MoveAsync(opp.Id, DefaultStageKeys.Proposal);
        missingGateResult.IsSuccess.Should().BeFalse();
        missingGateResult.Error.Code.Should().Be("CRM_STAGE_EXIT_FIELD_REQUIRED");

        var confirmedResult = await MoveAsync(
            opp.Id,
            DefaultStageKeys.Proposal,
            solutionFitConfirmed: true
        );

        confirmedResult.IsSuccess.Should().BeTrue();
        confirmedResult.Value.StageKey.Should().Be(DefaultStageKeys.Proposal);
        opp.SolutionFitConfirmed.Should().BeTrue();
    }

    [Fact]
    public async Task MoveOpportunityStage_ConfiguredSkipTransition_ShouldSkipIntermediateExitGatesAndSortOrderContactFallback()
    {
        var pipeline = CrmPipelineSeedCatalog.CreateDefaultDealPipeline(_tenantId);
        pipeline
            .Stages.First(s => s.StageKey == DefaultStageKeys.Qualification)
            .RequiredExitFieldsJson = "[\"primaryContactRole\"]";

        pipeline.Stages.Add(
            new CrmPipelineStage
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                PipelineId = pipeline.Id,
                StageKey = "custom.post_won_onboarding",
                SortOrder = 8,
                LabelEn = "Onboarding",
                StatusCategory = "in_progress",
            }
        );

        AppendJsonTransition(
            pipeline,
            new
            {
                id = "tr-disc-prop-skip",
                nameEn = "Fast Track to Proposal",
                fromStageKey = DefaultStageKeys.Discovery,
                fromStageKeys = new[] { DefaultStageKeys.Discovery },
                toStageKey = DefaultStageKeys.Proposal,
                direction = "forward",
                rules = new { allowRollback = true, promptForComment = false },
            }
        );
        AppendJsonTransition(
            pipeline,
            new
            {
                id = "tr-disc-custom-onboarding",
                nameEn = "Route to Onboarding",
                fromStageKey = DefaultStageKeys.Discovery,
                fromStageKeys = new[] { DefaultStageKeys.Discovery },
                toStageKey = "custom.post_won_onboarding",
                direction = "forward",
                rules = new { allowRollback = true, promptForComment = false },
            }
        );

        var skipOpp = CreateOpportunity(
            pipeline,
            DefaultStageKeys.Discovery,
            canonicalContactId: Guid.NewGuid(),
            estimatedAmount: 90000m,
            solutionFitConfirmed: false
        );
        var skipResult = await MoveAsync(skipOpp.Id, DefaultStageKeys.Proposal);
        skipResult.IsSuccess.Should().BeTrue();
        skipResult.Value.StageKey.Should().Be(DefaultStageKeys.Proposal);

        var customOpp = CreateOpportunity(pipeline, DefaultStageKeys.Discovery, canonicalContactId: null);
        var customResult = await MoveAsync(customOpp.Id, "custom.post_won_onboarding");
        customResult.IsSuccess.Should().BeTrue();
        customResult.Value.StageKey.Should().Be("custom.post_won_onboarding");
    }

    [Fact]
    public void EvaluateTransition_GlobalWildcardOrTerminalCategoryFromCustomStageAfterClosedLost_ShouldNotLockRollback()
    {
        var workflow = new WorkflowDefinitionSpec(
            Id: "wf-custom-sort",
            Code: "custom",
            EntityType: "deal",
            NameEn: "Custom Deal Flow",
            NameAr: "مسار مخصص",
            Version: 1,
            Stages: new List<WorkflowStageSpec>
            {
                new("default.discovery", 1, "todo", "Discovery"),
                new("default.closed_won", 6, "done", "Closed Won"),
                new("default.closed_lost", 7, "lost", "Closed Lost"),
                new("custom.legal_review", 8, "in_progress", "Legal Review"),
            },
            Transitions: new List<WorkflowTransitionSpec>
            {
                new(
                    "tr-wild-lost",
                    "Close Lost",
                    null,
                    new[] { "*" },
                    "default.closed_lost",
                    AllowRollback: false
                ),
                new(
                    "tr-custom-won",
                    "Close Won",
                    null,
                    new[] { "custom.legal_review" },
                    "default.closed_won",
                    AllowRollback: false
                ),
                new(
                    "tr-global-disc",
                    "Global Return",
                    null,
                    new[] { "custom.legal_review" },
                    "default.discovery",
                    AllowRollback: false,
                    Direction: "global"
                ),
            }
        );

        var lostRes = _workflowEngine.EvaluateTransition(
            workflow,
            new("custom.legal_review", "default.closed_lost")
        );
        lostRes.IsAllowed.Should().BeTrue();

        var wonRes = _workflowEngine.EvaluateTransition(
            workflow,
            new("custom.legal_review", "default.closed_won")
        );
        wonRes.IsAllowed.Should().BeTrue();

        var globalRes = _workflowEngine.EvaluateTransition(
            workflow,
            new("custom.legal_review", "default.discovery")
        );
        globalRes.IsAllowed.Should().BeTrue();
    }
}
