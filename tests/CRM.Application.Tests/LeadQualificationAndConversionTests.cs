using System.Linq.Expressions;
using System.Text.Json;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Leads.Commands;
using CRM.Application.Leads.DTOs;
using CRM.Application.Opportunities.Commands;
using CRM.Application.Opportunities.DTOs;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests;

/// <summary>
/// Unit tests for SCRIPE-732 & SCRIPE-734:
/// Lead Qualification, Party Linking via PartyKernel facade, and Conversion to Opportunity with PD-1 party gate.
/// </summary>
public class LeadQualificationAndConversionTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly ICurrentUser _currentUser;
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmIdempotencyStore _idempotencyStore;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly ICrmPartyReadService _partyReadService;
    private readonly ICrmPartyWriteFacade _partyWriteFacade;

    public LeadQualificationAndConversionTests()
    {
        _currentUser = Substitute.For<ICurrentUser>();
        _currentUser.Id.Returns(_userId);
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.IsAuthenticated.Returns(true);

        _leadRepository = Substitute.For<ICrmLeadRepository>();
        _opportunityRepository = Substitute.For<ICrmOpportunityRepository>();
        _pipelineRepository = Substitute.For<ICrmPipelineRepository>();
        _unitOfWork = Substitute.For<ICRMUnitOfWork>();
        _idempotencyStore = Substitute.For<ICrmIdempotencyStore>();

        _visibilityPolicy = Substitute.For<ICrmRecordVisibilityPolicy>();
        _visibilityPolicy.ResolveActiveGrantsAsync(
            Arg.Any<Guid>(),
            Arg.Any<Guid>(),
            Arg.Any<DateTime>(),
            Arg.Any<CrmGrantEntityType?>(),
            Arg.Any<CancellationToken>()
        ).Returns(CrmActiveGrants.Empty);

        _visibilityPolicy.CanViewRecordAsync(
            Arg.Any<CrmLead>(),
            Arg.Any<Guid>(),
            Arg.Any<Guid>(),
            Arg.Any<IReadOnlyCollection<Guid>>(),
            Arg.Any<DateTime>(),
            Arg.Any<CrmGrantEntityType?>(),
            Arg.Any<CancellationToken>()
        ).Returns(true);

        _visibilityPolicy.CanViewRecordAsync(
            Arg.Any<CrmOpportunity>(),
            Arg.Any<Guid>(),
            Arg.Any<Guid>(),
            Arg.Any<IReadOnlyCollection<Guid>>(),
            Arg.Any<DateTime>(),
            Arg.Any<CrmGrantEntityType?>(),
            Arg.Any<CancellationToken>()
        ).Returns(true);

        _idEncryption = Substitute.For<IIdEncryptionService>();
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => "enc_" + ci.Arg<Guid>().ToString("N"));
        _idEncryption.TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var input = ci.Arg<string>();
                if (string.IsNullOrWhiteSpace(input)) return (Guid?)null;
                if (input.StartsWith("enc_") && Guid.TryParse(input.Substring(4), out var parsed))
                    return parsed;
                if (Guid.TryParse(input, out var directGuid))
                    return directGuid;
                return (Guid?)null;
            });

        _restrictedFieldsResolver = Substitute.For<IRestrictedFieldsResolver>();
        _restrictedFieldsResolver.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());

        _partyReadService = Substitute.For<ICrmPartyReadService>();
        _partyWriteFacade = Substitute.For<ICrmPartyWriteFacade>();

        // Default pipeline mock with 5 canonical stages
        var defaultPipeline = CreateMockPipeline();
        _pipelineRepository.EnsureDefaultPipelineAsync(Arg.Any<CancellationToken>())
            .Returns(defaultPipeline);
        _pipelineRepository.GetByIdAsync(defaultPipeline.Id, Arg.Any<CancellationToken>())
            .Returns(defaultPipeline);
        _pipelineRepository.GetByIdWithStagesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(defaultPipeline);
    }

    private CrmPipeline CreateMockPipeline()
    {
        var pipelineId = Guid.NewGuid();
        return new CrmPipeline
        {
            Id = pipelineId,
            TenantId = _tenantId,
            Key = "default",
            NameEn = "Commercial Sales Pipeline",
            NameAr = "مسار المبيعات التجارية",
            Stages = new List<CrmPipelineStage>
            {
                new() { Id = Guid.NewGuid(), PipelineId = pipelineId, StageKey = "default.discovery", LabelEn = "Discovery", LabelAr = "استكشاف", SortOrder = 10, ProbabilityPercent = 10 },
                new() { Id = Guid.NewGuid(), PipelineId = pipelineId, StageKey = "default.qualification", LabelEn = "Qualification", LabelAr = "تأهيل", SortOrder = 20, ProbabilityPercent = 25 },
                new() { Id = Guid.NewGuid(), PipelineId = pipelineId, StageKey = "default.solution_fit", LabelEn = "Solution Fit", LabelAr = "ملاءمة الحل", SortOrder = 30, ProbabilityPercent = 50 },
                new() { Id = Guid.NewGuid(), PipelineId = pipelineId, StageKey = "default.proposal", LabelEn = "Proposal", LabelAr = "عرض", SortOrder = 40, ProbabilityPercent = 75 },
                new() { Id = Guid.NewGuid(), PipelineId = pipelineId, StageKey = "default.negotiation", LabelEn = "Negotiation", LabelAr = "تفاوض", SortOrder = 50, ProbabilityPercent = 90 }
            }
        };
    }

    #region 1. Lead Qualification Tests (SCRIPE-734)

    [Fact]
    public async Task QualifyLead_WithQualifiedDecision_ShouldSetLeadToQualified()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Elite Academy Partnership",
            Status = LeadStatus.Working,
            RowVersion = Guid.NewGuid().ToByteArray()
        };

        _leadRepository.GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);

        var handler = new QualifyLeadCommandHandler(
            _leadRepository, _unitOfWork, _idempotencyStore, _currentUser,
            _visibilityPolicy, _idEncryption, _restrictedFieldsResolver);

        var command = new QualifyLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            Decision: QualificationDecision.Qualified,
            DisqualificationReasonCode: null,
            DisqualificationReason: null,
            QualificationNotes: "Meets all BANT qualification criteria",
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_qualify_1");

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Status.Should().Be(LeadStatus.Qualified);
        result.Value.StatusName.Should().Be("Qualified");
        result.Value.QualificationDecision.Should().Be(QualificationDecision.Qualified);

        lead.Status.Should().Be(LeadStatus.Qualified);
        lead.QualificationDecision.Should().Be(QualificationDecision.Qualified);
        lead.QualifiedByUserId.Should().Be(_userId);
        lead.QualificationNotes.Should().Be("Meets all BANT qualification criteria");

        _idempotencyStore.Received(1).AddReceipt(Arg.Is<CrmIdempotencyReceipt>(r =>
            r.OperationKey == "crm.leads.qualify" && r.TargetEntityId == leadId));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task QualifyLead_WithDisqualifiedDecision_ShouldSetLeadToDisqualifiedWithReason()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Underfunded Club Request",
            Status = LeadStatus.New,
            RowVersion = Guid.NewGuid().ToByteArray()
        };

        _leadRepository.GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);

        var handler = new QualifyLeadCommandHandler(
            _leadRepository, _unitOfWork, _idempotencyStore, _currentUser,
            _visibilityPolicy, _idEncryption, _restrictedFieldsResolver);

        var command = new QualifyLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            Decision: QualificationDecision.Disqualified,
            DisqualificationReasonCode: "NO_BUDGET",
            DisqualificationReason: "Budget does not meet minimum annual platform threshold",
            QualificationNotes: "Follow up next fiscal year",
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_qualify_2");

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(LeadStatus.Disqualified);
        result.Value.StatusName.Should().Be("Disqualified");
        result.Value.QualificationDecision.Should().Be(QualificationDecision.Disqualified);

        lead.Status.Should().Be(LeadStatus.Disqualified);
        lead.QualificationDecision.Should().Be(QualificationDecision.Disqualified);
        lead.DisqualificationReasonCode.Should().Be("NO_BUDGET");
        lead.DisqualificationReason.Should().Be("Budget does not meet minimum annual platform threshold");
        lead.QualificationNotes.Should().Be("Follow up next fiscal year");

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task QualifyLead_WithDisqualifiedDecisionWithoutReasonCode_ShouldReturnValidationError()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Lead without reason code",
            Status = LeadStatus.New,
            RowVersion = Guid.NewGuid().ToByteArray()
        };

        _leadRepository.GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);

        var handler = new QualifyLeadCommandHandler(
            _leadRepository, _unitOfWork, _idempotencyStore, _currentUser,
            _visibilityPolicy, _idEncryption, _restrictedFieldsResolver);

        var command = new QualifyLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            Decision: QualificationDecision.Disqualified,
            DisqualificationReasonCode: null, // missing reason code!
            DisqualificationReason: null,
            QualificationNotes: null,
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_qualify_3");

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_VALIDATION_FAILED");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task QualifyLead_WhenLeadAlreadyTerminal_ShouldReturnConflict()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Already Converted Lead",
            Status = LeadStatus.Converted,
            ConvertedOpportunityId = Guid.NewGuid(),
            RowVersion = Guid.NewGuid().ToByteArray()
        };

        _leadRepository.GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);

        var handler = new QualifyLeadCommandHandler(
            _leadRepository, _unitOfWork, _idempotencyStore, _currentUser,
            _visibilityPolicy, _idEncryption, _restrictedFieldsResolver);

        var command = new QualifyLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            Decision: QualificationDecision.Qualified,
            DisqualificationReasonCode: null,
            DisqualificationReason: null,
            QualificationNotes: null,
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_qualify_4");

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_LEAD_ALREADY_TERMINAL");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task QualifyLead_OnIdempotencyReplayWithMatchingPayload_ShouldReturnCachedResult()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Replayed Lead",
            Status = LeadStatus.Qualified,
            RowVersion = Guid.NewGuid().ToByteArray()
        };

        var command = new QualifyLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            Decision: QualificationDecision.Qualified,
            DisqualificationReasonCode: null,
            DisqualificationReason: null,
            QualificationNotes: "Replay test notes",
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_qualify_replay");

        var canonical = new
        {
            command.LeadId,
            Decision = command.Decision.ToString(),
            DisqualificationReasonCode = (string?)null,
            DisqualificationReason = (string?)null,
            QualificationNotes = command.QualificationNotes?.Trim()
        };
        var json = JsonSerializer.Serialize(canonical);
        var payloadHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(json))).ToLowerInvariant();

        var existingReceipt = new CrmIdempotencyReceipt
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            OperationKey = "crm.leads.qualify",
            IdempotencyKeyHash = "hash",
            PayloadHash = payloadHash,
            TargetEntityId = leadId,
            StatusCode = 200,
            ResponsePayloadJson = string.Empty,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(30)
        };

        _idempotencyStore.GetReceiptAsync(_tenantId, "crm.leads.qualify", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(existingReceipt);
        _leadRepository.GetByIdAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);

        var handler = new QualifyLeadCommandHandler(
            _leadRepository, _unitOfWork, _idempotencyStore, _currentUser,
            _visibilityPolicy, _idEncryption, _restrictedFieldsResolver);

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.IsReplay.Should().BeTrue();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _idempotencyStore.Received(1).UpdateReplayAsync(existingReceipt.Id, Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    #endregion

    #region 2. Party Linking Tests (SCRIPE-732 & SCRIPE-734)

    [Fact]
    public async Task LinkPartyToLead_WithExistingOrganizationAndPerson_ShouldLinkDirectly()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var orgPartyId = Guid.NewGuid();
        var personPartyId = Guid.NewGuid();

        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Direct Party Link Lead",
            Status = LeadStatus.Qualified,
            RowVersion = Guid.NewGuid().ToByteArray()
        };

        _leadRepository.GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);
        _partyReadService.GetPartySummaryAsync(orgPartyId, Arg.Any<CancellationToken>())
            .Returns(new CrmPartyMaskedSummaryDto(orgPartyId, "Al-Hilal FC", "منظمة الهلال", "Organization", true));
        _partyReadService.GetPartySummaryAsync(personPartyId, Arg.Any<CancellationToken>())
            .Returns(new CrmPartyMaskedSummaryDto(personPartyId, "Fahad Al-Mubarak", null, "Person", true));

        var handler = new LinkPartyToLeadCommandHandler(
            _leadRepository, _unitOfWork, _idempotencyStore, _currentUser,
            _visibilityPolicy, _idEncryption, _restrictedFieldsResolver,
            _partyReadService, _partyWriteFacade);

        var command = new LinkPartyToLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OrganizationPartyId: "enc_" + orgPartyId.ToString("N"),
            PersonPartyId: "enc_" + personPartyId.ToString("N"),
            AccountId: null,
            CreateMissingParties: false,
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_link_1");

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        lead.OrganizationPartyId.Should().Be(orgPartyId);
        lead.PersonPartyId.Should().Be(personPartyId);
        lead.VerifiedPartyId.Should().Be(orgPartyId); // Organization preferred when both present

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _partyWriteFacade.DidNotReceive().EnsureOrganizationPartyAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LinkPartyToLead_WithCreateMissingParties_ShouldCallWriteFacadeAndLink()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var generatedOrgId = Guid.NewGuid();
        var generatedPersonId = Guid.NewGuid();

        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Auto Create Parties Lead",
            CompanyName = "Riyadh Tennis Club",
            SubmissionCompanyName = "Riyadh Tennis Club",
            ContactName = "Tariq Mansoor",
            SubmissionContactName = "Tariq Mansoor",
            Email = "tariq@rtc.example",
            Phone = "+966555123456",
            Status = LeadStatus.Working,
            RowVersion = Guid.NewGuid().ToByteArray()
        };

        _leadRepository.GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);
        _partyWriteFacade.EnsureOrganizationPartyAsync("Riyadh Tennis Club", null, Arg.Any<CancellationToken>())
            .Returns(generatedOrgId);
        _partyWriteFacade.EnsurePersonPartyAsync("Tariq Mansoor", null, Arg.Any<CancellationToken>())
            .Returns(generatedPersonId);

        var handler = new LinkPartyToLeadCommandHandler(
            _leadRepository, _unitOfWork, _idempotencyStore, _currentUser,
            _visibilityPolicy, _idEncryption, _restrictedFieldsResolver,
            _partyReadService, _partyWriteFacade);

        var command = new LinkPartyToLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OrganizationPartyId: null,
            PersonPartyId: null,
            AccountId: null,
            CreateMissingParties: true, // CreateMissingParties = true
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_link_auto");

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        lead.OrganizationPartyId.Should().Be(generatedOrgId);
        lead.PersonPartyId.Should().Be(generatedPersonId);

        // Verify write facade interactions
        await _partyWriteFacade.Received(1).EnsureOrganizationPartyAsync("Riyadh Tennis Club", null, Arg.Any<CancellationToken>());
        await _partyWriteFacade.Received(1).EnsurePersonPartyAsync("Tariq Mansoor", null, Arg.Any<CancellationToken>());
        await _partyWriteFacade.Received(1).EnsureContactPointAsync(generatedOrgId, "Email", "tariq@rtc.example", true, Arg.Any<CancellationToken>());
        await _partyWriteFacade.Received(1).EnsureContactPointAsync(generatedOrgId, "Phone", "+966555123456", false, Arg.Any<CancellationToken>());
        await _partyWriteFacade.Received(1).EnsureRelationshipAsync(generatedPersonId, generatedOrgId, "PrimaryContact", Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LinkPartyToLead_WhenPartyDoesNotExistInTenant_ShouldReturnValidationError()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var missingOrgId = Guid.NewGuid();

        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Missing Party Lead",
            Status = LeadStatus.Working,
            RowVersion = Guid.NewGuid().ToByteArray()
        };

        _leadRepository.GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);
        _partyReadService.GetPartySummaryAsync(missingOrgId, Arg.Any<CancellationToken>())
            .Returns((CrmPartyMaskedSummaryDto?)null); // Not found!

        var handler = new LinkPartyToLeadCommandHandler(
            _leadRepository, _unitOfWork, _idempotencyStore, _currentUser,
            _visibilityPolicy, _idEncryption, _restrictedFieldsResolver,
            _partyReadService, _partyWriteFacade);

        var command = new LinkPartyToLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OrganizationPartyId: "enc_" + missingOrgId.ToString("N"),
            PersonPartyId: null,
            AccountId: null,
            CreateMissingParties: false,
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_link_missing");

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_VALIDATION_FAILED");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    #endregion

    #region 3. Conversion to Opportunity Tests (SCRIPE-734)

    [Fact]
    public async Task ConvertLeadToOpportunity_ShouldCreateOpportunityAndMarkLeadConverted()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var orgPartyId = Guid.NewGuid();

        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Major Stadium Lighting Deal",
            Status = LeadStatus.Qualified,
            OrganizationPartyId = orgPartyId,
            VerifiedPartyId = orgPartyId,
            EstimatedValue = 500000m,
            Currency = "SAR",
            RowVersion = Guid.NewGuid().ToByteArray()
        };

        _leadRepository.GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);

        var handler = new ConvertLeadToOpportunityCommandHandler(
            _leadRepository, _opportunityRepository, _pipelineRepository,
            _unitOfWork, _idempotencyStore, _currentUser, _visibilityPolicy,
            _idEncryption, _restrictedFieldsResolver);

        var targetCloseDate = DateTime.UtcNow.AddMonths(3);
        var command = new ConvertLeadToOpportunityCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OpportunityTitle: "Stadium Lighting Modernization",
            EstimatedAmount: 450000m,
            CurrencyCode: "SAR",
            TargetStageKey: "default.qualification",
            TargetCloseDate: targetCloseDate,
            DealKind: DealKind.NewBusiness,
            DirectCreateRationale: "Enterprise deal converted from qualified lead",
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_convert_1");

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Lead.Status.Should().Be(LeadStatus.Converted);
        result.Value.Lead.StatusName.Should().Be("Converted");
        result.Value.Lead.ConvertedOpportunityId.Should().NotBeNull();
        result.Value.Opportunity.Should().NotBeNull();
        result.Value.Opportunity.Title.Should().Be("Stadium Lighting Modernization");
        result.Value.Opportunity.EstimatedAmount.Should().Be(450000m);
        result.Value.Opportunity.CurrencyCode.Should().Be("SAR");
        result.Value.Opportunity.StageKey.Should().Be("default.qualification");
        result.Value.Opportunity.Status.Should().Be(OpportunityStatus.Open);
        result.Value.Opportunity.StatusName.Should().Be("Open");

        lead.Status.Should().Be(LeadStatus.Converted);
        lead.ConvertedOpportunityId.Should().NotBeNull();

        await _opportunityRepository.Received(1).AddAsync(
            Arg.Is<CrmOpportunity>(o =>
                o.Title == "Stadium Lighting Modernization" &&
                o.EstimatedAmount == 450000m &&
                o.PartyId == orgPartyId &&
                o.LeadId == leadId &&
                o.Status == OpportunityStatus.Open),
            Arg.Any<CancellationToken>());

        _opportunityRepository.Received(1).AddStageHistory(
            Arg.Is<CrmOpportunityStageHistory>(h =>
                h.ToStageKey == "default.qualification" &&
                h.TransitionKind == OpportunityStageTransitionKind.Created &&
                h.ActorUserId == _userId));

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConvertLeadToOpportunity_WhenLeadAlreadyConverted_ShouldReturnConflict()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Already Converted Lead",
            Status = LeadStatus.Converted,
            ConvertedOpportunityId = Guid.NewGuid(),
            RowVersion = Guid.NewGuid().ToByteArray()
        };

        _leadRepository.GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);

        var handler = new ConvertLeadToOpportunityCommandHandler(
            _leadRepository, _opportunityRepository, _pipelineRepository,
            _unitOfWork, _idempotencyStore, _currentUser, _visibilityPolicy,
            _idEncryption, _restrictedFieldsResolver);

        var command = new ConvertLeadToOpportunityCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OpportunityTitle: "Duplicate Opportunity",
            EstimatedAmount: 10000m,
            CurrencyCode: "SAR",
            TargetStageKey: "default.discovery",
            TargetCloseDate: null,
            DealKind: DealKind.NewBusiness,
            DirectCreateRationale: null,
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_convert_dup");

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_LEAD_ALREADY_TERMINAL");
        await _opportunityRepository.DidNotReceive().AddAsync(Arg.Any<CrmOpportunity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConvertLeadToOpportunity_WhenLeadIsDisqualified_ShouldReturnConflict()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Disqualified Lead",
            Status = LeadStatus.Disqualified,
            RowVersion = Guid.NewGuid().ToByteArray()
        };

        _leadRepository.GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);

        var handler = new ConvertLeadToOpportunityCommandHandler(
            _leadRepository, _opportunityRepository, _pipelineRepository,
            _unitOfWork, _idempotencyStore, _currentUser, _visibilityPolicy,
            _idEncryption, _restrictedFieldsResolver);

        var command = new ConvertLeadToOpportunityCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OpportunityTitle: "Disqualified Lead Opportunity",
            EstimatedAmount: 10000m,
            CurrencyCode: "SAR",
            TargetStageKey: "default.discovery",
            TargetCloseDate: null,
            DealKind: DealKind.NewBusiness,
            DirectCreateRationale: null,
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_convert_disq");

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_LEAD_ALREADY_TERMINAL");
        await _opportunityRepository.DidNotReceive().AddAsync(Arg.Any<CrmOpportunity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConvertLeadToOpportunity_WhenAdvancingToProposalWithoutParty_ShouldEnforcePartyGate()
    {
        // Arrange: PD-1 Non-Bypassable Party Gate:
        // Target stage is default.proposal (sortOrder 40), but lead has NO party linked!
        var leadId = Guid.NewGuid();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Unlinked Lead Trying to Reach Proposal",
            Status = LeadStatus.Working,
            OrganizationPartyId = null,
            PersonPartyId = null,
            VerifiedPartyId = null,
            RowVersion = Guid.NewGuid().ToByteArray()
        };

        _leadRepository.GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);

        var handler = new ConvertLeadToOpportunityCommandHandler(
            _leadRepository, _opportunityRepository, _pipelineRepository,
            _unitOfWork, _idempotencyStore, _currentUser, _visibilityPolicy,
            _idEncryption, _restrictedFieldsResolver);

        var command = new ConvertLeadToOpportunityCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OpportunityTitle: "Direct Proposal Without Party",
            EstimatedAmount: 100000m,
            CurrencyCode: "SAR",
            TargetStageKey: "default.proposal", // Requires verified party!
            TargetCloseDate: null,
            DealKind: DealKind.NewBusiness,
            DirectCreateRationale: null,
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_convert_gate");

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_OPPORTUNITY_PARTY_REQUIRED");
        await _opportunityRepository.DidNotReceive().AddAsync(Arg.Any<CrmOpportunity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConvertLeadToOpportunity_WhenTargetingTerminalOutcome_ShouldReturnValidationError()
    {
        // Arrange: Terminal outcomes (closed_won / closed_lost) must use CloseOpportunity endpoint
        var leadId = Guid.NewGuid();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Lead trying direct closed_won",
            Status = LeadStatus.Qualified,
            RowVersion = Guid.NewGuid().ToByteArray()
        };

        _leadRepository.GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);

        var handler = new ConvertLeadToOpportunityCommandHandler(
            _leadRepository, _opportunityRepository, _pipelineRepository,
            _unitOfWork, _idempotencyStore, _currentUser, _visibilityPolicy,
            _idEncryption, _restrictedFieldsResolver);

        var command = new ConvertLeadToOpportunityCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OpportunityTitle: "Direct Closed Won Opp",
            EstimatedAmount: 100000m,
            CurrencyCode: "SAR",
            TargetStageKey: "default.closed_won", // Terminal outcome, not active stage!
            TargetCloseDate: null,
            DealKind: DealKind.NewBusiness,
            DirectCreateRationale: null,
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_convert_term");

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_STAGE_TERMINAL_USE_CLOSE_ENDPOINT");
        await _opportunityRepository.DidNotReceive().AddAsync(Arg.Any<CrmOpportunity>(), Arg.Any<CancellationToken>());
    }

    #endregion

    #region 4. Opportunity Lifecycle Commands (Create, MoveStage, Close)

    [Fact]
    public async Task CreateOpportunityCommand_ShouldPersistOpportunityWithInitialStageHistory()
    {
        // Arrange
        var partyId = Guid.NewGuid();
        var handler = new CreateOpportunityCommandHandler(
            _opportunityRepository, _pipelineRepository, _unitOfWork,
            _idempotencyStore, _currentUser, _visibilityPolicy,
            _idEncryption, _restrictedFieldsResolver);

        var command = new CreateOpportunityCommand(
            Title: "Corporate Sponsorship Q1",
            EstimatedAmount: 250000m,
            CurrencyCode: "SAR",
            TargetStageKey: "default.discovery",
            TargetCloseDate: DateTime.UtcNow.AddMonths(2),
            DealKind: DealKind.NewBusiness,
            PartyId: "enc_" + partyId.ToString("N"),
            AccountId: null,
            LeadId: null,
            OwnerUserId: null,
            OwnerTeamId: null,
            DirectCreateSource: null,
            DirectCreateRationale: "Direct opportunity creation for existing sponsor",
            IdempotencyKey: "idem_create_opp_1");

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Title.Should().Be("Corporate Sponsorship Q1");
        result.Value.EstimatedAmount.Should().Be(250000m);
        result.Value.StageKey.Should().Be("default.discovery");
        result.Value.Status.Should().Be(OpportunityStatus.Open);
        result.Value.StatusName.Should().Be("Open");

        await _opportunityRepository.Received(1).AddAsync(
            Arg.Is<CrmOpportunity>(o => o.Title == "Corporate Sponsorship Q1" && o.PartyId == partyId),
            Arg.Any<CancellationToken>());

        _opportunityRepository.Received(1).AddStageHistory(
            Arg.Is<CrmOpportunityStageHistory>(h =>
                h.ToStageKey == "default.discovery" &&
                h.TransitionKind == OpportunityStageTransitionKind.Created));

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MoveOpportunityStageCommand_ShouldUpdateStageAndAppendHistory()
    {
        // Arrange
        var oppId = Guid.NewGuid();
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Pitch Relocation Deal",
            PipelineId = Guid.NewGuid(),
            StageKey = "default.discovery",
            StageLabelEnSnapshot = "Discovery",
            Status = OpportunityStatus.Open,
            RowVersion = Guid.NewGuid().ToByteArray()
        };

        _opportunityRepository.GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>()).Returns(opp);

        var handler = new MoveOpportunityStageCommandHandler(
            _opportunityRepository, _pipelineRepository, _unitOfWork,
            _idempotencyStore, _currentUser, _visibilityPolicy,
            _idEncryption, _restrictedFieldsResolver);

        var command = new MoveOpportunityStageCommand(
            OpportunityId: "enc_" + oppId.ToString("N"),
            TargetStageKey: "default.qualification",
            Reason: null,
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_move_1");

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        opp.StageKey.Should().Be("default.qualification");
        opp.StageLabelEnSnapshot.Should().Be("Qualification");

        _opportunityRepository.Received(1).AddStageHistory(
            Arg.Is<CrmOpportunityStageHistory>(h =>
                h.FromStageKey == "default.discovery" &&
                h.ToStageKey == "default.qualification" &&
                h.TransitionKind == OpportunityStageTransitionKind.AdjacentForward));

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MoveOpportunityStageCommand_SkipForwardWithPermission_ShouldSucceedWithOverride()
    {
        // Arrange
        var oppId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Skip Forward Deal",
            PartyId = partyId,
            PipelineId = Guid.NewGuid(),
            StageKey = "default.discovery",
            StageLabelEnSnapshot = "Discovery",
            Status = OpportunityStatus.Open,
            RowVersion = Guid.NewGuid().ToByteArray()
        };

        _currentUser.HasPermission("crm.opportunities.stage.override").Returns(true);
        _opportunityRepository.GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>()).Returns(opp);

        var handler = new MoveOpportunityStageCommandHandler(
            _opportunityRepository, _pipelineRepository, _unitOfWork,
            _idempotencyStore, _currentUser, _visibilityPolicy,
            _idEncryption, _restrictedFieldsResolver);

        var command = new MoveOpportunityStageCommand(
            OpportunityId: "enc_" + oppId.ToString("N"),
            TargetStageKey: "default.solution_fit",
            Reason: "VIP client expedited through qualification",
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_move_skip");

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        opp.StageKey.Should().Be("default.solution_fit");

        _opportunityRepository.Received(1).AddStageHistory(
            Arg.Is<CrmOpportunityStageHistory>(h =>
                h.FromStageKey == "default.discovery" &&
                h.ToStageKey == "default.solution_fit" &&
                h.TransitionKind == OpportunityStageTransitionKind.OverrideSkipForward &&
                h.UsedStageOverride == true));

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CloseOpportunityCommand_Won_ShouldSetStatusClosedWonAndAppendHistory()
    {
        // Arrange
        var oppId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Winning Deal",
            PartyId = partyId,
            StageKey = "default.negotiation",
            StageLabelEnSnapshot = "Negotiation",
            Status = OpportunityStatus.Open,
            RowVersion = Guid.NewGuid().ToByteArray()
        };

        _opportunityRepository.GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>()).Returns(opp);

        var handler = new CloseOpportunityCommandHandler(
            _opportunityRepository, _unitOfWork,
            _idempotencyStore, _currentUser, _visibilityPolicy,
            _idEncryption, _restrictedFieldsResolver);

        var command = new CloseOpportunityCommand(
            OpportunityId: "enc_" + oppId.ToString("N"),
            Outcome: OpportunityStatus.Won,
            DealKind: DealKind.NewBusiness,
            HqOutcomeKind: null,
            TargetExistingTenantId: null,
            LossReasonCode: null,
            CompetitorName: null,
            CloseNotes: "Signed 3-year commercial contract",
            ApprovalEvidenceRef: null,
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_close_won");

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        opp.Status.Should().Be(OpportunityStatus.Won);
        opp.ClosedAtUtc.Should().NotBeNull();
        opp.CloseNotes.Should().Be("Signed 3-year commercial contract");

        _opportunityRepository.Received(1).AddStageHistory(
            Arg.Is<CrmOpportunityStageHistory>(h =>
                h.ToStatus == OpportunityStatus.Won &&
                h.TransitionKind == OpportunityStageTransitionKind.ClosedWon));

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CloseOpportunityCommand_LostWithoutReason_ShouldReturnValidationError()
    {
        // Arrange
        var oppId = Guid.NewGuid();
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Losing Deal",
            StageKey = "default.negotiation",
            Status = OpportunityStatus.Open,
            RowVersion = Guid.NewGuid().ToByteArray()
        };

        _opportunityRepository.GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>()).Returns(opp);

        var handler = new CloseOpportunityCommandHandler(
            _opportunityRepository, _unitOfWork,
            _idempotencyStore, _currentUser, _visibilityPolicy,
            _idEncryption, _restrictedFieldsResolver);

        var command = new CloseOpportunityCommand(
            OpportunityId: "enc_" + oppId.ToString("N"),
            Outcome: OpportunityStatus.Lost,
            DealKind: DealKind.NewBusiness,
            HqOutcomeKind: null,
            TargetExistingTenantId: null,
            LossReasonCode: null, // missing loss reason code!
            CompetitorName: null,
            CloseNotes: null,
            ApprovalEvidenceRef: null,
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_close_lost");

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_VALIDATION_FAILED");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    #endregion
}
