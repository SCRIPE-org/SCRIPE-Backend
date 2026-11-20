using API.Extensions;
using API.Filters;
using AstraFlow.Assertions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace API.UnitTests.Idempotency;

public sealed class ControllerResultMappingTests
{
    private sealed class TestController : ControllerBase
    {
        public TestController(HttpContext httpContext)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext };
        }
    }

    private sealed record TestDto(string Id, string Name);

    private sealed record ReplayDto(string Id, string Name, bool IsReplay)
        : IIdempotentReplayResult;

    private static (
        TestController Controller,
        HttpContext HttpContext,
        IdempotencyContext IdempContext
    ) CreateController()
    {
        var services = new ServiceCollection();
        var idempContext = new IdempotencyContext();
        services.AddSingleton<IIdempotencyContext>(idempContext);

        var httpContext = new DefaultHttpContext
        {
            RequestServices = services.BuildServiceProvider(),
        };

        var controller = new TestController(httpContext);
        return (controller, httpContext, idempContext);
    }

    [Fact]
    public void ToIdempotentCreatedAtActionResult_WhenInitialCreation_Returns201Created()
    {
        var (controller, httpContext, _) = CreateController();
        var result = Result.Success(new TestDto("rec_123", "Lead A"));

        var actionResult = controller.ToIdempotentCreatedAtActionResult(
            result,
            "GetById",
            dto => new { id = dto.Id }
        );

        var created = actionResult.Should().BeOfTypeAndWhich<CreatedAtActionResult>().Subject;
        created.ActionName.Should().Be("GetById");
        Assert.NotNull(created.RouteValues);
        created.Value.Should().BeEquivalentTo(new TestDto("rec_123", "Lead A"));
        httpContext
            .Response.Headers.ContainsKey(IdempotencyConstants.ReplayHeaderName)
            .Should()
            .BeFalse();
    }

    [Fact]
    public void ToIdempotentCreatedAtActionResult_WhenResultIsReplay_Returns200OkWithReplayHeader()
    {
        var (controller, httpContext, idempContext) = CreateController();
        var result = Result.Replay(new TestDto("rec_123", "Lead A"));

        var actionResult = controller.ToIdempotentCreatedAtActionResult(
            result,
            "GetById",
            dto => new { id = dto.Id }
        );

        var ok = actionResult.Should().BeOfTypeAndWhich<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(StatusCodes.Status200OK);
        ok.Value.Should().BeEquivalentTo(new TestDto("rec_123", "Lead A"));
        httpContext
            .Response.Headers[IdempotencyConstants.ReplayHeaderName]
            .ToString()
            .Should()
            .Be("true");
        idempContext.IsReplay.Should().BeTrue();
    }

    [Fact]
    public void ToIdempotentCreatedAtActionResult_WhenPayloadImplementsIIdempotentReplayResult_Returns200OkWithReplayHeader()
    {
        var (controller, httpContext, idempContext) = CreateController();
        // Regular Result.Success, but inner payload has IsReplay = true
        var result = Result.Success(new ReplayDto("rec_456", "Lead B", IsReplay: true));

        var actionResult = controller.ToIdempotentCreatedAtActionResult(
            result,
            "GetById",
            dto => new { id = dto.Id }
        );

        var ok = actionResult.Should().BeOfTypeAndWhich<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(StatusCodes.Status200OK);
        httpContext
            .Response.Headers[IdempotencyConstants.ReplayHeaderName]
            .ToString()
            .Should()
            .Be("true");
        idempContext.IsReplay.Should().BeTrue();
    }

    [Fact]
    public void ToIdempotentOkResult_WhenInitialExecution_Returns200OkWithoutReplayHeader()
    {
        var (controller, httpContext, _) = CreateController();
        var result = Result.Success(new TestDto("rec_123", "Lead A"));

        var actionResult = controller.ToIdempotentOkResult(result);

        var ok = actionResult.Should().BeOfTypeAndWhich<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(StatusCodes.Status200OK);
        httpContext
            .Response.Headers.ContainsKey(IdempotencyConstants.ReplayHeaderName)
            .Should()
            .BeFalse();
    }

    [Fact]
    public void ToIdempotentOkResult_WhenResultIsReplay_Returns200OkWithReplayHeader()
    {
        var (controller, httpContext, idempContext) = CreateController();
        var result = Result.Replay(new TestDto("rec_123", "Lead A"));

        var actionResult = controller.ToIdempotentOkResult(result);

        var ok = actionResult.Should().BeOfTypeAndWhich<OkObjectResult>().Subject;
        ok.StatusCode.Should().Be(StatusCodes.Status200OK);
        httpContext
            .Response.Headers[IdempotencyConstants.ReplayHeaderName]
            .ToString()
            .Should()
            .Be("true");
        idempContext.IsReplay.Should().BeTrue();
    }

    [Fact]
    public void ToIdempotentOkResult_WithProjectionSelector_WhenResultIsReplay_ProjectsValueAndSetsHeader()
    {
        var (controller, httpContext, idempContext) = CreateController();
        var result = Result.Replay(new TestDto("rec_123", "Lead A"));

        var actionResult = controller.ToIdempotentOkResult(
            result,
            dto => new { Transformed = dto.Name.ToUpperInvariant() }
        );

        var ok = actionResult.Should().BeOfTypeAndWhich<OkObjectResult>().Subject;
        ok.Value.Should().BeEquivalentTo(new { Transformed = "LEAD A" });
        httpContext
            .Response.Headers[IdempotencyConstants.ReplayHeaderName]
            .ToString()
            .Should()
            .Be("true");
        idempContext.IsReplay.Should().BeTrue();
    }

    [Fact]
    public void IdempotencyResultFilter_NormalizesStatusCodeResult201_ToOkResult_WhenReplay()
    {
        var idempotencyContext = new IdempotencyContext();
        idempotencyContext.MarkReplay(true);

        var httpContext = new DefaultHttpContext();
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var statusCodeResult = new StatusCodeResult(StatusCodes.Status201Created);
        var resultExecutingContext = new ResultExecutingContext(
            actionContext,
            new List<IFilterMetadata>(),
            statusCodeResult,
            controller: new object()
        );

        var filter = new IdempotencyResultFilter(idempotencyContext);
        filter.OnResultExecuting(resultExecutingContext);

        resultExecutingContext.Result.Should().BeOfType<OkResult>();
        httpContext
            .Response.Headers[IdempotencyConstants.ReplayHeaderName]
            .ToString()
            .Should()
            .Be("true");
    }

    [Fact]
    public void IdempotencyResultFilter_DetectsResultIsReplay_InsideObjectResult()
    {
        var idempotencyContext = new IdempotencyContext();

        var httpContext = new DefaultHttpContext();
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var replayResult = Result.Replay(new TestDto("rec_1", "Test"));
        var objectResult = new ObjectResult(replayResult)
        {
            StatusCode = StatusCodes.Status201Created,
        };

        var resultExecutingContext = new ResultExecutingContext(
            actionContext,
            new List<IFilterMetadata>(),
            objectResult,
            controller: new object()
        );

        var filter = new IdempotencyResultFilter(idempotencyContext);
        filter.OnResultExecuting(resultExecutingContext);

        var normalized = resultExecutingContext
            .Result.Should()
            .BeOfTypeAndWhich<OkObjectResult>()
            .Subject;
        normalized.StatusCode.Should().Be(StatusCodes.Status200OK);
        httpContext
            .Response.Headers[IdempotencyConstants.ReplayHeaderName]
            .ToString()
            .Should()
            .Be("true");
    }
}
