using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Commands.Leads;
using CRM.Application.Commands.Opportunities;
using CRM.Application.DTOs.Workflows;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests;

/// <summary>
/// Comprehensive verification tests for CRM unified transition engine:
/// 1) UniversalWorkflowEngine Specific-Wins precedence and non-inverted rollback lock.
/// 2) Unified MoveOpportunityStage terminal Close-Won, Close-Lost, and Reopen execution.
/// 3) Unified MoveLeadStage custom stages, status derivation, and dynamic Lead-to-Deal conversion.
/// </summary>
public sealed class CrmUnifiedTransitionEngineTests
{
    private readonly UniversalWorkflowEngine _workflowEngine = new();
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly ICurrentUser _currentUser;
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmIdempotencyStore _idempotencyStore;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;

    public CrmUnifiedTransitionEngineTests()
    {
        _currentUser = Substitute.For<ICurrentUser>();
        _currentUser.Id.Returns(_userId);
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.HasPermission("crm.opportunities.create").Returns(true);
        _currentUser.HasPermission("crm.opportunities.read").Returns(true);
        _currentUser.HasPermission("crm.opportunities.update").Returns(true);
        _currentUser.HasPermission("crm.opportunities.stage").Returns(true);
        _currentUser.HasPermission("crm.opportunities.close").Returns(true);
        _currentUser.HasPermission("crm.opportunities.reopen").Returns(true);
        _currentUser.HasPermission("crm.leads.read").Returns(true);
        _currentUser.HasPermission("crm.leads.update").Returns(true);
        _currentUser.HasPermission("crm.leads.stage").Returns(true);

        _opportunityRepository = Substitute.For<ICrmOpportunityRepository>();
        _leadRepository = Substitute.For<ICrmLeadRepository>();
        _pipelineRepository = Substitute.For<ICrmPipelineRepository>();
        _unitOfWork = Substitute.For<ICRMUnitOfWork>();
        _idempotencyStore = Substitute.For<ICrmIdempotencyStore>();

        _visibilityPolicy = Substitute.For<ICrmRecordVisibilityPolicy>();
        _visibilityPolicy
            .CanViewRecordAsync(
                Arg.Any<CrmOpportunity>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _visibilityPolicy
            .CanViewRecordAsync(
                Arg.Any<CrmLead>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        _idEncryption = Substitute.For<IIdEncryptionService>();
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc_{ci.Arg<Guid>():N}");
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var raw = ci.Arg<string>();
                if (string.IsNullOrWhiteSpace(raw))
                    return null;
                if (raw.StartsWith("enc_") && Guid.TryParse(raw[4..], out var g))
                    return g;
                if (Guid.TryParse(raw, out var parsed))
                    return parsed;
                return null;
            });

        _restrictedFieldsResolver = Substitute.For<IRestrictedFieldsResolver>();
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());
    }

    #region 1. UniversalWorkflowEngine Tests

    [Fact]
    public void UniversalWorkflowEngine_ForwardTransitionWithAllowRollbackFalse_ShouldSucceed()
    {
        // Arrange: A forward transition with AllowRollback = false (e.g. negotiation -> closed_won)
        // Must NOT lock forward moves! Only backward moves must be locked.
        var workflow = new WorkflowDefinitionSpec(
            Id: "wf-test",
            Code: "test.deal",
            EntityType: "deal",
            NameEn: "Test Deal",
            NameAr: "صفقة اختبار",
            Version: 1,
            Stages: new List<WorkflowStageSpec>
            {
                new("stg.negotiation", 1, "in_progress", "Negotiation", "تفاوض", 80, 5, false),
                new("stg.won", 2, "done", "Closed Won", "إغلاق ناجح", 100, 0, false),
            },
            Transitions: new List<WorkflowTransitionSpec>
            {
                new(
                    Id: "tr-neg-won",
                    NameEn: "Win",
                    NameAr: "فوز",
                    FromStageKeys: new[] { "stg.negotiation" },
                    ToStageKey: "stg.won",
                    AllowRollback: false
                ),
            }
        );

        var context = new WorkflowEvaluationContext(
            CurrentStageKey: "stg.negotiation",
            TargetStageKey: "stg.won"
        );

        // Act
        var result = _workflowEngine.EvaluateTransition(workflow, context);

        // Assert: forward move is permitted even with AllowRollback = false
        result.IsAllowed.Should().BeTrue();
        result.ErrorCode.Should().BeNull();
    }

    [Fact]
    public void UniversalWorkflowEngine_BackwardTransitionWithAllowRollbackFalse_ShouldFailRollbackLocked()
    {
        // Arrange: A backward transition with AllowRollback = false
        var workflow = new WorkflowDefinitionSpec(
            Id: "wf-test",
            Code: "test.deal",
            EntityType: "deal",
            NameEn: "Test Deal",
            NameAr: "صفقة اختبار",
            Version: 1,
            Stages: new List<WorkflowStageSpec>
            {
                new("stg.discovery", 1, "todo", "Discovery", "استكشاف", 10, 5, false),
                new("stg.negotiation", 2, "in_progress", "Negotiation", "تفاوض", 80, 5, false),
            },
            Transitions: new List<WorkflowTransitionSpec>
            {
                new(
                    Id: "tr-neg-disc-locked",
                    NameEn: "Revert",
                    NameAr: "تراجع",
                    FromStageKeys: new[] { "stg.negotiation" },
                    ToStageKey: "stg.discovery",
                    AllowRollback: false // Rollback explicitly locked
                ),
            }
        );

        var context = new WorkflowEvaluationContext(
            CurrentStageKey: "stg.negotiation",
            TargetStageKey: "stg.discovery"
        );

        // Act
        var result = _workflowEngine.EvaluateTransition(workflow, context);

        // Assert
        result.IsAllowed.Should().BeFalse();
        result.ErrorCode.Should().Be("CRM_WORKFLOW_TRANSITION_LOCKED");
    }

    [Fact]
    public void UniversalWorkflowEngine_SpecificDirectTransition_ShouldWinOverWildcard()
    {
        // Arrange:
        // Transition 1: Wildcard * -> stg.lost (no prompt fields)
        // Transition 2: Exact negotiation -> stg.lost (requires lossReasonCode prompt)
        var workflow = new WorkflowDefinitionSpec(
            Id: "wf-test",
            Code: "test.deal",
            EntityType: "deal",
            NameEn: "Test Deal",
            NameAr: "صفقة اختبار",
            Version: 1,
            Stages: new List<WorkflowStageSpec>
            {
                new("stg.discovery", 1, "todo", "Discovery", "استكشاف", 10, 5, false),
                new("stg.negotiation", 2, "in_progress", "Negotiation", "تفاوض", 80, 5, false),
                new("stg.lost", 3, "lost", "Closed Lost", "إغلاق خاسر", 0, 0, false),
            },
            Transitions: new List<WorkflowTransitionSpec>
            {
                new(
                    Id: "tr-global-lost",
                    NameEn: "Global Lost",
                    NameAr: "خسارة عامة",
                    FromStageKeys: new[] { "*" },
                    ToStageKey: "stg.lost"
                ),
                new(
                    Id: "tr-specific-neg-lost",
                    NameEn: "Negotiation Lost Specific",
                    NameAr: "خسارة من التفاوض",
                    FromStageKeys: new[] { "stg.negotiation" },
                    ToStageKey: "stg.lost",
                    Rules: new[]
                    {
                        new WorkflowRuleSpec(
                            "RequestInput",
                            "input.prompt_fields",
                            new Dictionary<string, string> { ["fields"] = "lossReasonCode" }
                        ),
                    }
                ),
            }
        );

        // When moving from negotiation to lost without lossReasonCode, the SPECIFIC rule should win and prompt for it!
        var contextWithoutLossReason = new WorkflowEvaluationContext(
            CurrentStageKey: "stg.negotiation",
            TargetStageKey: "stg.lost",
            RecordFields: new Dictionary<string, string?>()
        );

        var resultWithoutReason = _workflowEngine.EvaluateTransition(
            workflow,
            contextWithoutLossReason
        );

        resultWithoutReason.IsAllowed.Should().BeFalse();
        resultWithoutReason.ErrorCode.Should().Be("CRM_STAGE_EXIT_FIELD_REQUIRED");
        resultWithoutReason.RequiredPromptFields.Should().Contain("lossReasonCode");

        // When moving from discovery to lost, the global wildcard applies (no prompt requirement)
        var contextFromDiscovery = new WorkflowEvaluationContext(
            CurrentStageKey: "stg.discovery",
            TargetStageKey: "stg.lost",
            RecordFields: new Dictionary<string, string?>()
        );
        var resultFromDiscovery = _workflowEngine.EvaluateTransition(
            workflow,
            contextFromDiscovery
        );
        resultFromDiscovery.IsAllowed.Should().BeTrue();
    }

    [Fact]
    public void UniversalWorkflowEngine_AllowInboundFromAny_ShouldSynthesizeInboundWildcard()
    {
        // Target stage has AllowInboundFromAny = true, but no explicit transitions in the list
        var workflow = new WorkflowDefinitionSpec(
            Id: "wf-test",
            Code: "test.deal",
            EntityType: "deal",
            NameEn: "Test Deal",
            NameAr: "صفقة اختبار",
            Version: 1,
            Stages: new List<WorkflowStageSpec>
            {
                new("stg.discovery", 1, "todo", "Discovery", "استكشاف", 10, 5, false),
                new("stg.qualification", 2, "in_progress", "Qualification", "تأهيل", 25, 5, false),
                new(
                    StageKey: "stg.parked",
                    SortOrder: 3,
                    StatusCategory: "in_progress",
                    LabelEn: "Parked / On Hold",
                    LabelAr: "معلق",
                    ProbabilityPercent: 0,
                    SlaTargetDays: 0,
                    TriggersDealConversion: false,
                    RequiredExitFields: null,
                    Properties: null,
                    AllowInboundFromAny: true
                ),
            },
            Transitions: new List<WorkflowTransitionSpec>
            {
                // Only direct discovery -> qualification
                new(
                    "tr-disc-qual",
                    "Qualify",
                    "تأهيل",
                    new[] { "stg.discovery" },
                    "stg.qualification"
                ),
            }
        );

        var context = new WorkflowEvaluationContext(
            CurrentStageKey: "stg.qualification",
            TargetStageKey: "stg.parked"
        );

        // Moving from qualification -> parked has no explicit transition, but parked has AllowInboundFromAny = true
        var result = _workflowEngine.EvaluateTransition(workflow, context);

        result.IsAllowed.Should().BeTrue();
    }

    [Fact]
    public void UniversalWorkflowEngine_ClosedLostStage_ShouldAllowOutboundReopenTransition()
    {
        // Stage with status category "lost" can have an outbound transition to an open stage
        var workflow = new WorkflowDefinitionSpec(
            Id: "wf-test",
            Code: "test.deal",
            EntityType: "deal",
            NameEn: "Test Deal",
            NameAr: "صفقة اختبار",
            Version: 1,
            Stages: new List<WorkflowStageSpec>
            {
                new("stg.discovery", 1, "todo", "Discovery", "استكشاف", 10, 5, false),
                new("stg.lost", 2, "lost", "Closed Lost", "إغلاق خاسر", 0, 0, false),
            },
            Transitions: new List<WorkflowTransitionSpec>
            {
                new(
                    Id: "tr-lost-reopen",
                    NameEn: "Reopen to Discovery",
                    NameAr: "إعادة فتح للاستكشاف",
                    FromStageKeys: new[] { "stg.lost" },
                    ToStageKey: "stg.discovery",
                    Rules: new[]
                    {
                        new WorkflowRuleSpec("RequestInput", "input.require_reason_and_note"),
                    }
                ),
            }
        );

        var context = new WorkflowEvaluationContext(
            CurrentStageKey: "stg.lost",
            TargetStageKey: "stg.discovery",
            Reason: "Customer re-engaged after funding round"
        );

        var result = _workflowEngine.EvaluateTransition(workflow, context);
        result.IsAllowed.Should().BeTrue();
    }

    #endregion

    #region 2. MoveOpportunityStageCommandHandler Tests

    [Fact]
    public async Task MoveOpportunityStage_ToTerminalWon_ShouldAtomicallyCloseOpportunityWon()
    {
        // Arrange
        var pipelineId = Guid.NewGuid();
        var canonicalContactId = Guid.NewGuid();
        var pipeline = new CrmPipeline
        {
            Id = pipelineId,
            TenantId = _tenantId,
            Key = "default",
            EntityType = "deal",
            IsDefault = true,
            NameEn = "Commercial Pipeline",
            Stages = new List<CrmPipelineStage>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = "default.negotiation",
                    SortOrder = 5,
                    LabelEn = "Negotiation",
                    StatusCategory = "in_progress",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = "default.closed_won",
                    SortOrder = 6,
                    LabelEn = "Closed Won",
                    StatusCategory = "done",
                    ProbabilityPercent = 100,
                },
            },
            TransitionsJson = JsonSerializer.Serialize(
                new[]
                {
                    new
                    {
                        id = "tr-neg-won",
                        nameEn = "Close Won",
                        fromStageKeys = new[] { "default.negotiation" },
                        toStageKey = "default.closed_won",
                        rules = new
                        {
                            allowRollback = false,
                            requireVerifiedContact = true,
                            promptFields = new[] { "closeNotes" },
                        },
                    },
                }
            ),
        };

        var oppId = Guid.NewGuid();
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            PipelineId = pipelineId,
            Title = "Enterprise Deal",
            StageKey = "default.negotiation",
            CanonicalContactId = canonicalContactId,
            EstimatedAmount = 200000m,
            Status = OpportunityStatus.Open,
            RowVersion = new byte[] { 1, 2, 3 },
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);
        _pipelineRepository
            .GetByIdWithStagesAsync(pipelineId, Arg.Any<CancellationToken>())
            .Returns(pipeline);

        var handler = new MoveOpportunityStageCommandHandler(
            _opportunityRepository,
            _pipelineRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new MoveOpportunityStageCommand(
            OpportunityId: $"enc_{oppId:N}",
            TargetStageKey: "default.closed_won",
            ExpectedRowVersion: Convert.ToBase64String(opp.RowVersion),
            CloseNotes: "Contract signed by VP Procurement",
            ActualAmount: 250000m,
            WinReasonCode: "price_competitive",
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        opp.IsClosed.Should().BeTrue();
        opp.Status.Should().Be(OpportunityStatus.Won);
        opp.StageKey.Should().Be("default.closed_won");
        opp.EstimatedAmount.Should().Be(250000m);
        opp.CloseNotes.Should().Be("Contract signed by VP Procurement");
        opp.ClosedAtUtc.Should().NotBeNull();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MoveOpportunityStage_ToTerminalLost_WithoutLossReason_ShouldFailValidation()
    {
        // Arrange
        var pipelineId = Guid.NewGuid();
        var pipeline = new CrmPipeline
        {
            Id = pipelineId,
            TenantId = _tenantId,
            Key = "default",
            EntityType = "deal",
            IsDefault = true,
            Stages = new List<CrmPipelineStage>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = "default.proposal",
                    SortOrder = 4,
                    LabelEn = "Proposal",
                    StatusCategory = "in_progress",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = "default.closed_lost",
                    SortOrder = 7,
                    LabelEn = "Closed Lost",
                    StatusCategory = "lost",
                    PropertiesJson = "{\"allowInboundFromAny\":true}",
                },
            },
            TransitionsJson = JsonSerializer.Serialize(
                new[]
                {
                    new
                    {
                        id = "tr-any-lost",
                        nameEn = "Close Lost",
                        fromStageKeys = new[] { "*" },
                        toStageKey = "default.closed_lost",
                        rules = new
                        {
                            allowRollback = false,
                            promptFields = new[] { "lossReasonCode" },
                            requiredFieldKeys = new[] { "lossReasonCode" },
                        },
                    },
                }
            ),
        };

        var oppId = Guid.NewGuid();
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            PipelineId = pipelineId,
            Title = "Missed Deal",
            StageKey = "default.proposal",
            EstimatedAmount = 50000m,
            Status = OpportunityStatus.Open,
            RowVersion = new byte[] { 1, 2, 3 },
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);
        _pipelineRepository
            .GetByIdWithStagesAsync(pipelineId, Arg.Any<CancellationToken>())
            .Returns(pipeline);

        var handler = new MoveOpportunityStageCommandHandler(
            _opportunityRepository,
            _pipelineRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        // Command missing LossReasonCode
        var command = new MoveOpportunityStageCommand(
            OpportunityId: $"enc_{oppId:N}",
            TargetStageKey: "default.closed_lost",
            ExpectedRowVersion: Convert.ToBase64String(opp.RowVersion),
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_STAGE_LOSS_REASON_REQUIRED");
    }

    [Fact]
    public async Task MoveOpportunityStage_ReopenFromClosedToOpenStage_ShouldAtomicallyReopen()
    {
        // Arrange
        var pipelineId = Guid.NewGuid();
        var pipeline = new CrmPipeline
        {
            Id = pipelineId,
            TenantId = _tenantId,
            Key = "default",
            EntityType = "deal",
            IsDefault = true,
            Stages = new List<CrmPipelineStage>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = "default.discovery",
                    SortOrder = 1,
                    LabelEn = "Discovery",
                    StatusCategory = "todo",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = "default.closed_lost",
                    SortOrder = 7,
                    LabelEn = "Closed Lost",
                    StatusCategory = "lost",
                },
            },
            TransitionsJson = JsonSerializer.Serialize(
                new[]
                {
                    new
                    {
                        id = "tr-lost-reopen",
                        nameEn = "Reopen Deal",
                        fromStageKeys = new[] { "default.closed_lost" },
                        toStageKey = "default.discovery",
                        rules = new
                        {
                            allowRollback = true,
                            promptForComment = true,
                            promptFields = new[] { "reason", "stageTransitionNote" },
                        },
                    },
                }
            ),
        };

        var oppId = Guid.NewGuid();
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            PipelineId = pipelineId,
            Title = "Revived Deal",
            StageKey = "default.closed_lost",
            Status = OpportunityStatus.Lost,
            LossReasonCode = "budget_frozen",
            ClosedAtUtc = DateTime.UtcNow.AddMonths(-1),
            RowVersion = new byte[] { 1, 2, 3 },
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);
        _pipelineRepository
            .GetByIdWithStagesAsync(pipelineId, Arg.Any<CancellationToken>())
            .Returns(pipeline);

        var handler = new MoveOpportunityStageCommandHandler(
            _opportunityRepository,
            _pipelineRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new MoveOpportunityStageCommand(
            OpportunityId: $"enc_{oppId:N}",
            TargetStageKey: "default.discovery",
            ExpectedRowVersion: Convert.ToBase64String(opp.RowVersion),
            Reason: "Customer received Q1 budget approval",
            StageTransitionNote: "Re-initiating discovery workshop",
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        opp.IsClosed.Should().BeFalse();
        opp.Status.Should().Be(OpportunityStatus.Open);
        opp.ClosedAtUtc.Should().BeNull();
        opp.LossReasonCode.Should().BeNull();
        opp.StageKey.Should().Be("default.discovery");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    #endregion

    #region 3. MoveLeadStageCommandHandler Tests

    [Fact]
    public async Task MoveLeadStage_ToStageWithTriggerDealConversion_ShouldAtomicallyCreateDealAndConvertLead()
    {
        // Arrange
        var pipelineId = Guid.NewGuid();
        var leadPipeline = new CrmPipeline
        {
            Id = pipelineId,
            TenantId = _tenantId,
            Key = "lead.default",
            EntityType = "lead",
            IsDefault = true,
            Stages = new List<CrmPipelineStage>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = "lead.working",
                    SortOrder = 2,
                    LabelEn = "Working",
                    StatusCategory = "in_progress",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = "lead.converted",
                    SortOrder = 4,
                    LabelEn = "Converted to Deal",
                    StatusCategory = "done",
                    TriggerDealConversion = true,
                },
            },
            TransitionsJson = JsonSerializer.Serialize(
                new[]
                {
                    new
                    {
                        id = "tr-lead-conv",
                        nameEn = "Convert",
                        fromStageKeys = new[] { "lead.working" },
                        toStageKey = "lead.converted",
                        rules = new { allowRollback = true, triggerDealConversion = true },
                    },
                }
            ),
        };

        var leadId = Guid.NewGuid();
        var canonicalContactId = Guid.NewGuid();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            PipelineId = pipelineId,
            Title = "Enterprise Football Lead",
            StageKey = "lead.working",
            Status = LeadStatus.Working,
            RowVersion = new byte[] { 1, 2, 3 },
        };

        var dealPipeline = new CrmPipeline
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Key = "default",
            EntityType = "deal",
            IsDefault = true,
            Stages = new List<CrmPipelineStage>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    StageKey = "default.discovery",
                    SortOrder = 1,
                    LabelEn = "Discovery",
                    StatusCategory = "todo",
                },
            },
        };

        _leadRepository.GetByIdAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);
        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);
        _pipelineRepository
            .GetByIdWithStagesAsync(pipelineId, Arg.Any<CancellationToken>())
            .Returns(leadPipeline);
        _pipelineRepository
            .GetActivePipelineAsync("lead", Arg.Any<CancellationToken>())
            .Returns(leadPipeline);
        _pipelineRepository
            .GetActivePipelineAsync("lead", Arg.Any<CancellationToken>())
            .Returns(leadPipeline);
        _pipelineRepository
            .EnsureDefaultPipelineAsync(Arg.Any<CancellationToken>())
            .Returns(dealPipeline);

        CrmOpportunity? createdOpportunity = null;
        await _opportunityRepository.AddAsync(
            Arg.Do<CrmOpportunity>(opp => createdOpportunity = opp),
            Arg.Any<CancellationToken>()
        );

        var handler = new MoveLeadStageCommandHandler(
            _leadRepository,
            _pipelineRepository,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _restrictedFieldsResolver,
            opportunityRepository: _opportunityRepository
        );

        var command = new MoveLeadStageCommand(
            LeadId: $"enc_{leadId:N}",
            TargetStageKey: "lead.converted",
            ExpectedRowVersion: Convert.ToBase64String(lead.RowVersion),
            CanonicalContactId: $"enc_{canonicalContactId:N}",
            EstimatedValue: 120000m,
            Currency: "SAR",
            ConvertDealTitle: "Al-Ahly Club Enterprise Deal"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        lead.Status.Should().Be(LeadStatus.Converted);
        lead.StageKey.Should().Be("lead.converted");
        lead.ConvertedOpportunityId.Should().NotBeNull();

        createdOpportunity.Should().NotBeNull();
        createdOpportunity!.Title.Should().Be("Al-Ahly Club Enterprise Deal");
        createdOpportunity.EstimatedAmount.Should().Be(120000m);
        createdOpportunity.CurrencyCode.Should().Be("SAR");
        createdOpportunity.CanonicalContactId.Should().Be(canonicalContactId);
        createdOpportunity.StageKey.Should().Be("default.discovery");

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MoveLeadStage_ToDisqualifiedStage_ShouldUpdateStatusToDisqualified()
    {
        // Arrange
        var pipelineId = Guid.NewGuid();
        var leadPipeline = new CrmPipeline
        {
            Id = pipelineId,
            TenantId = _tenantId,
            Key = "lead.default",
            EntityType = "lead",
            IsDefault = true,
            Stages = new List<CrmPipelineStage>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = "lead.working",
                    SortOrder = 2,
                    LabelEn = "Working",
                    StatusCategory = "in_progress",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = "lead.disqualified",
                    SortOrder = 5,
                    LabelEn = "Disqualified",
                    StatusCategory = "lost",
                },
            },
            TransitionsJson = JsonSerializer.Serialize(
                new[]
                {
                    new
                    {
                        id = "tr-lead-disq",
                        nameEn = "Disqualify",
                        fromStageKeys = new[] { "*" },
                        toStageKey = "lead.disqualified",
                        rules = new
                        {
                            allowRollback = false,
                            promptFields = new[] { "disqualificationReasonCode", "reason" },
                        },
                    },
                }
            ),
        };

        var leadId = Guid.NewGuid();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            PipelineId = pipelineId,
            Title = "Low Budget Inquiry",
            StageKey = "lead.working",
            Status = LeadStatus.Working,
            RowVersion = new byte[] { 1, 2, 3 },
        };

        _leadRepository.GetByIdAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);
        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);
        _pipelineRepository
            .GetByIdWithStagesAsync(pipelineId, Arg.Any<CancellationToken>())
            .Returns(leadPipeline);
        _pipelineRepository
            .GetActivePipelineAsync("lead", Arg.Any<CancellationToken>())
            .Returns(leadPipeline);

        var handler = new MoveLeadStageCommandHandler(
            _leadRepository,
            _pipelineRepository,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _restrictedFieldsResolver,
            opportunityRepository: _opportunityRepository
        );

        var command = new MoveLeadStageCommand(
            LeadId: $"enc_{leadId:N}",
            TargetStageKey: "lead.disqualified",
            ExpectedRowVersion: Convert.ToBase64String(lead.RowVersion),
            DisqualificationReasonCode: "no_budget",
            Reason: "Prospect budget is below minimum threshold"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        lead.Status.Should().Be(LeadStatus.Disqualified);
        lead.StageKey.Should().Be("lead.disqualified");
        lead.DisqualifiedAtUtc.Should().NotBeNull();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    #endregion
}
