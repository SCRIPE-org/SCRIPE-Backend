using System.Text.Json;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Pipelines.Commands;
using CRM.Application.Pipelines.Common;
using CRM.Application.Pipelines.DTOs;
using CRM.Application.Pipelines.Queries;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using FluentValidation.TestHelper;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests;

public class CrmDefaultPipelineAdministrationTests
{
    private readonly ICrmPipelineRepository _pipelineRepository = Substitute.For<ICrmPipelineRepository>();
    private readonly ICrmOpportunityRepository _opportunityRepository = Substitute.For<ICrmOpportunityRepository>();
    private readonly ICRMUnitOfWork _unitOfWork = Substitute.For<ICRMUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();

    public CrmDefaultPipelineAdministrationTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.Id.Returns(_userId);
        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.HasPermission("crm.pipelines.read").Returns(true);
        _currentUser.HasPermission("crm.pipelines.manage").Returns(true);

        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(callInfo => "enc_" + callInfo.Arg<Guid>().ToString("N"));
    }

    private CrmPipeline CreateSamplePipeline()
    {
        var pipelineId = Guid.NewGuid();
        var pipeline = new CrmPipeline
        {
            Id = pipelineId,
            TenantId = _tenantId,
            Key = "default",
            NameEn = "Standard Commercial Pipeline",
            NameAr = "مسار الصفقات القياسي",
            Version = 1
        };

        pipeline.Stages = new List<CrmPipelineStage>
        {
            new() { Id = Guid.NewGuid(), TenantId = _tenantId, PipelineId = pipelineId, StageKey = DefaultStageKeys.Discovery, SortOrder = 1, LabelEn = "Discovery", LabelAr = "الاستكشاف", ProbabilityPercent = null },
            new() { Id = Guid.NewGuid(), TenantId = _tenantId, PipelineId = pipelineId, StageKey = DefaultStageKeys.Qualification, SortOrder = 2, LabelEn = "Qualification", LabelAr = "التأهيل", ProbabilityPercent = null },
            new() { Id = Guid.NewGuid(), TenantId = _tenantId, PipelineId = pipelineId, StageKey = DefaultStageKeys.SolutionFit, SortOrder = 3, LabelEn = "Solution Fit", LabelAr = "ملاءمة الحل", ProbabilityPercent = null },
            new() { Id = Guid.NewGuid(), TenantId = _tenantId, PipelineId = pipelineId, StageKey = DefaultStageKeys.Proposal, SortOrder = 4, LabelEn = "Proposal", LabelAr = "تقديم العرض", ProbabilityPercent = null },
            new() { Id = Guid.NewGuid(), TenantId = _tenantId, PipelineId = pipelineId, StageKey = DefaultStageKeys.Negotiation, SortOrder = 5, LabelEn = "Negotiation", LabelAr = "التفاوض", ProbabilityPercent = null }
        };

        return pipeline;
    }

    // ==========================================
    // GET DEFAULT PIPELINE TESTS
    // ==========================================

    [Fact]
    public async Task GetDefaultPipeline_ShouldReturnFiveCanonicalStagesInSortOrder()
    {
        // Arrange
        var pipeline = CreateSamplePipeline();
        _pipelineRepository.GetDefaultPipelineAsync(Arg.Any<CancellationToken>()).Returns(pipeline);

        var handler = new GetDefaultPipelineQueryHandler(_pipelineRepository, _currentUser, _idEncryption);

        // Act
        var result = await handler.Handle(new GetDefaultPipelineQuery(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Code.Should().Be("default");
        result.Value.Stages.Should().HaveCount(5);

        // Verify ordering: 1..5
        var stages = result.Value.Stages;
        stages[0].StageKey.Should().Be(DefaultStageKeys.Discovery);
        stages[0].RequiresVerifiedParty.Should().BeFalse();

        stages[1].StageKey.Should().Be(DefaultStageKeys.Qualification);
        stages[1].RequiresVerifiedParty.Should().BeFalse();

        stages[2].StageKey.Should().Be(DefaultStageKeys.SolutionFit);
        stages[2].RequiresVerifiedParty.Should().BeFalse();

        stages[3].StageKey.Should().Be(DefaultStageKeys.Proposal);
        stages[3].RequiresVerifiedParty.Should().BeTrue();

        stages[4].StageKey.Should().Be(DefaultStageKeys.Negotiation);
        stages[4].RequiresVerifiedParty.Should().BeTrue();
    }

    [Fact]
    public async Task GetDefaultPipeline_WithoutReadPermission_ShouldReturnForbidden()
    {
        // Arrange
        _currentUser.HasPermission("crm.pipelines.read").Returns(false);
        _currentUser.IsSystemProtectedAdmin.Returns(false);

        var handler = new GetDefaultPipelineQueryHandler(_pipelineRepository, _currentUser, _idEncryption);

        // Act
        var result = await handler.Handle(new GetDefaultPipelineQuery(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_FORBIDDEN");
    }

    [Fact]
    public async Task GetDefaultPipeline_AsSystemProtectedAdmin_ShouldSucceedWithoutExplicitPermission()
    {
        // Arrange
        _currentUser.HasPermission("crm.pipelines.read").Returns(false);
        _currentUser.IsSystemProtectedAdmin.Returns(true);

        var pipeline = CreateSamplePipeline();
        _pipelineRepository.GetDefaultPipelineAsync(Arg.Any<CancellationToken>()).Returns(pipeline);

        var handler = new GetDefaultPipelineQueryHandler(_pipelineRepository, _currentUser, _idEncryption);

        // Act
        var result = await handler.Handle(new GetDefaultPipelineQuery(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    // ==========================================
    // VALIDATOR TESTS
    // ==========================================

    [Fact]
    public void Validator_WithValidPipelineUpdate_ShouldPass()
    {
        // Arrange
        var validator = new UpdateDefaultPipelineCommandValidator();
        var command = new UpdateDefaultPipelineCommand(
            NameEn: "Enterprise Sales Pipeline",
            NameAr: "مسار مبيعات المؤسسات",
            Stages: new List<UpdatePipelineStageItemDto>
            {
                new(DefaultStageKeys.Discovery, 1, "Discovery", "الاستكشاف", null, new[] { "estimatedAmount" }),
                new(DefaultStageKeys.Qualification, 2, "Qualification", "التأهيل", 20, null),
                new(DefaultStageKeys.SolutionFit, 3, "Solution Fit", "ملاءمة الحل", 40, new[] { "solutionFitConfirmed" }),
                new(DefaultStageKeys.Proposal, 4, "Proposal", "تقديم العرض", 60, new[] { "partyId" }),
                new(DefaultStageKeys.Negotiation, 5, "Negotiation", "التفاوض", 80, null)
            },
            ExpectedRowVersion: Convert.ToBase64String(Guid.NewGuid().ToByteArray())
        );

        // Act
        var result = validator.TestValidate(command);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validator_WithMissingCanonicalStage_ShouldFailWithStageSetImmutable()
    {
        // Arrange: omit Proposal
        var validator = new UpdateDefaultPipelineCommandValidator();
        var command = new UpdateDefaultPipelineCommand(
            NameEn: "Invalid Pipeline",
            NameAr: null,
            Stages: new List<UpdatePipelineStageItemDto>
            {
                new(DefaultStageKeys.Discovery, 1, "Discovery", null, null, null),
                new(DefaultStageKeys.Qualification, 2, "Qualification", null, null, null),
                new(DefaultStageKeys.SolutionFit, 3, "Solution Fit", null, null, null),
                new("custom.custom_stage", 4, "Custom", null, null, null),
                new(DefaultStageKeys.Negotiation, 5, "Negotiation", null, null, null)
            },
            ExpectedRowVersion: "3q2+7w8QERITFBUWFxgZGh=="
        );

        // Act
        var result = validator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Stages)
            .WithErrorCode("CRM_PIPELINE_STAGE_SET_IMMUTABLE");
    }

    [Fact]
    public void Validator_WithDuplicateStageKey_ShouldFailWithStageSetImmutable()
    {
        // Arrange: duplicate Discovery
        var validator = new UpdateDefaultPipelineCommandValidator();
        var command = new UpdateDefaultPipelineCommand(
            NameEn: "Invalid Pipeline",
            NameAr: null,
            Stages: new List<UpdatePipelineStageItemDto>
            {
                new(DefaultStageKeys.Discovery, 1, "Discovery 1", null, null, null),
                new(DefaultStageKeys.Discovery, 2, "Discovery 2", null, null, null),
                new(DefaultStageKeys.SolutionFit, 3, "Solution Fit", null, null, null),
                new(DefaultStageKeys.Proposal, 4, "Proposal", null, null, null),
                new(DefaultStageKeys.Negotiation, 5, "Negotiation", null, null, null)
            },
            ExpectedRowVersion: "3q2+7w8QERITFBUWFxgZGh=="
        );

        // Act
        var result = validator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Stages)
            .WithErrorCode("CRM_PIPELINE_STAGE_SET_IMMUTABLE");
    }

    [Fact]
    public void Validator_WithNonContiguousSortOrders_ShouldFailWithStageSetImmutable()
    {
        // Arrange: orders 1, 2, 3, 4, 6 (missing 5)
        var validator = new UpdateDefaultPipelineCommandValidator();
        var command = new UpdateDefaultPipelineCommand(
            NameEn: "Invalid Pipeline",
            NameAr: null,
            Stages: new List<UpdatePipelineStageItemDto>
            {
                new(DefaultStageKeys.Discovery, 1, "Discovery", null, null, null),
                new(DefaultStageKeys.Qualification, 2, "Qualification", null, null, null),
                new(DefaultStageKeys.SolutionFit, 3, "Solution Fit", null, null, null),
                new(DefaultStageKeys.Proposal, 4, "Proposal", null, null, null),
                new(DefaultStageKeys.Negotiation, 6, "Negotiation", null, null, null)
            },
            ExpectedRowVersion: "3q2+7w8QERITFBUWFxgZGh=="
        );

        // Act
        var result = validator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Stages)
            .WithErrorCode("CRM_PIPELINE_STAGE_SET_IMMUTABLE");
    }

    [Fact]
    public void Validator_WhenAllEarlyStagesOrderedAfterProposal_ShouldFailWithStageSetImmutable()
    {
        // Arrange: Proposal is sort order 1, all others 2..5
        var validator = new UpdateDefaultPipelineCommandValidator();
        var command = new UpdateDefaultPipelineCommand(
            NameEn: "Invalid Pipeline",
            NameAr: null,
            Stages: new List<UpdatePipelineStageItemDto>
            {
                new(DefaultStageKeys.Proposal, 1, "Proposal", null, null, null),
                new(DefaultStageKeys.Discovery, 2, "Discovery", null, null, null),
                new(DefaultStageKeys.Qualification, 3, "Qualification", null, null, null),
                new(DefaultStageKeys.SolutionFit, 4, "Solution Fit", null, null, null),
                new(DefaultStageKeys.Negotiation, 5, "Negotiation", null, null, null)
            },
            ExpectedRowVersion: "3q2+7w8QERITFBUWFxgZGh=="
        );

        // Act
        var result = validator.TestValidate(command);

        // Assert: Early stages must retain sort order prior to proposal
        result.ShouldHaveValidationErrorFor(x => x.Stages)
            .WithErrorCode("CRM_PIPELINE_STAGE_SET_IMMUTABLE");
    }

    [Fact]
    public void Validator_WithInvalidRequiredExitField_ShouldFailWithValidationFailed()
    {
        // Arrange: unpermitted field "creditCardNumber"
        var validator = new UpdateDefaultPipelineCommandValidator();
        var command = new UpdateDefaultPipelineCommand(
            NameEn: "Valid Pipeline Name",
            NameAr: null,
            Stages: new List<UpdatePipelineStageItemDto>
            {
                new(DefaultStageKeys.Discovery, 1, "Discovery", null, null, new[] { "creditCardNumber" }),
                new(DefaultStageKeys.Qualification, 2, "Qualification", null, null, null),
                new(DefaultStageKeys.SolutionFit, 3, "Solution Fit", null, null, null),
                new(DefaultStageKeys.Proposal, 4, "Proposal", null, null, null),
                new(DefaultStageKeys.Negotiation, 5, "Negotiation", null, null, null)
            },
            ExpectedRowVersion: "3q2+7w8QERITFBUWFxgZGh=="
        );

        // Act
        var result = validator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor("Stages[0].RequiredExitFields")
            .WithErrorCode("CRM_VALIDATION_FAILED");
    }

    [Theory]
    [InlineData(-10)]
    [InlineData(101)]
    public void Validator_WithOutOfRangeProbability_ShouldFailWithValidationFailed(int invalidProb)
    {
        var validator = new UpdateDefaultPipelineCommandValidator();
        var command = new UpdateDefaultPipelineCommand(
            NameEn: "Valid Pipeline Name",
            NameAr: null,
            Stages: new List<UpdatePipelineStageItemDto>
            {
                new(DefaultStageKeys.Discovery, 1, "Discovery", null, invalidProb, null),
                new(DefaultStageKeys.Qualification, 2, "Qualification", null, null, null),
                new(DefaultStageKeys.SolutionFit, 3, "Solution Fit", null, null, null),
                new(DefaultStageKeys.Proposal, 4, "Proposal", null, null, null),
                new(DefaultStageKeys.Negotiation, 5, "Negotiation", null, null, null)
            },
            ExpectedRowVersion: "3q2+7w8QERITFBUWFxgZGh=="
        );

        // Act
        var result = validator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor("Stages[0].ProbabilityPercent")
            .WithErrorCode("CRM_VALIDATION_FAILED");
    }

    // ==========================================
    // COMMAND HANDLER TESTS
    // ==========================================

    [Fact]
    public async Task UpdateDefaultPipeline_WithoutManagePermission_ShouldReturnForbidden()
    {
        // Arrange
        _currentUser.HasPermission("crm.pipelines.manage").Returns(false);
        _currentUser.IsSystemProtectedAdmin.Returns(false);

        var handler = new UpdateDefaultPipelineCommandHandler(
            _pipelineRepository,
            _opportunityRepository,
            _unitOfWork,
            _currentUser,
            _idEncryption
        );

        var command = new UpdateDefaultPipelineCommand(
            NameEn: "New Name",
            NameAr: null,
            Stages: new List<UpdatePipelineStageItemDto>
            {
                new(DefaultStageKeys.Discovery, 1, "Discovery", null, null, null),
                new(DefaultStageKeys.Qualification, 2, "Qualification", null, null, null),
                new(DefaultStageKeys.SolutionFit, 3, "Solution Fit", null, null, null),
                new(DefaultStageKeys.Proposal, 4, "Proposal", null, null, null),
                new(DefaultStageKeys.Negotiation, 5, "Negotiation", null, null, null)
            },
            ExpectedRowVersion: "3q2+7w8QERITFBUWFxgZGh=="
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_FORBIDDEN");
    }

    [Fact]
    public async Task UpdateDefaultPipeline_WithStaleRowVersion_ShouldReturnConflict()
    {
        // Arrange
        var pipeline = CreateSamplePipeline();
        _pipelineRepository.GetDefaultPipelineAsync(Arg.Any<CancellationToken>()).Returns(pipeline);

        var handler = new UpdateDefaultPipelineCommandHandler(
            _pipelineRepository,
            _opportunityRepository,
            _unitOfWork,
            _currentUser,
            _idEncryption
        );

        var command = new UpdateDefaultPipelineCommand(
            NameEn: "New Name",
            NameAr: null,
            Stages: new List<UpdatePipelineStageItemDto>
            {
                new(DefaultStageKeys.Discovery, 1, "Discovery", null, null, null),
                new(DefaultStageKeys.Qualification, 2, "Qualification", null, null, null),
                new(DefaultStageKeys.SolutionFit, 3, "Solution Fit", null, null, null),
                new(DefaultStageKeys.Proposal, 4, "Proposal", null, null, null),
                new(DefaultStageKeys.Negotiation, 5, "Negotiation", null, null, null)
            },
            ExpectedRowVersion: Convert.ToBase64String(Guid.NewGuid().ToByteArray()) // Mismatching token!
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_CONCURRENCY_CONFLICT");
    }

    [Fact]
    public async Task UpdateDefaultPipeline_WhenReorderPutsOpenUnlinkedDealInOrAfterProposal_ShouldRejectWith422PartyRequiredOnReorder()
    {
        // Arrange
        var pipeline = CreateSamplePipeline();
        var currentPipelineRowVersion = Convert.ToBase64String(pipeline.RowVersion!);
        _pipelineRepository.GetDefaultPipelineAsync(Arg.Any<CancellationToken>()).Returns(pipeline);

        // Open unlinked deal currently on Qualification stage (order was 2)
        var unlinkedDeal = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Acme Large Deal",
            StageKey = DefaultStageKeys.Qualification,
            PartyId = null,
            Status = OpportunityStatus.Open
        };
        _opportunityRepository.GetOpenWithoutPartyAsync(Arg.Any<CancellationToken>())
            .Returns(new List<CrmOpportunity> { unlinkedDeal });

        var handler = new UpdateDefaultPipelineCommandHandler(
            _pipelineRepository,
            _opportunityRepository,
            _unitOfWork,
            _currentUser,
            _idEncryption
        );

        // Reorder: Qualification is moved to SortOrder 4, while Proposal is moved to SortOrder 3!
        // Now Qualification (4) >= Proposal (3), placing unlinked deal in/after proposal gate!
        var command = new UpdateDefaultPipelineCommand(
            NameEn: "New Name",
            NameAr: null,
            Stages: new List<UpdatePipelineStageItemDto>
            {
                new(DefaultStageKeys.Discovery, 1, "Discovery", null, null, null),
                new(DefaultStageKeys.SolutionFit, 2, "Solution Fit", null, null, null),
                new(DefaultStageKeys.Proposal, 3, "Proposal", null, null, null),
                new(DefaultStageKeys.Qualification, 4, "Qualification", null, null, null), // >= Proposal SortOrder!
                new(DefaultStageKeys.Negotiation, 5, "Negotiation", null, null, null)
            },
            ExpectedRowVersion: currentPipelineRowVersion
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_OPPORTUNITY_PARTY_REQUIRED_ON_REORDER");
        result.Error.Message.Should().Contain("Acme Large Deal");
    }

    [Fact]
    public async Task UpdateDefaultPipeline_WhenOpenUnlinkedDealStaysBeforeProposal_ShouldSucceed()
    {
        // Arrange
        var pipeline = CreateSamplePipeline();
        var currentPipelineRowVersion = Convert.ToBase64String(pipeline.RowVersion!);
        _pipelineRepository.GetDefaultPipelineAsync(Arg.Any<CancellationToken>()).Returns(pipeline);

        // Open unlinked deal on Discovery (order stays 1 < Proposal order 4)
        var unlinkedDeal = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Title = "Discovery Lead Deal",
            StageKey = DefaultStageKeys.Discovery,
            PartyId = null,
            Status = OpportunityStatus.Open
        };
        _opportunityRepository.GetOpenWithoutPartyAsync(Arg.Any<CancellationToken>())
            .Returns(new List<CrmOpportunity> { unlinkedDeal });

        var handler = new UpdateDefaultPipelineCommandHandler(
            _pipelineRepository,
            _opportunityRepository,
            _unitOfWork,
            _currentUser,
            _idEncryption
        );

        // Swap Qualification and SolutionFit (both are orders 2 and 3, both < Proposal order 4)
        var command = new UpdateDefaultPipelineCommand(
            NameEn: "Updated Commercial Pipeline",
            NameAr: "المسار المحدث",
            Stages: new List<UpdatePipelineStageItemDto>
            {
                new(DefaultStageKeys.Discovery, 1, "Initial Discovery", "الاستكشاف الأولي", null, null),
                new(DefaultStageKeys.SolutionFit, 2, "Technical Fit", "الملاءمة الفنية", 30, null),
                new(DefaultStageKeys.Qualification, 3, "Commercial Qualification", "التأهيل التجاري", 50, null),
                new(DefaultStageKeys.Proposal, 4, "Formal Proposal", "تقديم العرض الرسمي", 70, new[] { "partyId" }),
                new(DefaultStageKeys.Negotiation, 5, "Final Negotiation", "التفاوض النهائي", 90, null)
            },
            ExpectedRowVersion: currentPipelineRowVersion
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.NameEn.Should().Be("Updated Commercial Pipeline");
        result.Value.Version.Should().Be(2); // Incremented from 1 to 2
        // Two-phase flush: temporary negative offset to avoid unique constraint, then positive sort orders
        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
