using System.Linq.Expressions;
using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Commands.Opportunities;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.Mapping;
using CRM.Application.Queries.Opportunities;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests;

public class OpportunityLifecycleTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly ICurrentUser _currentUser;
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICrmAccountContactRefRepository _accountContactRefRepository;
    private readonly ICrmContactOperationCorrelationRepository _correlationRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmIdempotencyStore _idempotencyStore;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;

    private readonly List<CrmPipelineStage> _stages;
    private readonly CrmPipeline _defaultPipeline;

    public OpportunityLifecycleTests()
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
        _currentUser.HasPermission("crm.records.assign").Returns(true);

        _opportunityRepository = Substitute.For<ICrmOpportunityRepository>();
        _pipelineRepository = Substitute.For<ICrmPipelineRepository>();
        _accountContactRefRepository = Substitute.For<ICrmAccountContactRefRepository>();
        _correlationRepository = Substitute.For<ICrmContactOperationCorrelationRepository>();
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
                Arg.Any<CrmGrantEntityType>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        _idEncryption = Substitute.For<IIdEncryptionService>();
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc_{ci.Arg<Guid>()}");
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var raw = ci.Arg<string>();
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

        var pipelineId = Guid.NewGuid();
        _stages = new List<CrmPipelineStage>
        {
            new()
            {
                Id = Guid.NewGuid(),
                PipelineId = pipelineId,
                StageKey = "default.discovery",
                LabelEn = "Discovery",
                LabelAr = "استكشاف",
                SortOrder = 10,
            },
            new()
            {
                Id = Guid.NewGuid(),
                PipelineId = pipelineId,
                StageKey = "default.qualification",
                LabelEn = "Qualification",
                LabelAr = "تأهيل",
                SortOrder = 20,
            },
            new()
            {
                Id = Guid.NewGuid(),
                PipelineId = pipelineId,
                StageKey = "default.solution_fit",
                LabelEn = "Solution Fit",
                LabelAr = "ملاءمة الحل",
                SortOrder = 30,
            },
            new()
            {
                Id = Guid.NewGuid(),
                PipelineId = pipelineId,
                StageKey = "default.proposal",
                LabelEn = "Proposal",
                LabelAr = "عرض السعر",
                SortOrder = 40,
            },
            new()
            {
                Id = Guid.NewGuid(),
                PipelineId = pipelineId,
                StageKey = "default.negotiation",
                LabelEn = "Negotiation",
                LabelAr = "تفاوض",
                SortOrder = 50,
            },
        };

        _defaultPipeline = new CrmPipeline
        {
            Id = pipelineId,
            TenantId = _tenantId,
            Key = "default",
            NameEn = "Standard Pipeline",
            Stages = _stages,
        };

        _pipelineRepository
            .EnsureDefaultPipelineAsync(Arg.Any<CancellationToken>())
            .Returns(_defaultPipeline);
        _pipelineRepository
            .GetByIdWithStagesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(_defaultPipeline);
    }

    [Fact]
    public async Task CreateOpportunity_DirectCreate_WithRationale_ShouldCreateSuccessfullyInDiscoveryStage()
    {
        var handler = new CreateOpportunityCommandHandler(
            _opportunityRepository,
            _pipelineRepository,
            _accountContactRefRepository,
            _correlationRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new CreateOpportunityCommand(
            Title: "Enterprise Annual Contract",
            EstimatedAmount: 150000m,
            CurrencyCode: "SAR",
            DirectCreateRationale: "Executive direct referral by board member",
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Title.Should().Be("Enterprise Annual Contract");
        result.Value.StageKey.Should().Be("default.discovery");
        result.Value.EstimatedAmount.Should().Be(150000m);
        result.Value.DirectCreateRationale.Should().Be("Executive direct referral by board member");
        await _opportunityRepository
            .Received(1)
            .AddAsync(
                Arg.Is<CrmOpportunity>(o => o.Title == "Enterprise Annual Contract"),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateOpportunity_WhenTargetStageIsProposal_WithoutContact_ShouldFailWithContactRequired()
    {
        var handler = new CreateOpportunityCommandHandler(
            _opportunityRepository,
            _pipelineRepository,
            _accountContactRefRepository,
            _correlationRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new CreateOpportunityCommand(
            Title: "Direct Proposal Deal",
            EstimatedAmount: 50000m,
            TargetStageKey: "default.proposal",
            CanonicalContactId: null,
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_OPPORTUNITY_CONTACT_REQUIRED");
    }

    [Fact]
    public async Task CreateOpportunity_WhenTargetStageIsTerminalWonOrLost_ShouldFailValidation()
    {
        var handler = new CreateOpportunityCommandHandler(
            _opportunityRepository,
            _pipelineRepository,
            _accountContactRefRepository,
            _correlationRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new CreateOpportunityCommand(
            Title: "Direct Won Deal",
            EstimatedAmount: 50000m,
            TargetStageKey: "default.closed_won",
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_STAGE_TERMINAL_USE_CLOSE_ENDPOINT");
    }

    [Fact]
    public async Task MoveOpportunityStage_AdjacentForward_ShouldSucceedWithoutOverridePermission()
    {
        var oppId = Guid.NewGuid();
        var discoveryStage = _stages[0];
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Active Opportunity",
            PipelineId = _defaultPipeline.Id,
            StageId = discoveryStage.Id,
            StageKey = discoveryStage.StageKey,
            StageLabelEnSnapshot = discoveryStage.LabelEn,
            Status = OpportunityStatus.Open,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);

        _currentUser.HasPermission("crm.opportunities.stage.override").Returns(false);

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
            OpportunityId: $"enc_{oppId}",
            TargetStageKey: "default.qualification",
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.StageKey.Should().Be("default.qualification");
        opp.StageKey.Should().Be("default.qualification");
        _opportunityRepository
            .Received(1)
            .AddStageHistory(
                Arg.Is<CrmOpportunityStageHistory>(h =>
                    h.TransitionKind == OpportunityStageTransitionKind.AdjacentForward
                    && !h.UsedStageOverride
                )
            );
    }

    [Fact]
    public async Task MoveOpportunityStage_SkipForward_WithoutOverridePermission_ShouldFailForbidden()
    {
        var oppId = Guid.NewGuid();
        var discoveryStage = _stages[0];
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Active Opportunity",
            PipelineId = _defaultPipeline.Id,
            StageId = discoveryStage.Id,
            StageKey = discoveryStage.StageKey,
            StageLabelEnSnapshot = discoveryStage.LabelEn,
            Status = OpportunityStatus.Open,
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);

        _currentUser.HasPermission("crm.opportunities.stage.override").Returns(false);
        _currentUser.IsSystemProtectedUser.Returns(false);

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
            OpportunityId: $"enc_{oppId}",
            TargetStageKey: "default.solution_fit", // Skipping qualification
            Reason: "Jumping ahead due to client urgency",
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_STAGE_OVERRIDE_FORBIDDEN");
    }

    [Fact]
    public async Task MoveOpportunityStage_SkipForward_WithOverridePermissionAndReason_ShouldSucceed()
    {
        var oppId = Guid.NewGuid();
        var discoveryStage = _stages[0];
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Active Opportunity",
            PipelineId = _defaultPipeline.Id,
            StageId = discoveryStage.Id,
            StageKey = discoveryStage.StageKey,
            StageLabelEnSnapshot = discoveryStage.LabelEn,
            Status = OpportunityStatus.Open,
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);

        _currentUser.HasPermission("crm.opportunities.stage.override").Returns(true);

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
            OpportunityId: $"enc_{oppId}",
            TargetStageKey: "default.solution_fit",
            Reason: "Pre-qualified in previous enterprise cycle",
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.StageKey.Should().Be("default.solution_fit");
        opp.StageKey.Should().Be("default.solution_fit");
        _opportunityRepository
            .Received(1)
            .AddStageHistory(
                Arg.Is<CrmOpportunityStageHistory>(h =>
                    h.TransitionKind == OpportunityStageTransitionKind.OverrideSkipForward
                    && h.UsedStageOverride
                )
            );
    }

    [Fact]
    public async Task MoveOpportunityStage_ToProposal_WithoutContact_ShouldFailContactRequired()
    {
        var oppId = Guid.NewGuid();
        var solFitStage = _stages[2];
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Opportunity Lacking Contact",
            PipelineId = _defaultPipeline.Id,
            StageId = solFitStage.Id,
            StageKey = solFitStage.StageKey,
            StageLabelEnSnapshot = solFitStage.LabelEn,
            Status = OpportunityStatus.Open,
            CanonicalContactId = null, // No Contact!
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);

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
            OpportunityId: $"enc_{oppId}",
            TargetStageKey: "default.proposal",
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_OPPORTUNITY_CONTACT_REQUIRED");
    }

    [Fact]
    public async Task MoveOpportunityStage_WithMismatchedRowVersion_ShouldFailConcurrencyConflict()
    {
        var oppId = Guid.NewGuid();
        var discoveryStage = _stages[0];
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Active Opportunity",
            PipelineId = _defaultPipeline.Id,
            StageId = discoveryStage.Id,
            StageKey = discoveryStage.StageKey,
            StageLabelEnSnapshot = discoveryStage.LabelEn,
            Status = OpportunityStatus.Open,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);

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
            OpportunityId: $"enc_{oppId}",
            TargetStageKey: "default.qualification",
            ExpectedRowVersion: Convert.ToBase64String(Guid.NewGuid().ToByteArray()), // Stale version!
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_CONCURRENCY_CONFLICT");
    }

    [Fact]
    public async Task CloseOpportunity_Won_WithoutContact_ShouldFailContactRequired()
    {
        var oppId = Guid.NewGuid();
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Unverified Contact Opportunity",
            PipelineId = _defaultPipeline.Id,
            StageKey = "default.negotiation",
            Status = OpportunityStatus.Open,
            CanonicalContactId = null, // No Contact!
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);

        var handler = new CloseOpportunityCommandHandler(
            _opportunityRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new CloseOpportunityCommand(
            OpportunityId: $"enc_{oppId}",
            Outcome: OpportunityStatus.Won,
            CloseNotes: "Signed master services contract",
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_OPPORTUNITY_CONTACT_REQUIRED");
    }

    [Fact]
    public async Task CloseOpportunity_Won_WithContactAndCloseNotes_ShouldSucceedAndRecordStageHistory()
    {
        var oppId = Guid.NewGuid();
        var canonicalContactId = Guid.NewGuid();
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Winning Deal",
            PipelineId = _defaultPipeline.Id,
            StageKey = "default.negotiation",
            StageLabelEnSnapshot = "Negotiation",
            Status = OpportunityStatus.Open,
            CanonicalContactId = canonicalContactId,
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);

        var handler = new CloseOpportunityCommandHandler(
            _opportunityRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new CloseOpportunityCommand(
            OpportunityId: $"enc_{oppId}",
            Outcome: OpportunityStatus.Won,
            CloseNotes: "Commercial agreement executed via DocuSign",
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(OpportunityStatus.Won);
        opp.Status.Should().Be(OpportunityStatus.Won);
        opp.CloseNotes.Should().Be("Commercial agreement executed via DocuSign");
        opp.LastActiveStageKey.Should().Be("default.negotiation");
        _opportunityRepository
            .Received(1)
            .AddStageHistory(
                Arg.Is<CrmOpportunityStageHistory>(h =>
                    h.TransitionKind == OpportunityStageTransitionKind.ClosedWon
                    && h.ToStatus == OpportunityStatus.Won
                )
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CloseOpportunity_Lost_WithoutContact_ShouldSucceedAndRecordLossReason()
    {
        var oppId = Guid.NewGuid();
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Early Lost Deal",
            PipelineId = _defaultPipeline.Id,
            StageKey = "default.discovery",
            StageLabelEnSnapshot = "Discovery",
            Status = OpportunityStatus.Open,
            CanonicalContactId = null, // PD-1 allows Lost without Contact
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);

        var handler = new CloseOpportunityCommandHandler(
            _opportunityRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new CloseOpportunityCommand(
            OpportunityId: $"enc_{oppId}",
            Outcome: OpportunityStatus.Lost,
            LossReasonCode: "budget_cut",
            CloseNotes: "Customer cancelled all Q4 IT initiatives",
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(OpportunityStatus.Lost);
        opp.Status.Should().Be(OpportunityStatus.Lost);
        opp.LossReasonCode.Should().Be("budget_cut");
        _opportunityRepository
            .Received(1)
            .AddStageHistory(
                Arg.Is<CrmOpportunityStageHistory>(h =>
                    h.TransitionKind == OpportunityStageTransitionKind.ClosedLost
                    && h.ToStatus == OpportunityStatus.Lost
                )
            );
    }

    [Fact]
    public async Task ReopenOpportunity_WhenClosedWon_ShouldRestoreLastActiveStage()
    {
        var oppId = Guid.NewGuid();
        var canonicalContactId = Guid.NewGuid();
        var negotiationStage = _stages[4];
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Closed Won Deal",
            PipelineId = _defaultPipeline.Id,
            StageId = negotiationStage.Id,
            StageKey = negotiationStage.StageKey,
            StageLabelEnSnapshot = negotiationStage.LabelEn,
            LastActiveStageKey = "default.negotiation",
            Status = OpportunityStatus.Won,
            CanonicalContactId = canonicalContactId,
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);

        var handler = new ReopenOpportunityCommandHandler(
            _opportunityRepository,
            _pipelineRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new ReopenOpportunityCommand(
            OpportunityId: $"enc_{oppId}",
            Reason: "Customer requested contract scope amendment",
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(OpportunityStatus.Open);
        result.Value.StageKey.Should().Be("default.negotiation");
        opp.Status.Should().Be(OpportunityStatus.Open);
        opp.StageKey.Should().Be("default.negotiation");
        _opportunityRepository
            .Received(1)
            .AddStageHistory(
                Arg.Is<CrmOpportunityStageHistory>(h =>
                    h.TransitionKind == OpportunityStageTransitionKind.Reopened
                    && h.ToStatus == OpportunityStatus.Open
                )
            );
    }

    [Fact]
    public async Task ReopenOpportunity_WhenLastActiveStageWasProposal_AndNoContact_ShouldFallbackToPreProposalStage()
    {
        var oppId = Guid.NewGuid();
        var proposalStage = _stages[3];
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Closed Lost Deal without verified contact",
            PipelineId = _defaultPipeline.Id,
            StageId = proposalStage.Id,
            StageKey = proposalStage.StageKey,
            StageLabelEnSnapshot = proposalStage.LabelEn,
            LastActiveStageKey = "default.proposal",
            Status = OpportunityStatus.Lost,
            CanonicalContactId = null, // Contact is missing!
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);

        var handler = new ReopenOpportunityCommandHandler(
            _opportunityRepository,
            _pipelineRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new ReopenOpportunityCommand(
            OpportunityId: $"enc_{oppId}",
            Reason: "Lead re-engaged for qualification",
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(OpportunityStatus.Open);
        // Stage should fallback to solution_fit (pre-proposal stage)
        result.Value.StageKey.Should().Be("default.solution_fit");
        opp.StageKey.Should().Be("default.solution_fit");
    }

    [Fact]
    public async Task UpdateOpportunity_WhenInProposal_AttemptingToClearContact_ShouldFailContactRequired()
    {
        var oppId = Guid.NewGuid();
        var canonicalContactId = Guid.NewGuid();
        var proposalStage = _stages[3];
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Proposal Deal",
            PipelineId = _defaultPipeline.Id,
            StageId = proposalStage.Id,
            StageKey = proposalStage.StageKey,
            StageLabelEnSnapshot = proposalStage.LabelEn,
            Status = OpportunityStatus.Open,
            CanonicalContactId = canonicalContactId,
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);

        var handler = new UpdateOpportunityCommandHandler(
            _opportunityRepository,
            _pipelineRepository,
            _accountContactRefRepository,
            _correlationRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new UpdateOpportunityCommand(
            OpportunityId: $"enc_{oppId}",
            Title: "Proposal Deal Renamed",
            EstimatedAmount: 75000m,
            CanonicalContactId: "", // Attempting to clear contact in proposal!
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_OPPORTUNITY_CONTACT_REQUIRED");
    }

    [Fact]
    public async Task AssignOpportunityOwner_ShouldUpdateOwnerAndAdvanceRowVersion()
    {
        var oppId = Guid.NewGuid();
        var newOwnerId = Guid.NewGuid();
        var discoveryStage = _stages[0];
        var initialRowVersion = Guid.NewGuid().ToByteArray();
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Deal for Reassignment",
            PipelineId = _defaultPipeline.Id,
            StageId = discoveryStage.Id,
            StageKey = discoveryStage.StageKey,
            StageLabelEnSnapshot = discoveryStage.LabelEn,
            Status = OpportunityStatus.Open,
            OwnerUserId = _userId,
            RowVersion = initialRowVersion,
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);

        var handler = new AssignOpportunityOwnerCommandHandler(
            _opportunityRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new AssignOpportunityOwnerCommand(
            OpportunityId: $"enc_{oppId}",
            OwnerUserId: $"enc_{newOwnerId}",
            AssignmentReason: "Reassigned to regional account manager",
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        opp.OwnerUserId.Should().Be(newOwnerId);
        opp.RowVersion.Should().NotBeEquivalentTo(initialRowVersion);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void CrmOpportunityDtoMapper_RestrictedFields_ShouldMaskEstimatedAmountCloseNotesAndApprovalEvidenceRef()
    {
        var opp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Sensitive Enterprise Deal",
            PipelineId = _defaultPipeline.Id,
            StageId = _stages[0].Id,
            StageKey = "default.discovery",
            StageLabelEnSnapshot = "Discovery",
            EstimatedAmount = 250000m,
            CurrencyCode = "SAR",
            CloseNotes = "Secret customer negotiation notes",
            ApprovalEvidenceRef = "evidence_doc_999",
            Status = OpportunityStatus.Won,
        };

        var restricted = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "estimatedAmount",
            "closeNotes",
            "approvalEvidenceRef",
        };

        var dto = CrmOpportunityDtoMapper.MapToDto(opp, restricted, _idEncryption);

        dto.EstimatedAmount.Should().BeNull();
        dto.CloseNotes.Should().BeNull();
        dto.ApprovalEvidenceRef.Should().BeNull();
        dto.MaskedFieldKeys.Should().Contain("estimatedAmount");
        dto.MaskedFieldKeys.Should().Contain("closeNotes");
        dto.MaskedFieldKeys.Should().Contain("approvalEvidenceRef");
    }

    [Fact]
    public async Task CloseOpportunity_CustomerTenantWithHqOutcomeKind_ShouldReturnValidationError()
    {
        var oppId = Guid.NewGuid();
        var canonicalContactId = Guid.NewGuid();
        var currentVersion = Guid.NewGuid().ToByteArray();

        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Customer Deal",
            PipelineId = _defaultPipeline.Id,
            StageId = _stages[3].Id,
            StageKey = "default.proposal",
            StageLabelEnSnapshot = "Proposal",
            CanonicalContactId = canonicalContactId,
            Status = OpportunityStatus.Open,
            RowVersion = currentVersion,
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);

        // Caller is a customer tenant user (ClaimTenantId is non-null)
        var customerUser = Substitute.For<ICurrentUser>();
        customerUser.Id.Returns(_userId);
        customerUser.EffectiveTenantId.Returns(_tenantId);
        customerUser.TenantId.Returns(_tenantId);
        customerUser.ClaimTenantId.Returns(_tenantId);
        customerUser.IsAuthenticated.Returns(true);
        customerUser.IsSystemProtectedUser.Returns(false);
        customerUser.HasPermission("crm.opportunities.close").Returns(true);
        customerUser.HasPermission("provider.sales.fulfillment.request").Returns(false);

        var handler = new CloseOpportunityCommandHandler(
            _opportunityRepository,
            _unitOfWork,
            _idempotencyStore,
            customerUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new CloseOpportunityCommand(
            OpportunityId: $"enc_{oppId}",
            Outcome: OpportunityStatus.Won,
            CloseNotes: "Deal finalized",
            HqOutcomeKind: HqOutcomeKind.NewSaaS,
            ExpectedRowVersion: Convert.ToBase64String(currentVersion),
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_VALIDATION_FAILED");
        result.Error.Message.Should().Contain("HQ");
    }

    [Fact]
    public async Task CloseOpportunity_CustomerTenantWithApprovalEvidenceRef_ShouldReturnValidationError()
    {
        var oppId = Guid.NewGuid();
        var canonicalContactId = Guid.NewGuid();
        var currentVersion = Guid.NewGuid().ToByteArray();

        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Customer Deal",
            PipelineId = _defaultPipeline.Id,
            StageId = _stages[3].Id,
            StageKey = "default.proposal",
            StageLabelEnSnapshot = "Proposal",
            CanonicalContactId = canonicalContactId,
            Status = OpportunityStatus.Open,
            RowVersion = currentVersion,
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);

        var customerUser = Substitute.For<ICurrentUser>();
        customerUser.Id.Returns(_userId);
        customerUser.EffectiveTenantId.Returns(_tenantId);
        customerUser.TenantId.Returns(_tenantId);
        customerUser.ClaimTenantId.Returns(_tenantId);
        customerUser.IsAuthenticated.Returns(true);
        customerUser.IsSystemProtectedUser.Returns(false);
        customerUser.HasPermission("crm.opportunities.close").Returns(true);
        customerUser.HasPermission("provider.sales.fulfillment.request").Returns(false);

        var handler = new CloseOpportunityCommandHandler(
            _opportunityRepository,
            _unitOfWork,
            _idempotencyStore,
            customerUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new CloseOpportunityCommand(
            OpportunityId: $"enc_{oppId}",
            Outcome: OpportunityStatus.Won,
            CloseNotes: "Deal finalized",
            ApprovalEvidenceRef: "tamper_evidence_ref",
            ExpectedRowVersion: Convert.ToBase64String(currentVersion),
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_VALIDATION_FAILED");
    }

    [Fact]
    public async Task CloseOpportunity_HqWon_WithNewSaaS_RecordsWonActivity_AndZeroTenantProvisioningSideEffects()
    {
        var oppId = Guid.NewGuid();
        var canonicalContactId = Guid.NewGuid();
        var currentVersion = Guid.NewGuid().ToByteArray();

        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Enterprise Deal",
            PipelineId = _defaultPipeline.Id,
            StageId = _stages[3].Id,
            StageKey = "default.proposal",
            StageLabelEnSnapshot = "Proposal",
            CanonicalContactId = canonicalContactId,
            Status = OpportunityStatus.Open,
            RowVersion = currentVersion,
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);

        var hqUser = Substitute.For<ICurrentUser>();
        hqUser.Id.Returns(_userId);
        hqUser.EffectiveTenantId.Returns(_tenantId);
        hqUser.TenantId.Returns(_tenantId);
        hqUser.ClaimTenantId.Returns((Guid?)null); // platform HQ user
        hqUser.IsAuthenticated.Returns(true);
        hqUser.IsSystemProtectedUser.Returns(true);
        hqUser.HasPermission("crm.opportunities.close").Returns(true);
        hqUser.HasPermission("provider.sales.fulfillment.request").Returns(true);

        var activityRepo = Substitute.For<ICrmSalesActivityRepository>();

        var handler = new CloseOpportunityCommandHandler(
            _opportunityRepository,
            _unitOfWork,
            _idempotencyStore,
            hqUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver,
            activityRepo
        );

        var command = new CloseOpportunityCommand(
            OpportunityId: $"enc_{oppId}",
            Outcome: OpportunityStatus.Won,
            CloseNotes: "Enterprise contract signed.",
            HqOutcomeKind: HqOutcomeKind.NewSaaS,
            ApprovalEvidenceRef: "signed_contract_doc_123",
            ExpectedRowVersion: Convert.ToBase64String(currentVersion),
            IdempotencyKey: Guid.NewGuid().ToString(),
            ProvisioningTenantName: "Al-Ahly Sports Academy",
            ProvisioningTenantCode: "ALAHLY",
            ProvisioningUserEmail: "admin@alahly.example",
            ProvisioningEditionId: "sports-enterprise",
            ProvisioningSubscriptionType: "Commercial"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value!.Status.Should().Be(OpportunityStatus.Won);

        await activityRepo
            .Received(1)
            .AddAsync(
                Arg.Is<CrmSalesActivity>(a =>
                    a.OpportunityId == oppId
                    && a.ActivityKind == SalesActivityKind.ClosedWon
                    && a.Summary.Contains("Enterprise Deal")
                ),
                Arg.Any<CancellationToken>()
            );

        opp.Status.Should().Be(OpportunityStatus.Won);
        opp.CloseNotes.Should().Be("Enterprise contract signed.");
    }

    [Fact]
    public void CreateOpportunityCommand_ShouldImplementIHasRestrictableFields()
    {
        var command = new CreateOpportunityCommand(Title: "Test", EstimatedAmount: 1000m);

        command.Should().BeAssignableTo<IHasRestrictableFields>();
        command.RestrictableResource.Should().Be("crm.opportunities");
    }

    [Fact]
    public async Task MoveOpportunityStage_WhenCurrentStageHasRequiredExitFieldsAndMissing_ShouldFailValidation()
    {
        var oppId = Guid.NewGuid();
        var discoveryStage = _stages[0];
        discoveryStage.RequiredExitFieldsJson = "[\"estimatedAmount\",\"targetCloseDate\"]";

        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Deal Missing Exit Fields",
            PipelineId = _defaultPipeline.Id,
            StageId = discoveryStage.Id,
            StageKey = discoveryStage.StageKey,
            StageLabelEnSnapshot = discoveryStage.LabelEn,
            Status = OpportunityStatus.Open,
            EstimatedAmount = 0m,
            TargetCloseDate = null,
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);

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
            OpportunityId: $"enc_{oppId}",
            TargetStageKey: "default.qualification",
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_STAGE_EXIT_FIELD_REQUIRED");
        result.Error.Message.Should().Contain("Estimated Deal Amount");
    }

    [Fact]
    public async Task MoveOpportunityStage_WhenCurrentStageHasRequiredExitFieldsAndSuppliedInCommand_ShouldUpdateAndSucceed()
    {
        var oppId = Guid.NewGuid();
        var discoveryStage = _stages[0];
        discoveryStage.RequiredExitFieldsJson = "[\"estimatedAmount\",\"targetCloseDate\"]";

        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Deal Supplying Exit Fields Inline",
            PipelineId = _defaultPipeline.Id,
            StageId = discoveryStage.Id,
            StageKey = discoveryStage.StageKey,
            StageLabelEnSnapshot = discoveryStage.LabelEn,
            Status = OpportunityStatus.Open,
            EstimatedAmount = 0m,
            TargetCloseDate = null,
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);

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

        var closeDate = DateTime.UtcNow.AddDays(30);
        var command = new MoveOpportunityStageCommand(
            OpportunityId: $"enc_{oppId}",
            TargetStageKey: "default.qualification",
            IdempotencyKey: Guid.NewGuid().ToString(),
            EstimatedAmount: 185000m,
            TargetCloseDate: closeDate
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        opp.EstimatedAmount.Should().Be(185000m);
        opp.TargetCloseDate.Should().NotBeNull();
        opp.StageKey.Should().Be("default.qualification");
    }

    [Fact]
    public async Task MoveOpportunityStage_WhenSolutionFitAndContactRoleRequired_ShouldPersistFieldsAndLogActivity()
    {
        var oppId = Guid.NewGuid();
        var qualStage = _stages[1];
        qualStage.RequiredExitFieldsJson = "[\"primaryContactRole\",\"solutionFitConfirmed\"]";

        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Enterprise Stadium Deal",
            PipelineId = _defaultPipeline.Id,
            StageId = qualStage.Id,
            StageKey = qualStage.StageKey,
            StageLabelEnSnapshot = qualStage.LabelEn,
            Status = OpportunityStatus.Open,
            EstimatedAmount = 250000m,
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);

        var activityRepository = Substitute.For<ICrmSalesActivityRepository>();

        var handler = new MoveOpportunityStageCommandHandler(
            _opportunityRepository,
            _pipelineRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver,
            activityRepository
        );

        var missingCmd = new MoveOpportunityStageCommand(
            OpportunityId: $"enc_{oppId}",
            TargetStageKey: "default.solution_fit",
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var failResult = await handler.Handle(missingCmd, CancellationToken.None);
        failResult.IsSuccess.Should().BeFalse();
        failResult.Error.Code.Should().Be("CRM_STAGE_EXIT_FIELD_REQUIRED");

        var validCmd = new MoveOpportunityStageCommand(
            OpportunityId: $"enc_{oppId}",
            TargetStageKey: "default.solution_fit",
            IdempotencyKey: Guid.NewGuid().ToString(),
            PrimaryContactRole: "Decision Maker",
            SolutionFitConfirmed: true,
            StageTransitionNote: "Confirmed technical architecture with VP of Operations"
        );

        var okResult = await handler.Handle(validCmd, CancellationToken.None);
        okResult.IsSuccess.Should().BeTrue();
        okResult.Value.PrimaryContactRole.Should().Be("Decision Maker");
        okResult.Value.SolutionFitConfirmed.Should().BeTrue();
        opp.ExitChecklistJson.Should().Contain("Decision Maker");
        await activityRepository
            .Received(1)
            .AddAsync(
                Arg.Is<CrmSalesActivity>(a =>
                    a.OpportunityId == oppId
                    && a.ActivityKind == SalesActivityKind.StageMoved
                    && a.BodyText != null
                    && a.BodyText.Contains("Confirmed technical architecture")
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task MoveOpportunityStage_SkipForward_WhenIntermediateStageHasRequiredExitFields_ShouldEnforceTraversedGates()
    {
        var oppId = Guid.NewGuid();
        var canonicalContactId = Guid.NewGuid();
        var discoveryStage = _stages[0];
        var qualStage = _stages[1];
        var solFitStage = _stages[2];

        discoveryStage.RequiredExitFieldsJson = "[\"estimatedAmount\"]";
        qualStage.RequiredExitFieldsJson = "[\"primaryContactRole\"]";
        solFitStage.RequiredExitFieldsJson = "[\"solutionFitConfirmed\"]";

        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Deal Skipping From Discovery To Proposal",
            PipelineId = _defaultPipeline.Id,
            StageId = discoveryStage.Id,
            StageKey = discoveryStage.StageKey,
            StageLabelEnSnapshot = discoveryStage.LabelEn,
            Status = OpportunityStatus.Open,
            CanonicalContactId = canonicalContactId,
            EstimatedAmount = 150000m,
            PrimaryContactRole = null,
            SolutionFitConfirmed = false,
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);
        _currentUser.HasPermission("crm.opportunities.stage.override").Returns(true);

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

        // Attempt 1: Missing intermediate stage exit fields (primaryContactRole and solutionFitConfirmed)
        var missingIntermediateCmd = new MoveOpportunityStageCommand(
            OpportunityId: $"enc_{oppId}",
            TargetStageKey: "default.proposal",
            Reason: "Fast-tracking executive deal",
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var blockedResult = await handler.Handle(missingIntermediateCmd, CancellationToken.None);
        blockedResult.IsSuccess.Should().BeFalse();
        blockedResult.Error.Code.Should().Be("CRM_STAGE_EXIT_FIELD_REQUIRED");
        blockedResult.Error.Message.Should().Contain("Primary Contact Role");

        // Attempt 2: Supplying all traversed stage exit fields inline succeeds
        var completeCmd = new MoveOpportunityStageCommand(
            OpportunityId: $"enc_{oppId}",
            TargetStageKey: "default.proposal",
            Reason: "Fast-tracking executive deal",
            PrimaryContactRole: "Executive Sponsor",
            SolutionFitConfirmed: true,
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var successResult = await handler.Handle(completeCmd, CancellationToken.None);
        successResult.IsSuccess.Should().BeTrue();
        opp.StageKey.Should().Be("default.proposal");
        opp.PrimaryContactRole.Should().Be("Executive Sponsor");
        opp.SolutionFitConfirmed.Should().BeTrue();
    }

    [Fact]
    public async Task MoveOpportunityStage_WithNegativeEstimatedAmount_ShouldFailValidation()
    {
        var oppId = Guid.NewGuid();
        var discoveryStage = _stages[0];
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Negative Amount Attack Deal",
            PipelineId = _defaultPipeline.Id,
            StageId = discoveryStage.Id,
            StageKey = discoveryStage.StageKey,
            StageLabelEnSnapshot = discoveryStage.LabelEn,
            Status = OpportunityStatus.Open,
            EstimatedAmount = 50000m,
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);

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
            OpportunityId: $"enc_{oppId}",
            TargetStageKey: "default.qualification",
            EstimatedAmount: -99999m,
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_VALIDATION_FAILED");
        opp.EstimatedAmount.Should().Be(50000m);
    }

    [Fact]
    public async Task MoveOpportunityStage_WithZeroEstimatedAmount_WhenAmountExitGateIsRequired_ShouldRejectZero()
    {
        var oppId = Guid.NewGuid();
        var discoveryStage = _stages[0];
        discoveryStage.RequiredExitFieldsJson = "[\"estimatedAmount\"]";

        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Zero Amount Override Attempt",
            PipelineId = _defaultPipeline.Id,
            StageId = discoveryStage.Id,
            StageKey = discoveryStage.StageKey,
            StageLabelEnSnapshot = discoveryStage.LabelEn,
            Status = OpportunityStatus.Open,
            EstimatedAmount = 50000m,
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);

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
            OpportunityId: $"enc_{oppId}",
            TargetStageKey: "default.qualification",
            EstimatedAmount: 0m,
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_STAGE_EXIT_FIELD_REQUIRED");
    }

    [Fact]
    public async Task CreateOpportunity_WithUnknownTargetStageKey_ShouldFailValidationInsteadOfSilentFallback()
    {
        var handler = new CreateOpportunityCommandHandler(
            _opportunityRepository,
            _pipelineRepository,
            _accountContactRefRepository,
            _correlationRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new CreateOpportunityCommand(
            Title: "Bogus Stage Deal",
            EstimatedAmount: 25000m,
            TargetStageKey: "bogus.nonexistent_stage",
            DirectCreateRationale: "Testing invalid target stage rejection",
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_VALIDATION_FAILED");
        result.Error.Message.Should().Contain("bogus.nonexistent_stage");
    }

    [Fact]
    public async Task CreateOpportunity_DirectlyIntoLaterStage_WhenPriorStageHasRequiredExitFields_ShouldEnforceTraversedGates()
    {
        var canonicalContactId = Guid.NewGuid();
        _stages[0].RequiredExitFieldsJson = "[\"targetCloseDate\"]";

        var handler = new CreateOpportunityCommandHandler(
            _opportunityRepository,
            _pipelineRepository,
            _accountContactRefRepository,
            _correlationRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var missingCloseDateCmd = new CreateOpportunityCommand(
            Title: "Direct Proposal Without Close Date",
            EstimatedAmount: 80000m,
            TargetStageKey: "default.proposal",
            CanonicalContactId: $"enc_{canonicalContactId}",
            TargetCloseDate: null,
            DirectCreateRationale: "Executive fast-track deal",
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var blockedResult = await handler.Handle(missingCloseDateCmd, CancellationToken.None);
        blockedResult.IsSuccess.Should().BeFalse();
        blockedResult.Error.Code.Should().Be("CRM_STAGE_EXIT_FIELD_REQUIRED");
        blockedResult.Error.Message.Should().Contain("Target Close Date");

        var validCmd = new CreateOpportunityCommand(
            Title: "Direct Proposal With Close Date",
            EstimatedAmount: 80000m,
            TargetStageKey: "default.proposal",
            CanonicalContactId: $"enc_{canonicalContactId}",
            TargetCloseDate: DateTime.UtcNow.AddDays(30),
            DirectCreateRationale: "Executive fast-track deal",
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var allowedResult = await handler.Handle(validCmd, CancellationToken.None);
        allowedResult.IsSuccess.Should().BeTrue();
        allowedResult.Value.StageKey.Should().Be("default.proposal");
    }

    [Fact]
    public async Task ReopenOpportunity_WithWhitespacePaddedShortReason_ShouldFailValidation()
    {
        var oppId = Guid.NewGuid();
        var closedOpp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Closed Lost Deal",
            PipelineId = _defaultPipeline.Id,
            StageId = _stages[0].Id,
            StageKey = "default.closed_lost",
            LastActiveStageKey = "default.discovery",
            Status = OpportunityStatus.Lost,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(closedOpp);

        var handler = new ReopenOpportunityCommandHandler(
            _opportunityRepository,
            _pipelineRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var paddedCommand = new ReopenOpportunityCommand(
            OpportunityId: $"enc_{oppId}",
            Reason: "a    ",
            ExpectedRowVersion: Convert.ToBase64String(closedOpp.RowVersion),
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(paddedCommand, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_VALIDATION_FAILED");
        closedOpp.Status.Should().Be(OpportunityStatus.Lost);
    }

    [Fact]
    public async Task UpdateOpportunity_InProposalStage_WhenClearingAccountId_ShouldReturnContactRequiredError()
    {
        var oppId = Guid.NewGuid();
        var canonicalContactId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var proposalStage = _stages[3];

        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Proposal Deal With Linked Account",
            PipelineId = _defaultPipeline.Id,
            StageId = proposalStage.Id,
            StageKey = proposalStage.StageKey,
            StageLabelEnSnapshot = proposalStage.LabelEn,
            Status = OpportunityStatus.Open,
            CanonicalContactId = canonicalContactId,
            AccountId = accountId,
            EstimatedAmount = 120000m,
            CurrencyCode = "SAR",
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);

        var handler = new UpdateOpportunityCommandHandler(
            _opportunityRepository,
            _pipelineRepository,
            _accountContactRefRepository,
            _correlationRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var clearAccountCmd = new UpdateOpportunityCommand(
            OpportunityId: $"enc_{oppId}",
            Title: "Proposal Deal With Linked Account",
            EstimatedAmount: 120000m,
            CurrencyCode: "SAR",
            TargetCloseDate: DateTime.UtcNow.AddDays(30),
            DealKind: DealKind.NewBusiness,
            AccountId: "",
            CanonicalContactId: null,
            ExpectedRowVersion: Convert.ToBase64String(opp.RowVersion),
            IdempotencyKey: Guid.NewGuid().ToString()
        );

        var result = await handler.Handle(clearAccountCmd, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_OPPORTUNITY_CONTACT_REQUIRED");
        opp.AccountId.Should().Be(accountId);
    }

    [Fact]
    public async Task UpdateOpportunity_AfterExitingStageWithRequiredExitFields_WhenClearingAmountCloseDateOrContact_ShouldRejectBypass()
    {
        var oppId = Guid.NewGuid();
        var canonicalContactId = Guid.NewGuid();
        var closeDate = DateTime.UtcNow.AddDays(45);
        _stages[0].RequiredExitFieldsJson = "[\"estimatedAmount\",\"targetCloseDate\",\"canonicalContactId\"]";
        var qualStage = _stages[1];

        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Progressed Qualification Deal",
            PipelineId = _defaultPipeline.Id,
            StageId = qualStage.Id,
            StageKey = qualStage.StageKey,
            StageLabelEnSnapshot = qualStage.LabelEn,
            Status = OpportunityStatus.Open,
            CanonicalContactId = canonicalContactId,
            EstimatedAmount = 95000m,
            TargetCloseDate = closeDate,
            CurrencyCode = "SAR",
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);

        var handler = new UpdateOpportunityCommandHandler(
            _opportunityRepository,
            _pipelineRepository,
            _accountContactRefRepository,
            _correlationRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        // 1. Clearing CanonicalContactId on Stage 2 when Stage 1 required canonicalContactId exit gate
        var clearContactCmd = new UpdateOpportunityCommand(
            OpportunityId: $"enc_{oppId}",
            Title: "Progressed Qualification Deal",
            EstimatedAmount: 95000m,
            CurrencyCode: "SAR",
            TargetCloseDate: closeDate,
            DealKind: DealKind.NewBusiness,
            AccountId: null,
            CanonicalContactId: "",
            ExpectedRowVersion: Convert.ToBase64String(opp.RowVersion),
            IdempotencyKey: Guid.NewGuid().ToString()
        );
        var resContact = await handler.Handle(clearContactCmd, CancellationToken.None);
        resContact.IsSuccess.Should().BeFalse();
        resContact.Error.Code.Should().Be("CRM_OPPORTUNITY_CONTACT_REQUIRED");

        // 2. Zeroing EstimatedAmount on Stage 2 when Stage 1 required estimatedAmount exit gate
        var zeroAmountCmd = new UpdateOpportunityCommand(
            OpportunityId: $"enc_{oppId}",
            Title: "Progressed Qualification Deal",
            EstimatedAmount: 0m,
            CurrencyCode: "SAR",
            TargetCloseDate: closeDate,
            DealKind: DealKind.NewBusiness,
            AccountId: null,
            CanonicalContactId: null,
            ExpectedRowVersion: Convert.ToBase64String(opp.RowVersion),
            IdempotencyKey: Guid.NewGuid().ToString()
        );
        var resAmount = await handler.Handle(zeroAmountCmd, CancellationToken.None);
        resAmount.IsSuccess.Should().BeFalse();
        resAmount.Error.Code.Should().Be("CRM_STAGE_EXIT_FIELD_REQUIRED");

        // 3. Clearing TargetCloseDate on Stage 2 when Stage 1 required targetCloseDate exit gate
        var clearDateCmd = new UpdateOpportunityCommand(
            OpportunityId: $"enc_{oppId}",
            Title: "Progressed Qualification Deal",
            EstimatedAmount: 95000m,
            CurrencyCode: "SAR",
            TargetCloseDate: null,
            DealKind: DealKind.NewBusiness,
            AccountId: null,
            CanonicalContactId: null,
            ExpectedRowVersion: Convert.ToBase64String(opp.RowVersion),
            IdempotencyKey: Guid.NewGuid().ToString()
        );
        var resDate = await handler.Handle(clearDateCmd, CancellationToken.None);
        resDate.IsSuccess.Should().BeFalse();
        resDate.Error.Code.Should().Be("CRM_STAGE_EXIT_FIELD_REQUIRED");
    }
}
