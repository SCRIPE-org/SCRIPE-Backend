using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Commands.Leads;
using CRM.Application.Common;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests.Leads;

/// <summary>
/// Regression suite verifying <see cref="CrmLead.StageKey"/>, stage label snapshots,
/// and pipeline stage metadata stay synchronized across every lead lifecycle mutation.
/// </summary>
public sealed class CrmLeadStageSynchronizationTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly ICurrentUser _currentUser;
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICrmAccountContactRefRepository _accountContactRefRepository;
    private readonly ICrmPersonContactRefRepository _personContactRefRepository;
    private readonly ICrmContactOperationCorrelationRepository _correlationRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmIdempotencyStore _idempotencyStore;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;

    public CrmLeadStageSynchronizationTests()
    {
        _currentUser = Substitute.For<ICurrentUser>();
        _currentUser.Id.Returns(_userId);
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);

        _leadRepository = Substitute.For<ICrmLeadRepository>();
        _opportunityRepository = Substitute.For<ICrmOpportunityRepository>();
        _pipelineRepository = Substitute.For<ICrmPipelineRepository>();
        _accountContactRefRepository = Substitute.For<ICrmAccountContactRefRepository>();
        _personContactRefRepository = Substitute.For<ICrmPersonContactRefRepository>();
        _correlationRepository = Substitute.For<ICrmContactOperationCorrelationRepository>();
        _unitOfWork = Substitute.For<ICRMUnitOfWork>();
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
        _idempotencyStore = Substitute.For<ICrmIdempotencyStore>();

        _visibilityPolicy = Substitute.For<ICrmRecordVisibilityPolicy>();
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
                {
                    return null;
                }
                if (raw.StartsWith("enc_") && Guid.TryParse(raw[4..], out var g))
                {
                    return g;
                }
                return Guid.TryParse(raw, out var plain) ? plain : null;
            });

        _restrictedFieldsResolver = Substitute.For<IRestrictedFieldsResolver>();
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());
    }

    [Fact]
    public void DomainBehaviorTransitions_KeepStageKeyAndSnapshotsSynchronized()
    {
        var initialStageId = Guid.NewGuid();
        var lead = CreateLead(LeadStatus.New, stageKey: "lead.new", stageId: initialStageId);

        lead.MarkWorking();
        lead.Status.Should().Be(LeadStatus.Working);
        lead.StageKey.Should().Be("lead.working");
        lead.StageLabelEnSnapshot.Should().Be("Working (In Progress)");
        lead.StageLabelArSnapshot.Should().Be("قيد المتابعة");
        lead.StageId.Should().BeNull();
        lead.EnteredStageAtUtc.Should().NotBeNull();

        lead.Qualify(_userId, "Budget approved");
        lead.Status.Should().Be(LeadStatus.Qualified);
        lead.StageKey.Should().Be("lead.qualified");
        lead.StageLabelEnSnapshot.Should().Be("Qualified");
        lead.StageLabelArSnapshot.Should().Be("مؤهل");

        var opportunityId = Guid.NewGuid();
        lead.Convert(opportunityId);
        lead.Status.Should().Be(LeadStatus.Converted);
        lead.StageKey.Should().Be("lead.converted");
        lead.StageLabelEnSnapshot.Should().Be("Converted to Deal");
        lead.StageLabelArSnapshot.Should().Be("تم التحويل");

        lead.RevertConversion(LeadStatus.Working, _userId, "Reopened");
        lead.Status.Should().Be(LeadStatus.Working);
        lead.StageKey.Should().Be("lead.working");
        lead.StageLabelArSnapshot.Should().Be("قيد المتابعة");

        lead.Disqualify("No fit", "no_fit");
        lead.Status.Should().Be(LeadStatus.Disqualified);
        lead.StageKey.Should().Be("lead.disqualified");
        lead.StageLabelEnSnapshot.Should().Be("Disqualified");
        lead.StageLabelArSnapshot.Should().Be("مستبعد");
    }

    [Fact]
    public void DomainTransitionStage_ToNewOrQualified_UpdatesStageKeyAndSnapshots()
    {
        var lead = CreateLead(
            LeadStatus.Working,
            stageKey: "lead.working",
            stageId: Guid.NewGuid()
        );

        lead.TransitionStage(LeadStatus.Qualified);
        lead.Status.Should().Be(LeadStatus.Qualified);
        lead.StageKey.Should().Be("lead.qualified");
        lead.StageLabelEnSnapshot.Should().Be("Qualified");
        lead.StageLabelArSnapshot.Should().Be("مؤهل");
        lead.StageId.Should().BeNull();

        lead.TransitionStage(LeadStatus.New);
        lead.Status.Should().Be(LeadStatus.New);
        lead.StageKey.Should().Be("lead.new");
        lead.StageLabelEnSnapshot.Should().Be("New Intake");
        lead.StageLabelArSnapshot.Should().Be("جديد");
    }

    [Fact]
    public async Task QualifyLeadCommandHandler_QualifyAndDisqualify_SynchronizeStageKeyAndPipelineMetadata()
    {
        var leadPipeline = BuildLeadPipeline();
        var qualifiedStage = leadPipeline.Stages.Single(s => s.StageKey == "lead.qualified");
        var disqualifiedStage = leadPipeline.Stages.Single(s => s.StageKey == "lead.disqualified");

        var lead = CreateLead(
            LeadStatus.New,
            stageKey: "lead.new",
            pipelineId: leadPipeline.Id,
            stageId: leadPipeline.Stages.Single(s => s.StageKey == "lead.new").Id
        );

        _leadRepository
            .GetByIdWithTrackingAsync(lead.Id, Arg.Any<CancellationToken>())
            .Returns(lead);
        _pipelineRepository
            .GetByIdWithStagesAsync(leadPipeline.Id, Arg.Any<CancellationToken>())
            .Returns(leadPipeline);
        _pipelineRepository
            .GetActivePipelineAsync("lead", Arg.Any<CancellationToken>())
            .Returns(leadPipeline);

        var handler = new QualifyLeadCommandHandler(
            _leadRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver,
            _opportunityRepository,
            _pipelineRepository
        );

        var qualifyCmd = new QualifyLeadCommand(
            LeadId: $"enc_{lead.Id:N}",
            Decision: QualificationDecision.Qualified,
            QualificationNotes: "Executive sponsor confirmed",
            ExpectedRowVersion: Convert.ToBase64String(lead.RowVersion!),
            IdempotencyKey: "qualify-sync-test-0001"
        );

        var qualifyResult = await handler.Handle(qualifyCmd, CancellationToken.None);
        qualifyResult.IsSuccess.Should().BeTrue();
        lead.Status.Should().Be(LeadStatus.Qualified);
        lead.StageKey.Should().Be("lead.qualified");
        lead.StageId.Should().Be(qualifiedStage.Id);
        lead.PipelineId.Should().Be(leadPipeline.Id);
        qualifyResult.Value.StageKey.Should().Be("lead.qualified");

        var disqualifyCmd = new QualifyLeadCommand(
            LeadId: $"enc_{lead.Id:N}",
            Decision: QualificationDecision.Disqualified,
            DisqualificationReasonCode: "budget_frozen",
            DisqualificationReason: "Budget frozen for FY",
            ExpectedRowVersion: Convert.ToBase64String(lead.RowVersion!),
            IdempotencyKey: "disqualify-sync-test-0002"
        );

        var disqualifyResult = await handler.Handle(disqualifyCmd, CancellationToken.None);
        disqualifyResult.IsSuccess.Should().BeTrue();
        lead.Status.Should().Be(LeadStatus.Disqualified);
        lead.StageKey.Should().Be("lead.disqualified");
        lead.StageId.Should().Be(disqualifiedStage.Id);
        disqualifyResult.Value.StageKey.Should().Be("lead.disqualified");
    }

    [Fact]
    public async Task QualifyLeadCommandHandler_WhenDealPipelineReturnedForGetById_StillSyncsCanonicalLeadStageKeyWithoutPollutingPipelineId()
    {
        var lead = CreateLead(LeadStatus.New, stageKey: "lead.new");
        var dealPipeline = BuildDealPipeline();

        _leadRepository
            .GetByIdWithTrackingAsync(lead.Id, Arg.Any<CancellationToken>())
            .Returns(lead);
        _pipelineRepository
            .GetByIdWithStagesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(dealPipeline);
        _pipelineRepository
            .GetActivePipelineAsync("lead", Arg.Any<CancellationToken>())
            .Returns((CrmPipeline?)null);

        var handler = new QualifyLeadCommandHandler(
            _leadRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver,
            _opportunityRepository,
            _pipelineRepository
        );

        var result = await handler.Handle(
            new QualifyLeadCommand(
                LeadId: $"enc_{lead.Id:N}",
                Decision: QualificationDecision.Qualified,
                ExpectedRowVersion: Convert.ToBase64String(lead.RowVersion!),
                IdempotencyKey: "qualify-canonical-only-001"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        lead.Status.Should().Be(LeadStatus.Qualified);
        lead.StageKey.Should().Be("lead.qualified");
        lead.PipelineId.Should().BeNull();
        result.Value.StageKey.Should().Be("lead.qualified");
    }

    [Fact]
    public async Task UpdateLeadCommandHandler_TargetStatusTransition_SynchronizesStageKey()
    {
        var lead = CreateLead(LeadStatus.New, stageKey: "lead.new");
        _leadRepository
            .GetByIdWithTrackingAsync(lead.Id, Arg.Any<CancellationToken>())
            .Returns(lead);

        var handler = new UpdateLeadCommandHandler(
            _leadRepository,
            _unitOfWork,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver,
            _idempotencyStore,
            _opportunityRepository,
            _pipelineRepository
        );

        var result = await handler.Handle(
            new UpdateLeadCommand(
                LeadId: $"enc_{lead.Id:N}",
                TargetStatus: LeadStatus.Qualified,
                ExpectedRowVersion: Convert.ToBase64String(lead.RowVersion!),
                IdempotencyKey: "update-stage-sync-0001"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        lead.Status.Should().Be(LeadStatus.Qualified);
        lead.StageKey.Should().Be("lead.qualified");
        result.Value.StageKey.Should().Be("lead.qualified");
    }

    [Fact]
    public async Task ConvertLeadToOpportunityCommandHandler_SynchronizesLeadStageKeyToConverted()
    {
        var leadPipeline = BuildLeadPipeline();
        var convertedStage = leadPipeline.Stages.Single(s => s.StageKey == "lead.converted");
        var dealPipeline = BuildDealPipeline();

        var lead = CreateLead(
            LeadStatus.New,
            stageKey: "lead.new",
            pipelineId: leadPipeline.Id,
            stageId: leadPipeline.Stages.Single(s => s.StageKey == "lead.new").Id
        );
        lead.VerifiedContactId = Guid.NewGuid();

        _leadRepository
            .GetByIdWithTrackingAsync(lead.Id, Arg.Any<CancellationToken>())
            .Returns(lead);
        _pipelineRepository
            .GetByIdWithStagesAsync(leadPipeline.Id, Arg.Any<CancellationToken>())
            .Returns(leadPipeline);
        _pipelineRepository
            .GetActivePipelineAsync("lead", Arg.Any<CancellationToken>())
            .Returns(leadPipeline);
        _pipelineRepository
            .EnsureDefaultPipelineAsync(Arg.Any<CancellationToken>())
            .Returns(dealPipeline);

        var handler = new ConvertLeadToOpportunityCommandHandler(
            _leadRepository,
            _opportunityRepository,
            _pipelineRepository,
            _accountContactRefRepository,
            _personContactRefRepository,
            _correlationRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var result = await handler.Handle(
            new ConvertLeadToOpportunityCommand(
                LeadId: $"enc_{lead.Id:N}",
                OpportunityTitle: "Enterprise Annual License",
                EstimatedAmount: 150000m,
                CurrencyCode: "SAR",
                ExpectedRowVersion: Convert.ToBase64String(lead.RowVersion!),
                IdempotencyKey: "convert-stage-sync-0001"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        lead.Status.Should().Be(LeadStatus.Converted);
        lead.StageKey.Should().Be("lead.converted");
        lead.StageId.Should().Be(convertedStage.Id);
        lead.PipelineId.Should().Be(leadPipeline.Id);
        result.Value.Lead.StageKey.Should().Be("lead.converted");
    }

    private CrmLead CreateLead(
        LeadStatus status,
        string? stageKey = null,
        Guid? pipelineId = null,
        Guid? stageId = null
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Club Partnership Inquiry",
            FirstName = "Omar",
            LastName = "Hassan",
            CompanyName = "Al-Nile Sports Club",
            Status = status,
            StageKey = stageKey,
            PipelineId = pipelineId,
            StageId = stageId,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

    private CrmPipeline BuildLeadPipeline()
    {
        var pipelineId = Guid.NewGuid();
        return new CrmPipeline
        {
            Id = pipelineId,
            TenantId = _tenantId,
            Key = "lead.default",
            NameEn = "Default Lead Pipeline",
            EntityType = "lead",
            IsDefault = true,
            Stages = new List<CrmPipelineStage>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = "lead.new",
                    SortOrder = 1,
                    LabelEn = "New Intake",
                    LabelAr = "جديد",
                    StatusCategory = "todo",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = "lead.working",
                    SortOrder = 2,
                    LabelEn = "Working (In Progress)",
                    LabelAr = "قيد المتابعة",
                    StatusCategory = "in_progress",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = "lead.qualified",
                    SortOrder = 3,
                    LabelEn = "Qualified",
                    LabelAr = "مؤهل",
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
                    LabelAr = "تم التحويل",
                    StatusCategory = "done",
                    TriggerDealConversion = true,
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PipelineId = pipelineId,
                    StageKey = "lead.disqualified",
                    SortOrder = 5,
                    LabelEn = "Disqualified",
                    LabelAr = "مستبعد",
                    StatusCategory = "lost",
                },
            },
        };
    }

    private CrmPipeline BuildDealPipeline()
    {
        var pipelineId = Guid.NewGuid();
        return new CrmPipeline
        {
            Id = pipelineId,
            TenantId = _tenantId,
            Key = "default",
            NameEn = "Standard Deal Pipeline",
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
                    LabelAr = "الاستكشاف",
                    StatusCategory = "todo",
                },
            },
        };
    }
}
