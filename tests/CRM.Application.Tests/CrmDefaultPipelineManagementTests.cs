using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Commands.Opportunities;
using CRM.Application.Commands.Pipelines;
using CRM.Application.DTOs.Pipelines;
using CRM.Application.Queries.Pipelines;
using CRM.Domain.Constants;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using FluentValidation.TestHelper;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests;

public class CrmDefaultPipelineManagementTests
{
    private readonly ICrmPipelineRepository _pipelineRepository =
        Substitute.For<ICrmPipelineRepository>();
    private readonly ICrmOpportunityRepository _opportunityRepository =
        Substitute.For<ICrmOpportunityRepository>();
    private readonly ICRMUnitOfWork _unitOfWork = Substitute.For<ICRMUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();

    public CrmDefaultPipelineManagementTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.Id.Returns(_userId);
        _currentUser.IsSystemProtectedUser.Returns(false);
        _currentUser.HasPermission("crm.pipelines.read").Returns(true);
        _currentUser.HasPermission("crm.pipelines.manage").Returns(true);

        _idEncryption
            .Encrypt(Arg.Any<Guid>())
            .Returns(callInfo => "enc_" + callInfo.Arg<Guid>().ToString("N"));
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
            Version = 1,
        };

        pipeline.Stages = new List<CrmPipelineStage>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                PipelineId = pipelineId,
                StageKey = DefaultStageKeys.Discovery,
                SortOrder = 1,
                LabelEn = "Discovery",
                LabelAr = "الاستكشاف",
                ProbabilityPercent = null,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                PipelineId = pipelineId,
                StageKey = DefaultStageKeys.Qualification,
                SortOrder = 2,
                LabelEn = "Qualification",
                LabelAr = "التأهيل",
                ProbabilityPercent = null,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                PipelineId = pipelineId,
                StageKey = DefaultStageKeys.SolutionFit,
                SortOrder = 3,
                LabelEn = "Solution Fit",
                LabelAr = "ملاءمة الحل",
                ProbabilityPercent = null,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                PipelineId = pipelineId,
                StageKey = DefaultStageKeys.Proposal,
                SortOrder = 4,
                LabelEn = "Proposal",
                LabelAr = "تقديم العرض",
                ProbabilityPercent = null,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                PipelineId = pipelineId,
                StageKey = DefaultStageKeys.Negotiation,
                SortOrder = 5,
                LabelEn = "Negotiation",
                LabelAr = "التفاوض",
                ProbabilityPercent = null,
            },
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

        var handler = new GetDefaultPipelineQueryHandler(
            _pipelineRepository,
            _currentUser,
            _idEncryption
        );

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
        stages[0].RequiresVerifiedContact.Should().BeFalse();

        stages[1].StageKey.Should().Be(DefaultStageKeys.Qualification);
        stages[1].RequiresVerifiedContact.Should().BeFalse();

        stages[2].StageKey.Should().Be(DefaultStageKeys.SolutionFit);
        stages[2].RequiresVerifiedContact.Should().BeFalse();

        stages[3].StageKey.Should().Be(DefaultStageKeys.Proposal);
        stages[3].RequiresVerifiedContact.Should().BeTrue();

        stages[4].StageKey.Should().Be(DefaultStageKeys.Negotiation);
        stages[4].RequiresVerifiedContact.Should().BeTrue();
    }

    [Fact]
    public async Task GetDefaultPipeline_WithoutReadPermission_ShouldReturnForbidden()
    {
        // Arrange
        _currentUser.HasPermission("crm.pipelines.read").Returns(false);
        _currentUser.IsSystemProtectedUser.Returns(false);

        var handler = new GetDefaultPipelineQueryHandler(
            _pipelineRepository,
            _currentUser,
            _idEncryption
        );

        // Act
        var result = await handler.Handle(new GetDefaultPipelineQuery(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_FORBIDDEN");
    }

    [Fact]
    public async Task GetDefaultPipeline_AsSystemProtectedUser_ShouldSucceedWithoutExplicitPermission()
    {
        // Arrange
        _currentUser.HasPermission("crm.pipelines.read").Returns(false);
        _currentUser.IsSystemProtectedUser.Returns(true);

        var pipeline = CreateSamplePipeline();
        _pipelineRepository.GetDefaultPipelineAsync(Arg.Any<CancellationToken>()).Returns(pipeline);

        var handler = new GetDefaultPipelineQueryHandler(
            _pipelineRepository,
            _currentUser,
            _idEncryption
        );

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
                new(
                    DefaultStageKeys.Discovery,
                    1,
                    "Discovery",
                    "الاستكشاف",
                    null,
                    new[] { "estimatedAmount" }
                ),
                new(DefaultStageKeys.Qualification, 2, "Qualification", "التأهيل", 20, null),
                new(
                    DefaultStageKeys.SolutionFit,
                    3,
                    "Solution Fit",
                    "ملاءمة الحل",
                    40,
                    new[] { "solutionFitConfirmed" }
                ),
                new(
                    DefaultStageKeys.Proposal,
                    4,
                    "Proposal",
                    "تقديم العرض",
                    60,
                    new[] { "canonicalContactId" }
                ),
                new(DefaultStageKeys.Negotiation, 5, "Negotiation", "التفاوض", 80, null),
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
                new(DefaultStageKeys.Negotiation, 5, "Negotiation", null, null, null),
            },
            ExpectedRowVersion: "3q2+7w8QERITFBUWFxgZGh=="
        );

        // Act
        var result = validator.TestValidate(command);

        // Assert
        result
            .ShouldHaveValidationErrorFor(x => x.Stages)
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
                new(DefaultStageKeys.Negotiation, 5, "Negotiation", null, null, null),
            },
            ExpectedRowVersion: "3q2+7w8QERITFBUWFxgZGh=="
        );

        // Act
        var result = validator.TestValidate(command);

        // Assert
        result
            .ShouldHaveValidationErrorFor(x => x.Stages)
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
                new(DefaultStageKeys.Negotiation, 6, "Negotiation", null, null, null),
            },
            ExpectedRowVersion: "3q2+7w8QERITFBUWFxgZGh=="
        );

        // Act
        var result = validator.TestValidate(command);

        // Assert
        result
            .ShouldHaveValidationErrorFor(x => x.Stages)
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
                new(DefaultStageKeys.Negotiation, 5, "Negotiation", null, null, null),
            },
            ExpectedRowVersion: "3q2+7w8QERITFBUWFxgZGh=="
        );

        // Act
        var result = validator.TestValidate(command);

        // Assert: Early stages must retain sort order prior to proposal
        result
            .ShouldHaveValidationErrorFor(x => x.Stages)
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
                new(
                    DefaultStageKeys.Discovery,
                    1,
                    "Discovery",
                    null,
                    null,
                    new[] { "creditCardNumber" }
                ),
                new(DefaultStageKeys.Qualification, 2, "Qualification", null, null, null),
                new(DefaultStageKeys.SolutionFit, 3, "Solution Fit", null, null, null),
                new(DefaultStageKeys.Proposal, 4, "Proposal", null, null, null),
                new(DefaultStageKeys.Negotiation, 5, "Negotiation", null, null, null),
            },
            ExpectedRowVersion: "3q2+7w8QERITFBUWFxgZGh=="
        );

        // Act
        var result = validator.TestValidate(command);

        // Assert
        result
            .ShouldHaveValidationErrorFor("Stages[0].RequiredExitFields")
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
                new(DefaultStageKeys.Negotiation, 5, "Negotiation", null, null, null),
            },
            ExpectedRowVersion: "3q2+7w8QERITFBUWFxgZGh=="
        );

        // Act
        var result = validator.TestValidate(command);

        // Assert
        result
            .ShouldHaveValidationErrorFor("Stages[0].ProbabilityPercent")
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
        _currentUser.IsSystemProtectedUser.Returns(false);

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
                new(DefaultStageKeys.Negotiation, 5, "Negotiation", null, null, null),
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
                new(DefaultStageKeys.Negotiation, 5, "Negotiation", null, null, null),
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
    public async Task UpdateDefaultPipeline_WhenReorderPutsOpenUnlinkedDealInOrAfterProposal_ShouldRejectWith422ContactRequiredOnReorder()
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
            CanonicalContactId = null,
            Status = OpportunityStatus.Open,
        };
        _opportunityRepository
            .GetOpenWithoutContactAsync(Arg.Any<CancellationToken>())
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
                new(DefaultStageKeys.Negotiation, 5, "Negotiation", null, null, null),
            },
            ExpectedRowVersion: currentPipelineRowVersion
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_OPPORTUNITY_CONTACT_REQUIRED_ON_REORDER");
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
            CanonicalContactId = null,
            Status = OpportunityStatus.Open,
        };
        _opportunityRepository
            .GetOpenWithoutContactAsync(Arg.Any<CancellationToken>())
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
                new(
                    DefaultStageKeys.Discovery,
                    1,
                    "Initial Discovery",
                    "الاستكشاف الأولي",
                    null,
                    null
                ),
                new(DefaultStageKeys.SolutionFit, 2, "Technical Fit", "الملاءمة الفنية", 30, null),
                new(
                    DefaultStageKeys.Qualification,
                    3,
                    "Commercial Qualification",
                    "التأهيل التجاري",
                    50,
                    null
                ),
                new(
                    DefaultStageKeys.Proposal,
                    4,
                    "Formal Proposal",
                    "تقديم العرض الرسمي",
                    70,
                    new[] { "canonicalContactId" }
                ),
                new(
                    DefaultStageKeys.Negotiation,
                    5,
                    "Final Negotiation",
                    "التفاوض النهائي",
                    90,
                    null
                ),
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

    [Fact]
    public void Validator_WithDynamicTwoStageWorkflow_WhenAllowDynamicStagesTrue_ShouldPass()
    {
        var validator = new UpdateDefaultPipelineCommandValidator();
        var command = new UpdateDefaultPipelineCommand(
            NameEn: "2-Stage Fast Track Workflow",
            NameAr: "مسار سريع من مرحلتين",
            Stages: new List<UpdatePipelineStageItemDto>
            {
                new("stage.new", 1, "New", "جديد", 20, null),
                new(
                    "stage.converted",
                    2,
                    "Converted",
                    "تم التحويل",
                    100,
                    new[] { "canonicalContactId", "triggerDealConversion" }
                ),
            },
            ExpectedRowVersion: Convert.ToBase64String(Guid.NewGuid().ToByteArray()),
            AllowDynamicStages: true,
            TransitionsJson: "[{\"id\":\"t1\",\"fromStageKey\":\"stage.new\",\"toStageKey\":\"stage.converted\",\"nameEn\":\"Convert\"}]"
        );

        var result = validator.TestValidate(command);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validator_WithSingleStageInDynamicWorkflow_ShouldFailWithMinimumTwoStages()
    {
        var validator = new UpdateDefaultPipelineCommandValidator();
        var command = new UpdateDefaultPipelineCommand(
            NameEn: "Single Stage Invalid",
            NameAr: null,
            Stages: new List<UpdatePipelineStageItemDto>
            {
                new("stage.only_one", 1, "Only One", null, 50, null),
            },
            ExpectedRowVersion: Convert.ToBase64String(Guid.NewGuid().ToByteArray()),
            AllowDynamicStages: true
        );

        var result = validator.TestValidate(command);
        result
            .ShouldHaveValidationErrorFor(x => x.Stages)
            .WithErrorCode("CRM_PIPELINE_STAGE_SET_IMMUTABLE");
    }

    [Fact]
    public async Task UpdateDefaultPipeline_WithDynamicThreeStageWorkflowAndTransitions_ShouldPersistStagesAndTransitions()
    {
        var pipeline = CreateSamplePipeline();
        var currentPipelineRowVersion = Convert.ToBase64String(pipeline.RowVersion!);
        _pipelineRepository.GetDefaultPipelineAsync(Arg.Any<CancellationToken>()).Returns(pipeline);
        _opportunityRepository
            .GetOpenWithoutContactAsync(Arg.Any<CancellationToken>())
            .Returns(new List<CrmOpportunity>());

        var handler = new UpdateDefaultPipelineCommandHandler(
            _pipelineRepository,
            _opportunityRepository,
            _unitOfWork,
            _currentUser,
            _idEncryption
        );

        const string transitionsPayload =
            "[{\"id\":\"tr-fwd\",\"fromStageKey\":\"stage.new\",\"toStageKey\":\"stage.converted\",\"nameEn\":\"Qualify\"},{\"id\":\"tr-deal\",\"fromStageKey\":\"stage.converted\",\"toStageKey\":\"stage.deal\",\"nameEn\":\"Convert to Deal\"}]";

        var command = new UpdateDefaultPipelineCommand(
            NameEn: "3-Stage Custom Pipeline",
            NameAr: "مسار مخصص من 3 مراحل",
            Stages: new List<UpdatePipelineStageItemDto>
            {
                new("stage.new", 1, "New", "جديد", 15, null),
                new(
                    "stage.converted",
                    2,
                    "Converted",
                    "مؤهل",
                    60,
                    new[] { "custom:budget_approved" }
                ),
                new(
                    "stage.deal",
                    3,
                    "Deal",
                    "صفقة",
                    100,
                    new[] { "canonicalContactId", "triggerDealConversion" }
                ),
            },
            ExpectedRowVersion: currentPipelineRowVersion,
            AllowDynamicStages: true,
            TransitionsJson: transitionsPayload
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Stages.Should().HaveCount(3);
        result.Value.Stages[0].StageKey.Should().Be("stage.new");
        result.Value.Stages[1].StageKey.Should().Be("stage.converted");
        result.Value.Stages[2].StageKey.Should().Be("stage.deal");
        result.Value.Stages[2].RequiresVerifiedContact.Should().BeTrue();
        result.Value.TransitionsJson.Should().Be(transitionsPayload);
    }

    [Fact]
    public async Task UpdateDefaultPipeline_WithUnlimitedAnyToAnyAndPortMetadataTransitions_ShouldPersistWithoutLimits()
    {
        var pipeline = CreateSamplePipeline();
        var currentPipelineRowVersion = Convert.ToBase64String(pipeline.RowVersion!);
        _pipelineRepository.GetDefaultPipelineAsync(Arg.Any<CancellationToken>()).Returns(pipeline);
        _opportunityRepository
            .GetOpenWithoutContactAsync(Arg.Any<CancellationToken>())
            .Returns(new List<CrmOpportunity>());

        var handler = new UpdateDefaultPipelineCommandHandler(
            _pipelineRepository,
            _opportunityRepository,
            _unitOfWork,
            _currentUser,
            _idEncryption
        );

        const string unlimitedTransitionsJson =
            "["
            + "{\"id\":\"t-1\",\"fromStageKey\":\"default.discovery\",\"toStageKey\":\"default.qualification\",\"sourcePort\":\"right-1\",\"targetPort\":\"left-1\",\"nameEn\":\"Qualify\"},"
            + "{\"id\":\"t-2\",\"fromStageKey\":\"default.discovery\",\"toStageKey\":\"default.solution_fit\",\"sourcePort\":\"right-2\",\"targetPort\":\"top-1\",\"nameEn\":\"Fast Track Fit\"},"
            + "{\"id\":\"t-3\",\"fromStageKey\":\"default.discovery\",\"toStageKey\":\"default.proposal\",\"sourcePort\":\"bottom-1\",\"targetPort\":\"top-2\",\"nameEn\":\"Direct Proposal\"},"
            + "{\"id\":\"t-4\",\"fromStageKey\":\"*\",\"toStageKey\":\"default.discovery\",\"sourcePort\":\"left-any\",\"targetPort\":\"top-any\",\"nameEn\":\"Reset to Discovery\",\"rules\":{\"promptForComment\":true}},"
            + "{\"id\":\"t-5\",\"fromStageKey\":\"default.negotiation\",\"toStageKey\":\"default.qualification\",\"sourcePort\":\"bottom-2\",\"targetPort\":\"bottom-1\",\"nameEn\":\"Re-qualify\"}"
            + "]";

        var command = new UpdateDefaultPipelineCommand(
            NameEn: "Unlimited Transitions Pipeline",
            NameAr: "مسار انتقالات غير محدودة",
            Stages: new List<UpdatePipelineStageItemDto>
            {
                new(DefaultStageKeys.Discovery, 1, "Discovery", "الاستكشاف", 10, null),
                new(DefaultStageKeys.Qualification, 2, "Qualification", "التأهيل", 30, null),
                new(DefaultStageKeys.SolutionFit, 3, "Solution Fit", "ملاءمة الحل", 50, null),
                new(
                    DefaultStageKeys.Proposal,
                    4,
                    "Proposal",
                    "تقديم العرض",
                    75,
                    new[] { "canonicalContactId" }
                ),
                new(DefaultStageKeys.Negotiation, 5, "Negotiation", "التفاوض", 90, null),
            },
            ExpectedRowVersion: currentPipelineRowVersion,
            AllowDynamicStages: false,
            TransitionsJson: unlimitedTransitionsJson
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.TransitionsJson.Should().Be(unlimitedTransitionsJson);
        pipeline.TransitionsJson.Should().Be(unlimitedTransitionsJson);
    }

    [Fact]
    public async Task MoveOpportunityStage_WhenConfiguredInTransitionsJson_ShouldAllowNonAdjacentJumpWithoutOverridePermission()
    {
        var pipeline = CreateSamplePipeline();
        pipeline.TransitionsJson =
            "["
            + "{\"id\":\"t-fast\",\"fromStageKey\":\"default.discovery\",\"toStageKey\":\"default.solution_fit\",\"sourcePort\":\"right\",\"targetPort\":\"left\",\"nameEn\":\"Fast Track\",\"rules\":{\"promptForComment\":true}},"
            + "{\"id\":\"t-any-back\",\"fromStageKey\":\"*\",\"toStageKey\":\"default.discovery\",\"sourcePort\":\"bottom\",\"targetPort\":\"bottom\",\"nameEn\":\"Return to Discovery\"}"
            + "]";

        var oppId = Guid.NewGuid();
        var discoveryStage = pipeline.Stages.First(s => s.StageKey == DefaultStageKeys.Discovery);
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Fast Track Opportunity",
            PipelineId = pipeline.Id,
            StageId = discoveryStage.Id,
            StageKey = discoveryStage.StageKey,
            StageLabelEnSnapshot = discoveryStage.LabelEn,
            Status = OpportunityStatus.Open,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _pipelineRepository
            .GetByIdWithStagesAsync(pipeline.Id, Arg.Any<CancellationToken>())
            .Returns(pipeline);
        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);
        _currentUser.HasPermission("crm.opportunities.stage").Returns(true);
        _currentUser.HasPermission("crm.opportunities.stage.override").Returns(false);

        var idempotencyStore = Substitute.For<ICrmIdempotencyStore>();
        var visibilityPolicy = Substitute.For<ICrmRecordVisibilityPolicy>();
        visibilityPolicy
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
        var restrictedResolver = Substitute.For<IRestrictedFieldsResolver>();
        restrictedResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());
        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(oppId);

        var moveHandler =
            new CRM.Application.Commands.Opportunities.MoveOpportunityStageCommandHandler(
                _opportunityRepository,
                _pipelineRepository,
                _unitOfWork,
                idempotencyStore,
                _currentUser,
                visibilityPolicy,
                _idEncryption,
                restrictedResolver
            );

        // 1. Missing required comment when promptForComment=true should fail validation
        var missingCommentCmd =
            new CRM.Application.Commands.Opportunities.MoveOpportunityStageCommand(
                OpportunityId: "enc_" + oppId.ToString("N"),
                TargetStageKey: DefaultStageKeys.SolutionFit,
                Reason: null,
                IdempotencyKey: Guid.NewGuid().ToString()
            );
        var missingCommentResult = await moveHandler.Handle(
            missingCommentCmd,
            CancellationToken.None
        );
        missingCommentResult.IsSuccess.Should().BeFalse();
        missingCommentResult.Error.Code.Should().Be("CRM_OVERRIDE_REASON_REQUIRED");

        // 2. Providing comment allows non-adjacent forward jump Discovery -> SolutionFit without override permission
        var validJumpCmd = new CRM.Application.Commands.Opportunities.MoveOpportunityStageCommand(
            OpportunityId: "enc_" + oppId.ToString("N"),
            TargetStageKey: DefaultStageKeys.SolutionFit,
            Reason: "Customer already completed technical discovery workshop",
            IdempotencyKey: Guid.NewGuid().ToString()
        );
        var jumpResult = await moveHandler.Handle(validJumpCmd, CancellationToken.None);
        jumpResult.IsSuccess.Should().BeTrue();
        jumpResult.Value.StageKey.Should().Be(DefaultStageKeys.SolutionFit);

        // 3. Wildcard '*' transition allows returning from SolutionFit -> Discovery without override permission
        var wildcardBackCmd =
            new CRM.Application.Commands.Opportunities.MoveOpportunityStageCommand(
                OpportunityId: "enc_" + oppId.ToString("N"),
                TargetStageKey: DefaultStageKeys.Discovery,
                IdempotencyKey: Guid.NewGuid().ToString()
            );
        var wildcardResult = await moveHandler.Handle(wildcardBackCmd, CancellationToken.None);
        wildcardResult.IsSuccess.Should().BeTrue();
        wildcardResult.Value.StageKey.Should().Be(DefaultStageKeys.Discovery);
    }

    [Fact]
    public async Task MoveOpportunityStage_WhenExactTransitionFollowsWildcardAndOutboundWildcardUsed_ShouldPreferExactAndAllowOutboundWildcard()
    {
        var pipeline = CreateSamplePipeline();
        // Wildcard rule requires comment and comes FIRST; exact rule Discovery -> SolutionFit does NOT require comment and comes SECOND;
        // Outbound wildcard SolutionFit -> '*' allows moving to Qualification without override permission.
        pipeline.TransitionsJson =
            "["
            + "{\"id\":\"t-wild-in\",\"fromStageKey\":\"*\",\"toStageKey\":\"default.solution_fit\",\"rules\":{\"promptForComment\":true}},"
            + "{\"id\":\"t-exact\",\"fromStageKey\":\"default.discovery\",\"toStageKey\":\"default.solution_fit\",\"rules\":{\"promptForComment\":false}},"
            + "{\"id\":\"t-wild-out\",\"fromStageKey\":\"default.solution_fit\",\"toStageKey\":\"any\",\"rules\":{\"promptForComment\":false}}"
            + "]";

        var oppId = Guid.NewGuid();
        var discoveryStage = pipeline.Stages.First(s => s.StageKey == DefaultStageKeys.Discovery);
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Precedence Opportunity",
            PipelineId = pipeline.Id,
            StageId = discoveryStage.Id,
            StageKey = discoveryStage.StageKey,
            StageLabelEnSnapshot = discoveryStage.LabelEn,
            Status = OpportunityStatus.Open,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        _pipelineRepository
            .GetByIdWithStagesAsync(pipeline.Id, Arg.Any<CancellationToken>())
            .Returns(pipeline);
        _opportunityRepository
            .GetByIdWithTrackingAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(opp);
        _currentUser.HasPermission("crm.opportunities.stage").Returns(true);
        _currentUser.HasPermission("crm.opportunities.stage.override").Returns(false);

        var idempotencyStore = Substitute.For<ICrmIdempotencyStore>();
        var visibilityPolicy = Substitute.For<ICrmRecordVisibilityPolicy>();
        visibilityPolicy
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
        var restrictedResolver = Substitute.For<IRestrictedFieldsResolver>();
        restrictedResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());
        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(oppId);

        var moveHandler =
            new CRM.Application.Commands.Opportunities.MoveOpportunityStageCommandHandler(
                _opportunityRepository,
                _pipelineRepository,
                _unitOfWork,
                idempotencyStore,
                _currentUser,
                visibilityPolicy,
                _idEncryption,
                restrictedResolver
            );

        // 1. Exact rule (promptForComment: false) takes precedence over earlier wildcard rule (promptForComment: true)
        var exactJumpCmd = new CRM.Application.Commands.Opportunities.MoveOpportunityStageCommand(
            OpportunityId: "enc_" + oppId.ToString("N"),
            TargetStageKey: DefaultStageKeys.SolutionFit,
            Reason: null,
            IdempotencyKey: Guid.NewGuid().ToString()
        );
        var exactResult = await moveHandler.Handle(exactJumpCmd, CancellationToken.None);
        exactResult.IsSuccess.Should().BeTrue();
        exactResult.Value.StageKey.Should().Be(DefaultStageKeys.SolutionFit);

        // 2. Outbound wildcard (toStageKey: "any") allows moving backward SolutionFit -> Qualification without override permission
        var outboundWildcardCmd =
            new CRM.Application.Commands.Opportunities.MoveOpportunityStageCommand(
                OpportunityId: "enc_" + oppId.ToString("N"),
                TargetStageKey: DefaultStageKeys.Qualification,
                Reason: null,
                IdempotencyKey: Guid.NewGuid().ToString()
            );
        var outboundResult = await moveHandler.Handle(outboundWildcardCmd, CancellationToken.None);
        outboundResult.IsSuccess.Should().BeTrue();
        outboundResult.Value.StageKey.Should().Be(DefaultStageKeys.Qualification);
    }
}
