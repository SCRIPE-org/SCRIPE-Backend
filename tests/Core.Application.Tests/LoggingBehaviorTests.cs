using System.Diagnostics;
using Core.Application.Behaviors;
using Core.Application.Common;
using FluentAssertions;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Core.Application.Tests;

/// <summary>
/// Tests for the LoggingBehavior pipeline.
/// </summary>
public class LoggingBehaviorTests
{
    public record TestQuery(string Term) : IRequest<Result<string>>;

    private readonly ILogger<LoggingBehavior<TestQuery, Result<string>>> _logger = Substitute.For<
        ILogger<LoggingBehavior<TestQuery, Result<string>>>
    >();

    private readonly LoggingBehavior<TestQuery, Result<string>> _sut;

    public LoggingBehaviorTests()
    {
        _sut = new LoggingBehavior<TestQuery, Result<string>>(_logger);
    }

    [Fact]
    public async Task Handle_SuccessfulRequest_ShouldLogStartAndCompletion()
    {
        var next = Substitute.For<RequestHandlerDelegate<Result<string>>>();
        next().Returns(Result.Success("hello"));

        var result = await _sut.Handle(new TestQuery("test"), next, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("hello");

        _logger.ReceivedWithAnyArgs(2).Log(default, default, default!, default!, default!);
    }

    [Fact]
    public async Task Handle_FailedRequest_ShouldLogError()
    {
        var next = Substitute.For<RequestHandlerDelegate<Result<string>>>();
        next()
            .Returns(
                Task.FromException<Result<string>>(new InvalidOperationException("Something broke"))
            );

        var act = () => _sut.Handle(new TestQuery("test"), next, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();

        // Should have logged start + error
        _logger.ReceivedWithAnyArgs(2).Log(default, default, default!, default!, default!);
    }

    [Fact]
    public async Task Handle_ShouldCallNextExactlyOnce()
    {
        var next = Substitute.For<RequestHandlerDelegate<Result<string>>>();
        next().Returns(Result.Success("result"));

        await _sut.Handle(new TestQuery("test"), next, CancellationToken.None);

        await next.Received(1)();
    }

    [Fact]
    public async Task Handle_ShouldReturnResponseFromNext()
    {
        var expectedResult = Result.Success("expected-value");
        var next = Substitute.For<RequestHandlerDelegate<Result<string>>>();
        next().Returns(expectedResult);

        var result = await _sut.Handle(new TestQuery("test"), next, CancellationToken.None);

        result.Should().Be(expectedResult);
    }
}
