using API.Controllers;
using API.Extensions;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using WorkManagement.Application.Commands;
using WorkManagement.Application.DTOs;
using WorkManagement.Domain.Enums;

namespace API.UnitTests.Controllers;

public sealed class WorkItemsControllerTests
{
    private readonly ISender _mediator = Substitute.For<ISender>();

    [Fact]
    public async Task CreateWorkItem_ShouldReturn201WithControllerAlignedLocationHeader()
    {
        var createdId = "enc-work-item-123";
        _mediator
            .Send(Arg.Any<CreateWorkItemCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<string>.Success(createdId));

        var httpContext = new DefaultHttpContext();
        var controller = new WorkItemsController(_mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        var request = new CreateWorkItemRequest(
            Title: "Inspect pitch lighting",
            Description: "Check north stand floodlights",
            Status: WorkItemStatus.Todo,
            Priority: WorkItemPriority.High,
            DueAt: null,
            OwnerEntityTypeKey: null,
            OwnerEntityId: null,
            AssignedToId: null
        );

        var response = await controller.CreateWorkItem(request, CancellationToken.None);

        response.Should().BeOfType<CreatedResult>();
        var createdResult = (CreatedResult)response;
        createdResult.StatusCode.Should().Be(StatusCodes.Status201Created);
        createdResult.Location.Should().Be($"/api/v1/work-items/{createdId}");
    }

    [Fact]
    public void SlugifyParameterTransformer_ShouldTransformWorkItemsControllerToken_ToKebabCase()
    {
        var transformer = new SlugifyParameterTransformer();

        transformer.TransformOutbound("WorkItems").Should().Be("work-items");
    }

    [Fact]
    public async Task CreateWorkItem_WhenIdempotentReplay_ShouldReturn200OkWithReplayHeader()
    {
        var existingId = "enc-work-item-123";
        _mediator
            .Send(Arg.Any<CreateWorkItemCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Replay(existingId));

        var httpContext = new DefaultHttpContext();
        var controller = new WorkItemsController(_mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        var request = new CreateWorkItemRequest(
            Title: "Inspect pitch lighting",
            Description: null,
            Status: WorkItemStatus.Todo,
            Priority: WorkItemPriority.Normal,
            DueAt: null,
            OwnerEntityTypeKey: null,
            OwnerEntityId: null,
            AssignedToId: null
        );

        var response = await controller.CreateWorkItem(request, CancellationToken.None);

        response.Should().BeOfType<OkObjectResult>();
        var okResult = (OkObjectResult)response;
        okResult.StatusCode.Should().Be(StatusCodes.Status200OK);
        httpContext.Response.Headers["Idempotency-Replayed"].ToString().Should().Be("true");
    }
}
