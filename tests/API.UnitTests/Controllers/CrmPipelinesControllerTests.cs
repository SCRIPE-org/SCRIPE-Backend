using System.Reflection;
using API.Controllers.CRM;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using CRM.Application.Commands.Pipelines;
using CRM.Application.DTOs.Pipelines;
using CRM.Application.Queries.Pipelines;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Xunit;

namespace API.UnitTests.Controllers;

public sealed class CrmPipelinesControllerTests
{
    private readonly ISender _mediator = Substitute.For<ISender>();

    [Fact]
    public async Task GetDefaultPipeline_WhenSuccessful_Returns200OkWithPipelineDefinitionDto()
    {
        // Arrange
        var pipelineDto = new PipelineDefinitionDto(
            PipelineId: "enc_pipeline_001",
            Code: "default",
            NameEn: "Standard Commercial Pipeline",
            NameAr: "مسار المبيعات القياسي",
            Version: 1,
            RowVersion: "AQIDBA==",
            Stages: new List<PipelineStageConfigDto>
            {
                new(
                    "enc_stage_1",
                    "default.discovery",
                    1,
                    "Discovery",
                    "استكشاف",
                    null,
                    new List<string>(),
                    false,
                    "STG1=="
                ),
                new(
                    "enc_stage_2",
                    "default.qualification",
                    2,
                    "Qualification",
                    "تأهيل",
                    null,
                    new List<string>(),
                    false,
                    "STG2=="
                ),
                new(
                    "enc_stage_3",
                    "default.solution_fit",
                    3,
                    "Solution Fit",
                    "ملاءمة الحل",
                    null,
                    new List<string>(),
                    false,
                    "STG3=="
                ),
                new(
                    "enc_stage_4",
                    "default.proposal",
                    4,
                    "Proposal",
                    "عرض السعر",
                    null,
                    new List<string> { "canonicalContactId" },
                    true,
                    "STG4=="
                ),
                new(
                    "enc_stage_5",
                    "default.negotiation",
                    5,
                    "Negotiation",
                    "تفاوض",
                    null,
                    new List<string> { "canonicalContactId" },
                    true,
                    "STG5=="
                ),
            }
        );

        _mediator
            .Send(Arg.Any<GetDefaultPipelineQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result<PipelineDefinitionDto>.Success(pipelineDto));

        var controller = new PipelinesController(_mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        // Act
        var response = await controller.GetDefaultPipeline(CancellationToken.None);

        // Assert
        response.Should().BeOfType<OkObjectResult>();
        var okResult = (OkObjectResult)response;
        okResult.StatusCode.Should().Be(StatusCodes.Status200OK);
        okResult.Value.Should().Be(pipelineDto);
    }

    [Fact]
    public async Task UpdateDefaultPipeline_WhenValidRequest_Returns200OkWithUpdatedDto()
    {
        // Arrange
        var request = new UpdateDefaultPipelineRequestDto(
            NameEn: "Updated Commercial Pipeline",
            NameAr: "مسار الصفقات المحدث",
            Stages: new List<UpdatePipelineStageItemDto>
            {
                new("default.discovery", 1, "Initial Discovery", null, null, null),
                new("default.qualification", 2, "Client Qualification", null, 25, null),
                new(
                    "default.solution_fit",
                    3,
                    "Solution Validation",
                    null,
                    50,
                    new[] { "solutionFitConfirmed" }
                ),
                new("default.proposal", 4, "Proposal Sent", null, 75, new[] { "canonicalContactId" }),
                new("default.negotiation", 5, "Contract Negotiation", null, 90, null),
            },
            ExpectedRowVersion: "AQIDBA=="
        );

        var updatedDto = new PipelineDefinitionDto(
            PipelineId: "enc_pipeline_001",
            Code: "default",
            NameEn: "Updated Commercial Pipeline",
            NameAr: "مسار الصفقات المحدث",
            Version: 2,
            RowVersion: "AQIDBAU=",
            Stages: new List<PipelineStageConfigDto>
            {
                new(
                    "enc_stage_1",
                    "default.discovery",
                    1,
                    "Initial Discovery",
                    null,
                    null,
                    new List<string>(),
                    false,
                    "STG1=="
                ),
                new(
                    "enc_stage_2",
                    "default.qualification",
                    2,
                    "Client Qualification",
                    null,
                    25,
                    new List<string>(),
                    false,
                    "STG2=="
                ),
                new(
                    "enc_stage_3",
                    "default.solution_fit",
                    3,
                    "Solution Validation",
                    null,
                    50,
                    new List<string> { "solutionFitConfirmed" },
                    false,
                    "STG3=="
                ),
                new(
                    "enc_stage_4",
                    "default.proposal",
                    4,
                    "Proposal Sent",
                    null,
                    75,
                    new List<string> { "canonicalContactId" },
                    true,
                    "STG4=="
                ),
                new(
                    "enc_stage_5",
                    "default.negotiation",
                    5,
                    "Contract Negotiation",
                    null,
                    90,
                    new List<string>(),
                    true,
                    "STG5=="
                ),
            }
        );

        _mediator
            .Send(Arg.Any<UpdateDefaultPipelineCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<PipelineDefinitionDto>.Success(updatedDto));

        var controller = new PipelinesController(_mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        // Act
        var response = await controller.UpdateDefaultPipeline(request, CancellationToken.None);

        // Assert
        response.Should().BeOfType<OkObjectResult>();
        var okResult = (OkObjectResult)response;
        okResult.StatusCode.Should().Be(StatusCodes.Status200OK);
        okResult.Value.Should().Be(updatedDto);
    }

    [Fact]
    public async Task UpdateDefaultPipeline_WhenConcurrencyConflict_Returns409Conflict()
    {
        // Arrange
        var request = new UpdateDefaultPipelineRequestDto(
            NameEn: "Updated Pipeline",
            NameAr: null,
            Stages: new List<UpdatePipelineStageItemDto>
            {
                new("default.discovery", 1, "Discovery", null, null, null),
                new("default.qualification", 2, "Qualification", null, null, null),
                new("default.solution_fit", 3, "Solution Fit", null, null, null),
                new("default.proposal", 4, "Proposal", null, null, null),
                new("default.negotiation", 5, "Negotiation", null, null, null),
            },
            ExpectedRowVersion: "STALE=="
        );

        _mediator
            .Send(Arg.Any<UpdateDefaultPipelineCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Failure<PipelineDefinitionDto>(
                    Error.Conflict(
                        "CRM_CONCURRENCY_CONFLICT",
                        "The pipeline was modified by another operation."
                    )
                )
            );

        var controller = new PipelinesController(_mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        // Act
        var response = await controller.UpdateDefaultPipeline(request, CancellationToken.None);

        // Assert
        response.Should().BeOfType<ObjectResult>();
        var objectResult = (ObjectResult)response;
        objectResult.StatusCode.Should().Be(StatusCodes.Status409Conflict);
    }

    [Fact]
    public async Task UpdateDefaultPipeline_WhenReorderContactProtectionFails_Returns422Unprocessable()
    {
        // Arrange
        var request = new UpdateDefaultPipelineRequestDto(
            NameEn: "Reordered Pipeline",
            NameAr: null,
            Stages: new List<UpdatePipelineStageItemDto>
            {
                new("default.proposal", 1, "Proposal", null, null, null),
                new("default.discovery", 2, "Discovery", null, null, null),
                new("default.qualification", 3, "Qualification", null, null, null),
                new("default.solution_fit", 4, "Solution Fit", null, null, null),
                new("default.negotiation", 5, "Negotiation", null, null, null),
            },
            ExpectedRowVersion: "AQIDBA=="
        );

        _mediator
            .Send(Arg.Any<UpdateDefaultPipelineCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Failure<PipelineDefinitionDto>(
                    Error.Validation(
                        "CRM_OPPORTUNITY_CONTACT_REQUIRED_ON_REORDER",
                        "Cannot reorder pipeline: open opportunity without contact would reach Proposal."
                    )
                )
            );

        var controller = new PipelinesController(_mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        // Act
        var response = await controller.UpdateDefaultPipeline(request, CancellationToken.None);

        // Assert
        response.Should().BeOfType<ObjectResult>();
        var objectResult = (ObjectResult)response;
        objectResult.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
    }

    [Fact]
    public void GetDefaultPipeline_RequiresCrmPipelinesReadPermission()
    {
        var method = typeof(PipelinesController).GetMethod(
            nameof(PipelinesController.GetDefaultPipeline)
        );
        method.Should().NotBeNull();
        var attr = method!.GetCustomAttribute<PermissionRequiredAttribute>();
        attr.Should().NotBeNull();
        attr!.Permission.Should().Be("crm.pipelines.read");
    }

    [Fact]
    public void UpdateDefaultPipeline_RequiresCrmPipelinesManagePermission()
    {
        var method = typeof(PipelinesController).GetMethod(
            nameof(PipelinesController.UpdateDefaultPipeline)
        );
        method.Should().NotBeNull();
        var attr = method!.GetCustomAttribute<PermissionRequiredAttribute>();
        attr.Should().NotBeNull();
        attr!.Permission.Should().Be("crm.pipelines.manage");
    }
}
