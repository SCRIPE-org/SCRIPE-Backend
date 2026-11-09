using AstraFlow.Mediator;
using AstraFlow.Testing;

namespace TestCommon;

/// <summary>
/// Shared AstraFlow testing helpers for the SCRIPE test suite.
/// Wraps <c>AstraFlow.Testing</c> v1.6.0 primitives with SCRIPE-specific
/// naming conventions and assertion extensions.
/// </summary>
public static class AstraFlowTestExtensions
{
    // ─── FakeSender factory methods ───────────────────────────────────────

    /// <summary>
    /// Creates a <see cref="FakeSender"/> pre-configured to return
    /// <paramref name="response"/> for any request of type <typeparamref name="TRequest"/>.
    /// </summary>
    public static FakeSender RespondingWith<TRequest, TResponse>(TResponse response)
        where TRequest : IRequest<TResponse>
    {
        return new FakeSender().RespondWith<TRequest, TResponse>(response);
    }

    /// <summary>
    /// Creates a <see cref="FakeSender"/> configured to throw <paramref name="exception"/>
    /// when a request of type <typeparamref name="TRequest"/> is sent.
    /// Uses <c>CompleteWith</c> providing a factory that throws, which is the
    /// supported exception-simulation pattern in AstraFlow.Testing v1.6.0.
    /// </summary>
    public static FakeSender ThrowingFor<TRequest, TResponse>(Exception exception)
        where TRequest : IRequest<TResponse>
    {
        // AstraFlow v1.6.0: RespondWith accepts a factory Func<TRequest, CT, Task<TResponse>>.
        // By capturing and rethrowing the exception inside the factory we simulate the
        // exception-on-send behavior without a dedicated ThrowFor API.
        return new FakeSender().RespondWith<TRequest, TResponse>(
            async (_, _) =>
            {
                await Task.CompletedTask; // ensure async context
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception).Throw();
                return default!; // unreachable
            }
        );
    }

    // ─── TestSecureIdCodec factory ───────────────────────────────────────

    /// <summary>
    /// Creates a <see cref="TestSecureIdCodec"/> that returns deterministic
    /// encrypted strings suitable for equality assertions in tests.
    /// </summary>
    public static TestSecureIdCodec CreateTestCodec() => new TestSecureIdCodec();

    // ─── Assertion helpers ───────────────────────────────────────────────

    /// <summary>
    /// Asserts that exactly one request of type <typeparamref name="TRequest"/>
    /// was sent through the <paramref name="sender"/>.
    /// </summary>
    public static TRequest AssertSingleRequest<TRequest>(this FakeSender sender)
        where TRequest : notnull
    {
        var recorded = sender.Requests.SingleSent<TRequest>();
        if (recorded is null)
            throw new InvalidOperationException(
                $"Expected exactly one {typeof(TRequest).Name} to have been sent, but found none."
            );
        return (TRequest)recorded.Request;
    }

    /// <summary>
    /// Asserts that no request of type <typeparamref name="TRequest"/> was sent.
    /// Uses <c>ShouldNotHaveSent</c> from the v1.6.0 recording API.
    /// </summary>
    public static void AssertNoRequest<TRequest>(this FakeSender sender)
        where TRequest : notnull
    {
        // ShouldNotHaveSent throws AstraFlowAssertionException if any TRequest was sent.
        sender.Requests.ShouldNotHaveSent<TRequest>();
    }

    // ─── HandlerTestHarness factory ──────────────────────────────────────

    /// <summary>
    /// Creates a <see cref="HandlerTestHarness{TRequest,TResponse}"/> for the
    /// given <paramref name="handler"/>. Runs the handler directly without DI.
    /// </summary>
    public static HandlerTestHarness<TRequest, TResponse> Harness<TRequest, TResponse>(
        IRequestHandler<TRequest, TResponse> handler
    )
        where TRequest : IRequest<TResponse>
    {
        return new HandlerTestHarness<TRequest, TResponse>(handler);
    }
}
