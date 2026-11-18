using AstraFlow.Testing;
using AstraFlow.Assertions;

namespace Core.Application.Tests;

/// <summary>
/// Tests for SCRIPE's unit-test tooling via FakeSender and HandlerTestHarness.
///
/// FakeSender replaces ISender in command/query handler tests so that
/// no real mediator pipeline or infrastructure is needed.
/// HandlerTestHarness lets you invoke a handler directly without the pipeline.
///
/// These tests verify that FakeSender behaves correctly — not the framework internals.
/// </summary>
public sealed class FakeSenderTests
{
    // ─── Configured response is returned ─────────────────────────────────────

    [Fact]
    public async Task FakeSender_ReturnsConfiguredResponse()
    {
        var fakeSender = new FakeSender().RespondWith<PingRequest, string>("pong");

        var result = await fakeSender.Send(new PingRequest());

        result.Should().Be("pong");
        fakeSender.Requests.SingleSent<PingRequest>().Should().NotBeNull();
    }

    // ─── All sent requests are tracked ───────────────────────────────────────

    [Fact]
    public async Task FakeSender_TracksSentRequests()
    {
        var fakeSender = new FakeSender().RespondWith<PingRequest, string>("ok");

        await fakeSender.Send(new PingRequest());
        await fakeSender.Send(new PingRequest());

        fakeSender.Requests.Count(r => r.Request is PingRequest).Should().Be(2);
    }

    // ─── Configured exception is thrown ──────────────────────────────────────

    [Fact]
    public async Task FakeSender_ThrowsConfiguredException()
    {
        var expectedException = new InvalidOperationException("downstream-unavailable");
        var fakeSender = new FakeSender().RespondWith<PingRequest, string>(
            async (_, _) =>
            {
                await Task.CompletedTask;
                System
                    .Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(expectedException)
                    .Throw();
                return string.Empty; // unreachable — satisfies compiler
            }
        );

        var act = () => fakeSender.Send(new PingRequest());

        await act.Should()
            .ThrowAsync<InvalidOperationException>()
            .WithMessage("downstream-unavailable");
    }

    // ─── Handler invoked directly via test harness ────────────────────────────

    [Fact]
    public async Task HandlerTestHarness_InvokesHandlerWithoutPipeline()
    {
        var handler = new EchoHandler();
        var harness = new HandlerTestHarness<PingRequest, string>(handler);

        var result = await harness.Handle(new PingRequest());

        result.Should().Be("echo");
    }

    // ─── Shared test types ────────────────────────────────────────────────────

    public sealed record PingRequest : AstraFlow.Mediator.IRequest<string>;

    public sealed class EchoHandler : AstraFlow.Mediator.IRequestHandler<PingRequest, string>
    {
        public Task<string> Handle(PingRequest request, CancellationToken ct) =>
            Task.FromResult("echo");
    }
}
