using System.Linq.Expressions;
using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Commands.Leads;
using CRM.Application.DTOs.Leads;
using CRM.Application.DTOs.Opportunities;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests;

/// <summary>
/// Unit tests for SCRIPE-732 & SCRIPE-734:
/// Lead Qualification, Contact Linking via Contacts facade, and Conversion to Opportunity with PD-1 contact gate.
/// </summary>
public class LeadQualificationAndConversionTests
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
    private readonly ICrmContactDirectoryReadService _contactReadService;
    private readonly ICrmContactDirectoryWriteFacade _contactWriteFacade;

    public LeadQualificationAndConversionTests()
    {
        _currentUser = Substitute.For<ICurrentUser>();
        _currentUser.Id.Returns(_userId);
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.HasPermission("crm.opportunities.create").Returns(true);
        _currentUser.HasPermission("crm.leads.read").Returns(true);
        _currentUser.HasPermission("crm.leads.update").Returns(true);
        _currentUser.HasPermission("crm.leads.qualify").Returns(true);

        _leadRepository = Substitute.For<ICrmLeadRepository>();
        _opportunityRepository = Substitute.For<ICrmOpportunityRepository>();
        _pipelineRepository = Substitute.For<ICrmPipelineRepository>();
        _accountContactRefRepository = Substitute.For<ICrmAccountContactRefRepository>();
        _personContactRefRepository = Substitute.For<ICrmPersonContactRefRepository>();
        _correlationRepository = Substitute.For<ICrmContactOperationCorrelationRepository>();
        _unitOfWork = Substitute.For<ICRMUnitOfWork>();
        _idempotencyStore = Substitute.For<ICrmIdempotencyStore>();

        _visibilityPolicy = Substitute.For<ICrmRecordVisibilityPolicy>();
        _visibilityPolicy
            .ResolveActiveGrantsAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(CrmActiveGrants.Empty);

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

        _idEncryption = Substitute.For<IIdEncryptionService>();
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => "enc_" + ci.Arg<Guid>().ToString("N"));
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var input = ci.Arg<string>();
                if (string.IsNullOrWhiteSpace(input))
                    return (Guid?)null;
                if (input.StartsWith("enc_") && Guid.TryParse(input.Substring(4), out var parsed))
                    return parsed;
                if (Guid.TryParse(input, out var directGuid))
                    return directGuid;
                return (Guid?)null;
            });

        _restrictedFieldsResolver = Substitute.For<IRestrictedFieldsResolver>();
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());

        _contactReadService = Substitute.For<ICrmContactDirectoryReadService>();
        _contactWriteFacade = Substitute.For<ICrmContactDirectoryWriteFacade>();

        // Default pipeline mock with 5 canonical stages
        var defaultPipeline = CreateMockPipeline();
        _pipelineRepository
            .EnsureDefaultPipelineAsync(Arg.Any<CancellationToken>())
            .Returns(defaultPipeline);
        _pipelineRepository
            .GetByIdAsync(defaultPipeline.Id, Arg.Any<CancellationToken>())
            .Returns(defaultPipeline);
        _pipelineRepository
            .GetByIdWithStagesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(defaultPipeline);
    }

    private LinkContactToLeadCommandHandler CreateLinkHandler() =>
        new(
            _leadRepository,
            _accountContactRefRepository,
            _personContactRefRepository,
            _correlationRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver,
            _contactReadService,
            _contactWriteFacade
        );

    private ConvertLeadToOpportunityCommandHandler CreateConvertHandler() =>
        new(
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
            _restrictedFieldsResolver,
            _contactWriteFacade
        );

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
                new()
                {
                    Id = Guid.NewGuid(),
                    PipelineId = pipelineId,
                    StageKey = "default.discovery",
                    LabelEn = "Discovery",
                    LabelAr = "استكشاف",
                    SortOrder = 10,
                    ProbabilityPercent = 10,
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    PipelineId = pipelineId,
                    StageKey = "default.qualification",
                    LabelEn = "Qualification",
                    LabelAr = "تأهيل",
                    SortOrder = 20,
                    ProbabilityPercent = 25,
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    PipelineId = pipelineId,
                    StageKey = "default.solution_fit",
                    LabelEn = "Solution Fit",
                    LabelAr = "ملاءمة الحل",
                    SortOrder = 30,
                    ProbabilityPercent = 50,
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    PipelineId = pipelineId,
                    StageKey = "default.proposal",
                    LabelEn = "Proposal",
                    LabelAr = "عرض",
                    SortOrder = 40,
                    ProbabilityPercent = 75,
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    PipelineId = pipelineId,
                    StageKey = "default.negotiation",
                    LabelEn = "Negotiation",
                    LabelAr = "تفاوض",
                    SortOrder = 50,
                    ProbabilityPercent = 90,
                },
            },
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
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);

        var handler = new QualifyLeadCommandHandler(
            _leadRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new QualifyLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            Decision: QualificationDecision.Qualified,
            DisqualificationReasonCode: null,
            DisqualificationReason: null,
            QualificationNotes: "Meets all BANT qualification criteria",
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_qualify_1"
        );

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

        _idempotencyStore
            .Received(1)
            .AddReceipt(
                Arg.Is<CrmIdempotencyReceipt>(r =>
                    r.OperationKey == "crm.leads.qualify" && r.TargetEntityId == leadId
                )
            );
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
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);

        var handler = new QualifyLeadCommandHandler(
            _leadRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new QualifyLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            Decision: QualificationDecision.Disqualified,
            DisqualificationReasonCode: "NO_BUDGET",
            DisqualificationReason: "Budget does not meet minimum annual platform threshold",
            QualificationNotes: "Follow up next fiscal year",
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_qualify_2"
        );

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
        lead.DisqualificationReason.Should()
            .Be("Budget does not meet minimum annual platform threshold");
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
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);

        var handler = new QualifyLeadCommandHandler(
            _leadRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new QualifyLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            Decision: QualificationDecision.Disqualified,
            DisqualificationReasonCode: null, // missing reason code!
            DisqualificationReason: null,
            QualificationNotes: null,
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_qualify_3"
        );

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
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);

        var handler = new QualifyLeadCommandHandler(
            _leadRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new QualifyLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            Decision: QualificationDecision.Qualified,
            DisqualificationReasonCode: null,
            DisqualificationReason: null,
            QualificationNotes: null,
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_qualify_4"
        );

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
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        var command = new QualifyLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            Decision: QualificationDecision.Qualified,
            DisqualificationReasonCode: null,
            DisqualificationReason: null,
            QualificationNotes: "Replay test notes",
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_qualify_replay"
        );

        var canonical = new
        {
            command.LeadId,
            Decision = command.Decision.ToString(),
            DisqualificationReasonCode = (string?)null,
            DisqualificationReason = (string?)null,
            QualificationNotes = command.QualificationNotes?.Trim(),
        };
        var json = JsonSerializer.Serialize(canonical);
        var payloadHash = Convert
            .ToHexString(
                System.Security.Cryptography.SHA256.HashData(
                    System.Text.Encoding.UTF8.GetBytes(json)
                )
            )
            .ToLowerInvariant();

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
            ExpiresAtUtc = DateTime.UtcNow.AddDays(30),
        };

        _idempotencyStore
            .GetReceiptAsync(
                _tenantId,
                "crm.leads.qualify",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(existingReceipt);
        _leadRepository.GetByIdAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);

        var handler = new QualifyLeadCommandHandler(
            _leadRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.IsReplay.Should().BeTrue();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _idempotencyStore
            .Received(1)
            .UpdateReplayAsync(
                existingReceipt.Id,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
    }

    #endregion

    #region 2. Contact Linking Tests (SCRIPE-732 & SCRIPE-734)

    [Fact]
    public async Task LinkContactToLead_WithExistingOrganizationAndPerson_ShouldLinkDirectly()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var orgContactId = Guid.NewGuid();
        var personContactId = Guid.NewGuid();

        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Direct Contact Link Lead",
            Status = LeadStatus.Qualified,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);
        _contactReadService
            .GetContactSummaryAsync(orgContactId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmContactMaskedSummaryDto(
                    orgContactId,
                    "Al-Hilal FC",
                    "منظمة الهلال",
                    "Organization",
                    true
                )
            );
        _contactReadService
            .GetContactSummaryAsync(personContactId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmContactMaskedSummaryDto(
                    personContactId,
                    "Fahad Al-Mubarak",
                    null,
                    "Person",
                    true
                )
            );

        var handler = CreateLinkHandler();

        var command = new LinkContactToLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OrganizationContactId: "enc_" + orgContactId.ToString("N"),
            PersonContactId: "enc_" + personContactId.ToString("N"),
            AccountId: null,
            CreateMissingContacts: false,
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_link_1"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        lead.OrganizationContactId.Should().Be(orgContactId);
        lead.PersonContactId.Should().Be(personContactId);
        lead.VerifiedContactId.Should().Be(orgContactId); // Organization preferred when both present

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _contactWriteFacade
            .DidNotReceive()
            .EnsureOrganizationContactAsync(
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task LinkContactToLead_WithCreateMissingContacts_ShouldCallWriteFacadeAndLink()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var generatedOrgId = Guid.NewGuid();
        var generatedPersonId = Guid.NewGuid();

        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Auto Create Contacts Lead",
            CompanyName = "Riyadh Tennis Club",
            SubmissionCompanyName = "Riyadh Tennis Club",
            ContactName = "Tariq Mansoor",
            SubmissionContactName = "Tariq Mansoor",
            Email = "tariq@rtc.example",
            Phone = "+966555123456",
            Status = LeadStatus.Working,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);
        _contactWriteFacade
            .EnsureOrganizationContactAsync("Riyadh Tennis Club", null, Arg.Any<CancellationToken>())
            .Returns(generatedOrgId);
        _contactWriteFacade
            .EnsurePersonContactAsync("Tariq Mansoor", null, Arg.Any<CancellationToken>())
            .Returns(generatedPersonId);

        var handler = CreateLinkHandler();

        var command = new LinkContactToLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OrganizationContactId: null,
            PersonContactId: null,
            AccountId: null,
            CreateMissingContacts: true, // CreateMissingContacts = true
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_link_auto"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        lead.OrganizationContactId.Should().Be(generatedOrgId);
        lead.PersonContactId.Should().Be(generatedPersonId);

        // Verify write facade interactions
        await _contactWriteFacade
            .Received(1)
            .EnsureOrganizationContactAsync("Riyadh Tennis Club", null, Arg.Any<CancellationToken>());
        await _contactWriteFacade
            .Received(1)
            .EnsurePersonContactAsync("Tariq Mansoor", null, Arg.Any<CancellationToken>());
        await _contactWriteFacade
            .Received(1)
            .EnsureContactPointAsync(
                generatedPersonId,
                "Email",
                "tariq@rtc.example",
                true,
                Arg.Any<CancellationToken>()
            );
        await _contactWriteFacade
            .Received(1)
            .EnsureContactPointAsync(
                generatedPersonId,
                "Phone",
                "+966555123456",
                false,
                Arg.Any<CancellationToken>()
            );
        await _contactWriteFacade
            .Received(1)
            .EnsureRelationshipAsync(
                generatedPersonId,
                generatedOrgId,
                "PrimaryContact",
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LinkContactToLead_WhenContactDoesNotExistInTenant_ShouldReturnValidationError()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var missingOrgId = Guid.NewGuid();

        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Missing Contact Lead",
            Status = LeadStatus.Working,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);
        _contactReadService
            .GetContactSummaryAsync(missingOrgId, Arg.Any<CancellationToken>())
            .Returns((CrmContactMaskedSummaryDto?)null); // Not found!

        var handler = CreateLinkHandler();

        var command = new LinkContactToLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OrganizationContactId: "enc_" + missingOrgId.ToString("N"),
            PersonContactId: null,
            AccountId: null,
            CreateMissingContacts: false,
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_link_missing"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_VALIDATION_FAILED");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LinkContactToLead_RecoverableCrossModuleRetryAfterPartialFailure_ShouldSucceedOnAttempt2()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var orgContactId = Guid.NewGuid();
        var personContactId = Guid.NewGuid();
        const string idempotencyKey = "idem_link_recover_retry";

        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Partial Failure Recovery Deal",
            SubmissionCompanyName = "Al-Hilal Training Academy",
            SubmissionContactName = "Nasser Al-Dawsari",
            Email = "nasser@alhilal.example",
            Phone = "+966555987654",
            Status = LeadStatus.Working,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(_ => new CrmLead
            {
                Id = leadId,
                TenantId = _tenantId,
                Title = "Partial Failure Recovery Deal",
                SubmissionCompanyName = "Al-Hilal Training Academy",
                SubmissionContactName = "Nasser Al-Dawsari",
                Email = "nasser@alhilal.example",
                Phone = "+966555987654",
                Status = LeadStatus.Working,
                RowVersion = Guid.NewGuid().ToByteArray(),
            });

        _contactWriteFacade
            .EnsureOrganizationContactAsync(
                "Al-Hilal Training Academy",
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(orgContactId);
        _contactWriteFacade
            .EnsurePersonContactAsync("Nasser Al-Dawsari", null, Arg.Any<CancellationToken>())
            .Returns(personContactId);

        _correlationRepository
            .ExistsAsync(
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        // Attempt 1: Simulate SaveChangesAsync failure after external contact facade succeeds
        var callCount = 0;
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                callCount++;
                if (callCount == 1)
                {
                    throw new InvalidOperationException(
                        "Simulated transient database exception during attempt 1"
                    );
                }
                return Task.FromResult(1);
            });

        var handler = CreateLinkHandler();
        var command = new LinkContactToLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OrganizationContactId: null,
            PersonContactId: null,
            AccountId: null,
            CreateMissingContacts: true,
            ExpectedRowVersion: "",
            IdempotencyKey: idempotencyKey
        );

        // Act 1: First attempt throws SaveChanges failure
        var attempt1 = async () => await handler.Handle(command, CancellationToken.None);
        await attempt1
            .Should()
            .ThrowAsync<InvalidOperationException>()
            .WithMessage("*Simulated transient database exception*");

        // Clear mock calls to isolate and strictly verify what attempt 2 creates during retry
        _accountContactRefRepository.ClearReceivedCalls();
        _personContactRefRepository.ClearReceivedCalls();
        _correlationRepository.ClearReceivedCalls();
        _idempotencyStore.ClearReceivedCalls();

        // Act 2: Retry with the same Idempotency-Key
        var result2 = await handler.Handle(command, CancellationToken.None);

        // Assert
        result2.IsSuccess.Should().BeTrue();
        result2.Value.OrganizationContactId.Should().Be("enc_" + orgContactId.ToString("N"));
        result2.Value.PersonContactId.Should().Be("enc_" + personContactId.ToString("N"));

        // Verify that attempt 2 retry recovery creates CrmAccountContactRef and CrmPersonContactRef
        await _accountContactRefRepository
            .Received(1)
            .AddAsync(
                Arg.Is<CrmAccountContactRef>(a => a.CanonicalContactId == orgContactId && a.TenantId == _tenantId),
                Arg.Any<CancellationToken>()
            );

        await _personContactRefRepository
            .Received(1)
            .AddAsync(
                Arg.Is<CrmPersonContactRef>(c =>
                    c.PersonContactId == personContactId && c.TenantId == _tenantId
                ),
                Arg.Any<CancellationToken>()
            );

        // Verify attempt 2 retry recovery creates CrmContactOperationCorrelation rows for both contacts
        await _correlationRepository
            .Received(1)
            .AddAsync(
                Arg.Is<CrmContactOperationCorrelation>(c =>
                    c.CrmEntityId == leadId
                    && c.CanonicalContactId == orgContactId
                    && c.CorrelationKind == "OrganizationContactLink"
                ),
                Arg.Any<CancellationToken>()
            );

        await _correlationRepository
            .Received(1)
            .AddAsync(
                Arg.Is<CrmContactOperationCorrelation>(c =>
                    c.CrmEntityId == leadId
                    && c.CanonicalContactId == personContactId
                    && c.CorrelationKind == "PersonContactLink"
                ),
                Arg.Any<CancellationToken>()
            );

        // Verify receipt was stored on successful recovery
        _idempotencyStore
            .Received(1)
            .AddReceipt(
                Arg.Is<CrmIdempotencyReceipt>(r =>
                    r.OperationKey == "crm.leads.link-contact"
                    && r.TargetEntityId == leadId
                    && r.StatusCode == 200
                )
            );

        // SaveChangesAsync was invoked twice total (attempt 1 failed, attempt 2 succeeded)
        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(LeadStatus.Converted)]
    [InlineData(LeadStatus.Disqualified)]
    public async Task LinkContactToLead_WhenLeadAlreadyTerminal_ShouldReturnConflict(
        LeadStatus terminalStatus
    )
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Terminal Lead Cannot Link Contact",
            Status = terminalStatus,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);

        var handler = CreateLinkHandler();
        var command = new LinkContactToLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OrganizationContactId: null,
            PersonContactId: null,
            AccountId: null,
            CreateMissingContacts: true,
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_link_terminal"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_LEAD_ALREADY_TERMINAL");
        result.Error.Type.Should().Be(ErrorType.Conflict);
        await _accountContactRefRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<CrmAccountContactRef>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    #endregion

    #region 3. Conversion to Opportunity Tests (SCRIPE-734)

    [Fact]
    public async Task ConvertLeadToOpportunity_ShouldCreateOpportunityAndMarkLeadConverted()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var orgContactId = Guid.NewGuid();

        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Major Stadium Lighting Deal",
            Status = LeadStatus.Qualified,
            OrganizationContactId = orgContactId,
            VerifiedContactId = orgContactId,
            EstimatedValue = 500000m,
            Currency = "SAR",
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);

        var handler = CreateConvertHandler();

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
            IdempotencyKey: "idem_convert_1"
        );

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

        await _opportunityRepository
            .Received(1)
            .AddAsync(
                Arg.Is<CrmOpportunity>(o =>
                    o.Title == "Stadium Lighting Modernization"
                    && o.EstimatedAmount == 450000m
                    && o.CanonicalContactId == orgContactId
                    && o.LeadId == leadId
                    && o.Status == OpportunityStatus.Open
                ),
                Arg.Any<CancellationToken>()
            );

        _opportunityRepository
            .Received(1)
            .AddStageHistory(
                Arg.Is<CrmOpportunityStageHistory>(h =>
                    h.ToStageKey == "default.qualification"
                    && h.TransitionKind == OpportunityStageTransitionKind.Created
                    && h.ActorUserId == _userId
                )
            );

        await _correlationRepository
            .Received(1)
            .AddAsync(
                Arg.Is<CrmContactOperationCorrelation>(c =>
                    c.CrmEntityType == "crm.opportunity"
                    && c.CanonicalContactId == orgContactId
                    && c.CorrelationKind == "OpportunityContactLink"
                ),
                Arg.Any<CancellationToken>()
            );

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
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);

        var handler = CreateConvertHandler();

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
            IdempotencyKey: "idem_convert_dup"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_LEAD_ALREADY_TERMINAL");
        await _opportunityRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<CrmOpportunity>(), Arg.Any<CancellationToken>());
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
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);

        var handler = CreateConvertHandler();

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
            IdempotencyKey: "idem_convert_disq"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_LEAD_ALREADY_TERMINAL");
        await _opportunityRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<CrmOpportunity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConvertLeadToOpportunity_WhenAdvancingToProposalWithoutContact_ShouldEnforceContactGate()
    {
        // Arrange: PD-1 Non-Bypassable Contact Gate:
        // Target stage is default.proposal (sortOrder 40), but lead has NO contact linked!
        var leadId = Guid.NewGuid();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Unlinked Lead Trying to Reach Proposal",
            Status = LeadStatus.Working,
            OrganizationContactId = null,
            PersonContactId = null,
            VerifiedContactId = null,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);

        var handler = CreateConvertHandler();

        var command = new ConvertLeadToOpportunityCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OpportunityTitle: "Direct Proposal Without Contact",
            EstimatedAmount: 100000m,
            CurrencyCode: "SAR",
            TargetStageKey: "default.proposal", // Requires verified contact!
            TargetCloseDate: null,
            DealKind: DealKind.NewBusiness,
            DirectCreateRationale: null,
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_convert_gate"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_OPPORTUNITY_CONTACT_REQUIRED");
        await _opportunityRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<CrmOpportunity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConvertLeadToOpportunity_WhenLeadHasNoLinkedContact_AndTargetsDiscoveryStage_ShouldSucceedWithoutContact()
    {
        // Arrange: Qualified lead without a linked contact can be converted into the initial Discovery stage per PD-1
        var leadId = Guid.NewGuid();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Discovery Lead Without Contact",
            Status = LeadStatus.Qualified,
            OrganizationContactId = null,
            PersonContactId = null,
            VerifiedContactId = null,
            EstimatedValue = 120000m,
            Currency = "SAR",
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);

        var handler = CreateConvertHandler();

        var command = new ConvertLeadToOpportunityCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OpportunityTitle: "Discovery Phase Opportunity",
            EstimatedAmount: 120000m,
            CurrencyCode: "SAR",
            TargetStageKey: "default.discovery", // Pre-proposal stage allowed without contact per PD-1
            TargetCloseDate: null,
            DealKind: DealKind.NewBusiness,
            DirectCreateRationale: null,
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_convert_nocontact_discovery"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Opportunity.CanonicalContactId.Should().BeNull();
        result.Value.Opportunity.StageKey.Should().Be("default.discovery");
        result.Value.Lead.Status.Should().Be(LeadStatus.Converted);

        await _opportunityRepository
            .Received(1)
            .AddAsync(
                Arg.Is<CrmOpportunity>(o =>
                    o.Title == "Discovery Phase Opportunity"
                    && o.CanonicalContactId == null
                    && o.StageKey == "default.discovery"
                    && o.Status == OpportunityStatus.Open
                ),
                Arg.Any<CancellationToken>()
            );

        // No Contact correlation should be recorded because CanonicalContactId is null
        await _correlationRepository
            .DidNotReceive()
            .AddAsync(
                Arg.Is<CrmContactOperationCorrelation>(c =>
                    c.CorrelationKind == "OpportunityContactLink"
                ),
                Arg.Any<CancellationToken>()
            );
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
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);

        var handler = CreateConvertHandler();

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
            IdempotencyKey: "idem_convert_term"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_STAGE_TERMINAL_USE_CLOSE_ENDPOINT");
        await _opportunityRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<CrmOpportunity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConvertLeadToOpportunity_WhenUserLacksOpportunitiesCreatePermission_ShouldReturnForbidden()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Forbidden Conversion Lead",
            Status = LeadStatus.Qualified,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);
        _currentUser.IsSystemProtectedUser.Returns(false);
        _currentUser.HasPermission("crm.opportunities.create").Returns(false);

        var handler = CreateConvertHandler();
        var command = new ConvertLeadToOpportunityCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OpportunityTitle: "Unauthorized Opportunity Creation",
            EstimatedAmount: 100000m,
            CurrencyCode: "SAR",
            TargetStageKey: "default.discovery",
            TargetCloseDate: null,
            DealKind: DealKind.NewBusiness,
            DirectCreateRationale: null,
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_convert_forbidden"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_FORBIDDEN");
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await _opportunityRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<CrmOpportunity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConvertLeadToOpportunity_WhenRowVersionMismatch_ShouldReturnConcurrencyConflict()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var currentBytes = Guid.NewGuid().ToByteArray();
        var staleBytes = Guid.NewGuid().ToByteArray();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Concurrent Conversion Conflict Lead",
            Status = LeadStatus.Qualified,
            RowVersion = currentBytes,
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);

        var handler = CreateConvertHandler();
        var command = new ConvertLeadToOpportunityCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OpportunityTitle: "Conflicting Opportunity",
            EstimatedAmount: 100000m,
            CurrencyCode: "SAR",
            TargetStageKey: "default.discovery",
            TargetCloseDate: null,
            DealKind: DealKind.NewBusiness,
            DirectCreateRationale: null,
            ExpectedRowVersion: Convert.ToBase64String(staleBytes),
            IdempotencyKey: "idem_convert_conflict"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_CONCURRENCY_CONFLICT");
        result.Error.Type.Should().Be(ErrorType.Conflict);
        await _opportunityRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<CrmOpportunity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConvertLeadToOpportunity_WhenUserIsSystemProtectedUser_EvenWithoutExplicitPermission_ShouldSucceed()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var orgContactId = Guid.NewGuid();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "User Override Conversion Lead",
            Status = LeadStatus.Qualified,
            OrganizationContactId = orgContactId,
            VerifiedContactId = orgContactId,
            EstimatedValue = 100000m,
            Currency = "SAR",
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);
        _currentUser.IsSystemProtectedUser.Returns(true);
        _currentUser.HasPermission("crm.opportunities.create").Returns(false);

        var handler = CreateConvertHandler();
        var command = new ConvertLeadToOpportunityCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OpportunityTitle: "User Created Opportunity",
            EstimatedAmount: 100000m,
            CurrencyCode: "SAR",
            TargetStageKey: "default.discovery",
            TargetCloseDate: null,
            DealKind: DealKind.NewBusiness,
            DirectCreateRationale: "System User direct provisioning",
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_convert_user_override"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Lead.Status.Should().Be(LeadStatus.Converted);
        result.Value.Opportunity.Should().NotBeNull();
        result.Value.Opportunity.Title.Should().Be("User Created Opportunity");
        await _opportunityRepository
            .Received(1)
            .AddAsync(Arg.Any<CrmOpportunity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConvertLeadToOpportunity_WithArabicScriptAndUnicodeFields_ShouldPreserveUtf8IntegrityAndCorrelate()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var orgContactId = Guid.NewGuid();
        const string arabicTitle = "مشروع تطوير مرافق أكاديمية الهلال";
        const string arabicCompany = "شركة نادي الهلال الاستثمارية";

        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "شراكة استراتيجية لتطوير الأكاديمية",
            CompanyName = arabicCompany,
            Status = LeadStatus.Qualified,
            OrganizationContactId = orgContactId,
            VerifiedContactId = orgContactId,
            EstimatedValue = 1500000m,
            Currency = "SAR",
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);
        _currentUser.IsSystemProtectedUser.Returns(false);
        _currentUser.HasPermission("crm.opportunities.create").Returns(true);

        var handler = CreateConvertHandler();
        var command = new ConvertLeadToOpportunityCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OpportunityTitle: arabicTitle,
            EstimatedAmount: 1500000m,
            CurrencyCode: "SAR",
            TargetStageKey: "default.discovery",
            TargetCloseDate: DateTime.UtcNow.AddMonths(3),
            DealKind: DealKind.Expansion,
            DirectCreateRationale: "تأكيد التوافق مع الخطة الاستراتيجية للقطاع التجاري",
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_convert_arabic_utf8"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Opportunity.Title.Should().Be(arabicTitle);
        result.Value.Lead.Status.Should().Be(LeadStatus.Converted);

        await _opportunityRepository
            .Received(1)
            .AddAsync(
                Arg.Is<CrmOpportunity>(o =>
                    o.Title == arabicTitle
                    && o.EstimatedAmount == 1500000m
                    && o.CanonicalContactId == orgContactId
                    && o.DirectCreateRationale
                        == "تأكيد التوافق مع الخطة الاستراتيجية للقطاع التجاري"
                ),
                Arg.Any<CancellationToken>()
            );

        await _correlationRepository
            .Received(1)
            .AddAsync(
                Arg.Is<CrmContactOperationCorrelation>(c =>
                    c.CrmEntityType == "crm.opportunity"
                    && c.CanonicalContactId == orgContactId
                    && c.CorrelationKind == "OpportunityContactLink"
                ),
                Arg.Any<CancellationToken>()
            );

        _idempotencyStore
            .Received(1)
            .AddReceipt(
                Arg.Is<CrmIdempotencyReceipt>(r =>
                    r.OperationKey == "crm.leads.convert"
                    && r.TargetEntityId == leadId
                    && r.StatusCode == 201
                )
            );

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConvertLeadToOpportunity_RecoverableCrossModuleRetryAfterPartialFailure_ShouldReuseCanonicalContactAndNotDuplicateOpportunityOrCorrelations()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var orgContactId = Guid.NewGuid();
        var existingAccountId = Guid.NewGuid();
        const string idempotencyKey = "idem_convert_recovery_retry";

        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Partial Failure Recovery Enterprise Lead",
            CompanyName = "Al-Ahly SC Commercial",
            Status = LeadStatus.Qualified,
            OrganizationContactId = orgContactId,
            VerifiedContactId = orgContactId,
            EstimatedValue = 500000m,
            Currency = "USD",
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(_ => new CrmLead
            {
                Id = leadId,
                TenantId = _tenantId,
                Title = "Partial Failure Recovery Enterprise Lead",
                CompanyName = "Al-Ahly SC Commercial",
                Status = LeadStatus.Qualified,
                OrganizationContactId = orgContactId,
                VerifiedContactId = orgContactId,
                EstimatedValue = 500000m,
                Currency = "USD",
                RowVersion = Guid.NewGuid().ToByteArray(),
            });

        // The canonical contact already has an existing CrmAccountContactRef in CRM
        var existingAccount = new CrmAccountContactRef
        {
            Id = existingAccountId,
            TenantId = _tenantId,
            CanonicalContactId = orgContactId,
            ContactTypeSnapshot = ContactTypeSnapshot.Organization,
        };
        _accountContactRefRepository
            .GetByContactIdAsync(orgContactId, Arg.Any<CancellationToken>())
            .Returns(existingAccount);

        _correlationRepository
            .ExistsAsync(
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        // Attempt 1: Simulate SaveChangesAsync failure after external contact or validation succeeds
        var callCount = 0;
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                callCount++;
                if (callCount == 1)
                {
                    throw new InvalidOperationException(
                        "Simulated transient database exception during attempt 1 save"
                    );
                }
                return Task.FromResult(1);
            });

        var handler = CreateConvertHandler();
        var command = new ConvertLeadToOpportunityCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OpportunityTitle: "Al-Ahly Commercial Deal",
            EstimatedAmount: 500000m,
            CurrencyCode: "USD",
            TargetStageKey: "default.discovery",
            TargetCloseDate: DateTime.UtcNow.AddMonths(2),
            DealKind: DealKind.NewBusiness,
            DirectCreateRationale: "Recovery verification",
            ExpectedRowVersion: "",
            IdempotencyKey: idempotencyKey
        );

        // Act 1: First attempt throws SaveChanges failure
        var attempt1 = async () => await handler.Handle(command, CancellationToken.None);
        await attempt1
            .Should()
            .ThrowAsync<InvalidOperationException>()
            .WithMessage("*Simulated transient database exception*");

        // Clear mock calls to strictly verify what attempt 2 creates during retry
        _opportunityRepository.ClearReceivedCalls();
        _accountContactRefRepository.ClearReceivedCalls();
        _personContactRefRepository.ClearReceivedCalls();
        _correlationRepository.ClearReceivedCalls();
        _idempotencyStore.ClearReceivedCalls();

        // Act 2: Retry with the same Idempotency-Key
        var result2 = await handler.Handle(command, CancellationToken.None);

        // Assert
        result2.IsSuccess.Should().BeTrue();
        result2.Value.Opportunity.CanonicalContactId.Should().Be("enc_" + orgContactId.ToString("N"));
        result2.Value.Lead.Status.Should().Be(LeadStatus.Converted);

        // Verify canonical account was reused and NOT duplicated
        await _accountContactRefRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<CrmAccountContactRef>(), Arg.Any<CancellationToken>());

        // Verify exactly 1 opportunity was added during retry attempt
        await _opportunityRepository
            .Received(1)
            .AddAsync(
                Arg.Is<CrmOpportunity>(o =>
                    o.CanonicalContactId == orgContactId && o.AccountId == existingAccountId
                ),
                Arg.Any<CancellationToken>()
            );

        // Verify exactly 1 correlation was recorded
        await _correlationRepository
            .Received(1)
            .AddAsync(
                Arg.Is<CrmContactOperationCorrelation>(c =>
                    c.CrmEntityType == "crm.opportunity"
                    && c.CanonicalContactId == orgContactId
                    && c.CorrelationKind == "OpportunityContactLink"
                ),
                Arg.Any<CancellationToken>()
            );

        // Verify idempotency receipt was added with 201 Created
        _idempotencyStore
            .Received(1)
            .AddReceipt(
                Arg.Is<CrmIdempotencyReceipt>(r =>
                    r.OperationKey == "crm.leads.convert"
                    && r.TargetEntityId == leadId
                    && r.StatusCode == 201
                )
            );

        // SaveChangesAsync was invoked twice total (attempt 1 failed, attempt 2 succeeded)
        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConvertLead_WhenUnlinkedWithCompanyAndContact_ShouldAutoProvisionContactsAndLinkOpportunity()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var generatedOrgContactId = Guid.NewGuid();
        var generatedPersonContactId = Guid.NewGuid();

        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Qiddiya Stadium Deal",
            CompanyName = "Qiddiya Sports Group",
            FirstName = "Faisal",
            LastName = "Al-Saud",
            Email = "faisal@qiddiya.example",
            Phone = "+966501112233",
            Status = LeadStatus.Qualified,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);
        _contactWriteFacade
            .EnsureOrganizationContactAsync(
                "Qiddiya Sports Group",
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(generatedOrgContactId);
        _contactWriteFacade
            .EnsurePersonContactAsync("Faisal Al-Saud", null, Arg.Any<CancellationToken>())
            .Returns(generatedPersonContactId);

        var handler = CreateConvertHandler();
        var command = new ConvertLeadToOpportunityCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OpportunityTitle: "Qiddiya Stadium Commercial Partnership",
            EstimatedAmount: 250000m,
            CurrencyCode: "SAR",
            TargetStageKey: "default.proposal",
            TargetCloseDate: DateTime.UtcNow.AddDays(45),
            DealKind: DealKind.NewBusiness,
            DirectCreateRationale: "Converted from qualified lead",
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_convert_autoprovision_contact"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        lead.OrganizationContactId.Should().Be(generatedOrgContactId);
        lead.PersonContactId.Should().Be(generatedPersonContactId);
        lead.VerifiedContactId.Should().Be(generatedOrgContactId);
        result.Value.Opportunity.CanonicalContactId.Should().Be("enc_" + generatedOrgContactId.ToString("N"));
        result.Value.Opportunity.AccountId.Should().NotBeNullOrEmpty();

        await _contactWriteFacade
            .Received(1)
            .EnsureOrganizationContactAsync(
                "Qiddiya Sports Group",
                null,
                Arg.Any<CancellationToken>()
            );
        await _contactWriteFacade
            .Received(1)
            .EnsurePersonContactAsync("Faisal Al-Saud", null, Arg.Any<CancellationToken>());
        await _contactWriteFacade
            .Received(1)
            .EnsureRelationshipAsync(
                generatedPersonContactId,
                generatedOrgContactId,
                "PrimaryContact",
                Arg.Any<CancellationToken>()
            );
        await _accountContactRefRepository
            .Received(1)
            .AddAsync(
                Arg.Is<CrmAccountContactRef>(a =>
                    a.CanonicalContactId == generatedOrgContactId && a.TenantId == _tenantId
                ),
                Arg.Any<CancellationToken>()
            );
        await _personContactRefRepository
            .Received(1)
            .AddAsync(
                Arg.Is<CrmPersonContactRef>(c =>
                    c.PersonContactId == generatedPersonContactId && c.TenantId == _tenantId
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task RevertConvertedLead_WhenLinkedDealIsInInitialStageAndUnprogressed_ShouldSoftDeleteDealAndRevertLeadToQualified()
    {
        // Arrange
        _currentUser.HasPermission("crm.opportunities.reopen").Returns(true);
        var leadId = Guid.NewGuid();
        var oppId = Guid.NewGuid();
        var rowVersion = Guid.NewGuid().ToByteArray();

        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Reversible Converted Lead",
            Status = LeadStatus.Converted,
            ConvertedOpportunityId = oppId,
            ConvertedAtUtc = DateTime.UtcNow.AddMinutes(-10),
            RowVersion = rowVersion,
        };

        var unprogressedOpp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            LeadId = leadId,
            Title = "Initial Discovery Deal",
            StageKey = "default.discovery",
            StageLabelEnSnapshot = "Discovery",
            Status = OpportunityStatus.Open,
            IsDeleted = false,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);
        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(unprogressedOpp);
        _opportunityRepository
            .GetStageHistoryAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(
                new List<CrmOpportunityStageHistory>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        OpportunityId = oppId,
                        ToStageKey = "default.discovery",
                        TransitionKind = OpportunityStageTransitionKind.Created,
                    },
                }
            );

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

        var command = new UpdateLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            TargetStatus: LeadStatus.Qualified,
            ExpectedRowVersion: Convert.ToBase64String(rowVersion),
            IdempotencyKey: "idem_revert_converted_unprogressed"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(LeadStatus.Qualified);
        result.Value.ConvertedOpportunityId.Should().BeNull();
        lead.Status.Should().Be(LeadStatus.Qualified);
        lead.ConvertedOpportunityId.Should().BeNull();
        lead.ConvertedAtUtc.Should().BeNull();
        unprogressedOpp.IsDeleted.Should().BeTrue();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RevertConvertedLead_WhenLinkedDealHasProgressedInPipeline_ShouldBlockRollbackWithConflict()
    {
        // Arrange
        _currentUser.HasPermission("crm.opportunities.reopen").Returns(true);
        var leadId = Guid.NewGuid();
        var oppId = Guid.NewGuid();
        var rowVersion = Guid.NewGuid().ToByteArray();

        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Progressed Deal Lead",
            Status = LeadStatus.Converted,
            ConvertedOpportunityId = oppId,
            ConvertedAtUtc = DateTime.UtcNow.AddHours(-2),
            RowVersion = rowVersion,
        };

        var progressedOpp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            LeadId = leadId,
            Title = "Progressed Proposal Deal",
            StageKey = "default.proposal",
            StageLabelEnSnapshot = "Proposal",
            Status = OpportunityStatus.Open,
            IsDeleted = false,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);
        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(progressedOpp);
        _opportunityRepository
            .GetStageHistoryAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(
                new List<CrmOpportunityStageHistory>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        OpportunityId = oppId,
                        ToStageKey = "default.discovery",
                        TransitionKind = OpportunityStageTransitionKind.Created,
                    },
                    new()
                    {
                        Id = Guid.NewGuid(),
                        OpportunityId = oppId,
                        FromStageKey = "default.discovery",
                        ToStageKey = "default.proposal",
                        TransitionKind = OpportunityStageTransitionKind.OverrideSkipForward,
                    },
                }
            );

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

        var command = new UpdateLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            TargetStatus: LeadStatus.Qualified,
            ExpectedRowVersion: Convert.ToBase64String(rowVersion),
            IdempotencyKey: "idem_revert_converted_progressed"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_LEAD_CONVERTED_DEAL_PROGRESSED");
        result.Error.Message.Should().Contain("Progressed Proposal Deal");
        result.Error.Message.Should().Contain("Proposal");
        lead.Status.Should().Be(LeadStatus.Converted);
        lead.ConvertedOpportunityId.Should().Be(oppId);
        progressedOpp.IsDeleted.Should().BeFalse();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task QualifyLead_WhenLeadWasDisqualified_ShouldAllowRequalificationAndClearDisqualificationFields()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Previously Disqualified Lead",
            Status = LeadStatus.Disqualified,
            QualificationDecision = QualificationDecision.Disqualified,
            DisqualificationReasonCode = "TIMING",
            DisqualificationReason = "Deferred to Q4",
            DisqualifiedAtUtc = DateTime.UtcNow.AddDays(-10),
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);

        var handler = new QualifyLeadCommandHandler(
            _leadRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new QualifyLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            Decision: QualificationDecision.Qualified,
            DisqualificationReasonCode: null,
            DisqualificationReason: null,
            QualificationNotes: "Q4 budget approved — re-qualified",
            ExpectedRowVersion: "",
            IdempotencyKey: "idem_requalify_disqualified"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        lead.Status.Should().Be(LeadStatus.Qualified);
        lead.QualificationDecision.Should().Be(QualificationDecision.Qualified);
        lead.DisqualificationReasonCode.Should().BeNull();
        lead.DisqualificationReason.Should().BeNull();
        lead.DisqualifiedAtUtc.Should().BeNull();
        lead.QualificationNotes.Should().Be("Q4 budget approved — re-qualified");
    }

    [Fact]
    public async Task RevertConvertedLead_AfterLinkedDealWasProgressedAndRolledBackToInitialDiscoveryStage_ShouldAllowRevertAndSoftDeleteDeal()
    {
        _currentUser.HasPermission("crm.opportunities.reopen").Returns(true);
        var leadId = Guid.NewGuid();
        var oppId = Guid.NewGuid();
        var rowVersion = Guid.NewGuid().ToByteArray();

        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Deal Rolled Back To Discovery Lead",
            Status = LeadStatus.Converted,
            ConvertedOpportunityId = oppId,
            ConvertedAtUtc = DateTime.UtcNow.AddHours(-1),
            RowVersion = rowVersion,
        };

        var rolledBackOpp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            LeadId = leadId,
            Title = "Deal Returned To Discovery",
            StageKey = "default.discovery",
            StageLabelEnSnapshot = "Discovery",
            Status = OpportunityStatus.Open,
            IsDeleted = false,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);
        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(rolledBackOpp);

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

        var command = new UpdateLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            TargetStatus: LeadStatus.Qualified,
            ExpectedRowVersion: Convert.ToBase64String(rowVersion),
            IdempotencyKey: "idem_revert_after_deal_rollback"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        lead.Status.Should().Be(LeadStatus.Qualified);
        lead.ConvertedOpportunityId.Should().BeNull();
        rolledBackOpp.IsDeleted.Should().BeTrue();
    }

    [Fact]
    public async Task ConvertLead_WithUnknownTargetStageKey_ShouldFailValidationInsteadOfSilentFallback()
    {
        var leadId = Guid.NewGuid();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Qualified Lead With Invalid Stage Target",
            Status = LeadStatus.Qualified,
            VerifiedContactId = Guid.NewGuid(),
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);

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
            _restrictedFieldsResolver,
            _contactWriteFacade
        );

        var command = new ConvertLeadToOpportunityCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OpportunityTitle: "Invalid Stage Deal",
            EstimatedAmount: 45000m,
            CurrencyCode: "SAR",
            TargetStageKey: "bogus.unknown_stage",
            TargetCloseDate: null,
            DealKind: DealKind.NewBusiness,
            DirectCreateRationale: null,
            ExpectedRowVersion: Convert.ToBase64String(lead.RowVersion),
            IdempotencyKey: "idem_convert_unknown_stage"
        );

        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_VALIDATION_FAILED");
        result.Error.Message.Should().Contain("bogus.unknown_stage");
    }

    [Theory]
    [InlineData(LeadStatus.Converted)]
    [InlineData(LeadStatus.Disqualified)]
    public async Task UpdateLead_WithTerminalTargetStatus_ShouldRejectBypassWithValidationError(
        LeadStatus terminalTarget
    )
    {
        var leadId = Guid.NewGuid();
        var rowVersion = Guid.NewGuid().ToByteArray();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Working Lead Bypassing Endpoint",
            Status = LeadStatus.Working,
            RowVersion = rowVersion,
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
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

        var command = new UpdateLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            TargetStatus: terminalTarget,
            ExpectedRowVersion: Convert.ToBase64String(rowVersion),
            IdempotencyKey: "idem_update_terminal_bypass_" + terminalTarget
        );

        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_VALIDATION_FAILED");
        lead.Status.Should().Be(LeadStatus.Working);
    }

    [Fact]
    public async Task UpdateLead_WithNegativeEstimatedValue_ShouldRejectWithValidationError()
    {
        var leadId = Guid.NewGuid();
        var rowVersion = Guid.NewGuid().ToByteArray();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Negative Value Attack Lead",
            Status = LeadStatus.Working,
            EstimatedValue = 50000m,
            RowVersion = rowVersion,
        };

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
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

        var command = new UpdateLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            EstimatedValue: -100m,
            ExpectedRowVersion: Convert.ToBase64String(rowVersion),
            IdempotencyKey: "idem_update_neg_val"
        );

        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_VALIDATION_FAILED");
        lead.EstimatedValue.Should().Be(50000m);
    }

    [Fact]
    public async Task ConvertLead_CommittedConversionDecrementsLeadQuotaOnce_AndReplayDoesNotDoubleDecrement()
    {
        var leadId = Guid.NewGuid();
        var canonicalContactId = Guid.NewGuid();
        var rowVersion = Guid.NewGuid().ToByteArray();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            Title = "Quota Reconciled Lead",
            CompanyName = "Ahly Ventures",
            FirstName = "Omar",
            LastName = "Fadel",
            Status = LeadStatus.Qualified,
            VerifiedContactId = canonicalContactId,
            RowVersion = rowVersion,
        };

        var quotaCounter = Substitute.For<IQuotaCounterService>();
        var savedReceipts = new Dictionary<string, CrmIdempotencyReceipt>();
        CrmOpportunity? persistedOpp = null;

        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);
        _leadRepository.GetByIdAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);
        _opportunityRepository
            .When(r => r.AddAsync(Arg.Any<CrmOpportunity>(), Arg.Any<CancellationToken>()))
            .Do(ci => persistedOpp = ci.Arg<CrmOpportunity>());
        _opportunityRepository
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(_ => persistedOpp);

        _idempotencyStore
            .GetReceiptAsync(
                _tenantId,
                "crm.leads.convert",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                savedReceipts.TryGetValue(ci.ArgAt<string>(2), out var receipt) ? receipt : null
            );
        _idempotencyStore
            .When(s => s.AddReceipt(Arg.Any<CrmIdempotencyReceipt>()))
            .Do(ci =>
            {
                var r = ci.Arg<CrmIdempotencyReceipt>();
                savedReceipts[r.IdempotencyKeyHash] = r;
            });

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
            _restrictedFieldsResolver,
            _contactWriteFacade,
            governanceDependencies: new global::CRM.Application.Services.CrmStageGovernanceDependencies(
                quotaCounterService: quotaCounter
            )
        );

        var command = new ConvertLeadToOpportunityCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OpportunityTitle: "Enterprise Club Deal",
            EstimatedAmount: 100000m,
            CurrencyCode: "EGP",
            TargetStageKey: null,
            TargetCloseDate: null,
            DealKind: DealKind.NewBusiness,
            DirectCreateRationale: null,
            ExpectedRowVersion: Convert.ToBase64String(rowVersion),
            IdempotencyKey: "idem_convert_quota_once"
        );

        var firstResult = await handler.Handle(command, CancellationToken.None);
        firstResult.IsSuccess.Should().BeTrue();
        lead.Status.Should().Be(LeadStatus.Converted);

        var replayResult = await handler.Handle(command, CancellationToken.None);
        replayResult.IsSuccess.Should().BeTrue();

        await quotaCounter
            .Received(1)
            .DecrementUsedAsync(
                _tenantId,
                QuotaResourceTypes.CrmLead,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task MoveLeadStage_RevertingConvertedToTodoAndReConverting_BalancesLeadQuotaUsage()
    {
        var leadPipelineId = Guid.NewGuid();
        var oppId = Guid.NewGuid();
        var leadId = Guid.NewGuid();
        var leadPipeline = new CrmPipeline
        {
            Id = leadPipelineId,
            TenantId = _tenantId,
            Key = "lead",
            NameEn = "Lead Pipeline",
            NameAr = "مسار العملاء",
            IsActive = true,
            IsDefault = true,
            Stages = new List<CrmPipelineStage>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    PipelineId = leadPipelineId,
                    StageKey = "lead.new",
                    LabelEn = "New",
                    LabelAr = "جديد",
                    SortOrder = 10,
                    StatusCategory = "todo",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    PipelineId = leadPipelineId,
                    StageKey = "lead.converted",
                    LabelEn = "Converted",
                    LabelAr = "محول",
                    SortOrder = 30,
                    StatusCategory = "done",
                    TriggerDealConversion = true,
                },
            },
        };

        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            PipelineId = leadPipelineId,
            Title = "Stage Toggle Quota Lead",
            StageKey = "lead.converted",
            Status = LeadStatus.Converted,
            ConvertedOpportunityId = oppId,
            VerifiedContactId = Guid.NewGuid(),
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        var quotaCounter = Substitute.For<IQuotaCounterService>();
        quotaCounter
            .TryReserveSlotAsync(
                _tenantId,
                QuotaResourceTypes.CrmLead,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _leadRepository
            .GetByIdWithTrackingAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(lead);
        _leadRepository.GetByIdAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);
        _pipelineRepository
            .GetByIdWithStagesAsync(leadPipelineId, Arg.Any<CancellationToken>())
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
            opportunityRepository: _opportunityRepository,
            governanceDependencies: new global::CRM.Application.Services.CrmStageGovernanceDependencies(
                quotaCounterService: quotaCounter
            )
        );

        // Revert Converted -> todo stage (reserves + confirms slot; never unconditional increment)
        var revertResult = await handler.Handle(
            new MoveLeadStageCommand(
                LeadId: "enc_" + leadId.ToString("N"),
                TargetStageKey: "lead.new",
                ExpectedRowVersion: Convert.ToBase64String(lead.RowVersion)
            ),
            CancellationToken.None
        );
        revertResult.IsSuccess.Should().BeTrue();
        lead.Status.Should().Be(LeadStatus.New);

        // Move back forward todo -> Converted (re-releases the counted slot)
        var reconvertResult = await handler.Handle(
            new MoveLeadStageCommand(
                LeadId: "enc_" + leadId.ToString("N"),
                TargetStageKey: "lead.converted",
                ExpectedRowVersion: Convert.ToBase64String(lead.RowVersion)
            ),
            CancellationToken.None
        );
        reconvertResult.IsSuccess.Should().BeTrue();
        lead.Status.Should().Be(LeadStatus.Converted);

        await quotaCounter
            .Received(1)
            .TryReserveSlotAsync(
                _tenantId,
                QuotaResourceTypes.CrmLead,
                Arg.Any<CancellationToken>()
            );
        await quotaCounter
            .Received(1)
            .ConfirmReservationAsync(
                _tenantId,
                QuotaResourceTypes.CrmLead,
                Arg.Any<CancellationToken>()
            );
        await quotaCounter
            .DidNotReceive()
            .IncrementUsedAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await quotaCounter
            .Received(1)
            .DecrementUsedAsync(
                _tenantId,
                QuotaResourceTypes.CrmLead,
                Arg.Any<CancellationToken>()
            );
    }

    #endregion
}
