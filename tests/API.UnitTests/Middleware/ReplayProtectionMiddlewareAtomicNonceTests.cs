using System.Security.Claims;
using API.Middleware;
using Core.Application.Abstractions;
using Core.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace API.UnitTests.Middleware;

public sealed class ReplayProtectionMiddlewareAtomicNonceTests
{
    [Fact]
    public async Task Out_of_range_timestamp_returns_bad_request_without_invoking_endpoint()
    {
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var cache = new MemoryCacheService(memory, NullLogger<MemoryCacheService>.Instance);
        var passedRequests = 0;
        var middleware = new ReplayProtectionMiddleware(
            _ =>
            {
                Interlocked.Increment(ref passedRequests);
                return Task.CompletedTask;
            },
            NullLogger<ReplayProtectionMiddleware>.Instance
        );
        var context = CreateAuthenticatedMutation(
            Guid.NewGuid().ToString("D"),
            long.MaxValue.ToString()
        );

        await middleware.InvokeAsync(context, cache);

        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
        Assert.Contains("INVALID_TIMESTAMP", await ReadBodyAsync(context));
        Assert.Equal(0, passedRequests);
    }

    [Fact]
    public async Task Concurrent_authenticated_requests_with_same_nonce_allow_only_one_request_through()
    {
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var cache = new MemoryCacheService(memory, NullLogger<MemoryCacheService>.Instance);
        var passedRequests = 0;
        var middleware = new ReplayProtectionMiddleware(
            _ =>
            {
                Interlocked.Increment(ref passedRequests);
                return Task.CompletedTask;
            },
            NullLogger<ReplayProtectionMiddleware>.Instance
        );
        var nonce = Guid.NewGuid().ToString("D");
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();

        var contexts = Enumerable
            .Range(0, 32)
            .Select(_ => CreateAuthenticatedMutation(nonce, timestamp))
            .ToArray();
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requests = contexts
            .Select(context =>
                Task.Run(async () =>
                {
                    await start.Task;
                    await middleware.InvokeAsync(context, cache);
                })
            )
            .ToArray();

        start.SetResult();
        await Task.WhenAll(requests);

        Assert.Equal(1, passedRequests);
        Assert.Single(contexts, context => context.Response.StatusCode == StatusCodes.Status200OK);
        Assert.Equal(
            31,
            contexts.Count(context => context.Response.StatusCode == StatusCodes.Status409Conflict)
        );
    }

    [Fact]
    public async Task Duplicate_nonce_warning_does_not_log_nonce_or_dynamic_request_path()
    {
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var cache = new MemoryCacheService(memory, NullLogger<MemoryCacheService>.Instance);
        var logger = new RecordingLogger();
        var middleware = new ReplayProtectionMiddleware(_ => Task.CompletedTask, logger);
        var nonce = Guid.NewGuid().ToString("D");
        const string sensitivePathSegment = "5551239876";
        var first = CreateAuthenticatedMutation(
            nonce,
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString()
        );
        first.Request.Path = $"/v1/contacts/{sensitivePathSegment}";
        var replay = CreateAuthenticatedMutation(
            nonce,
            first.Request.Headers["X-Request-Timestamp"]!
        );
        replay.Request.Path = first.Request.Path;

        await middleware.InvokeAsync(first, cache);
        await middleware.InvokeAsync(replay, cache);

        Assert.Equal(StatusCodes.Status409Conflict, replay.Response.StatusCode);
        Assert.NotEmpty(logger.Messages);
        Assert.DoesNotContain(
            logger.Messages,
            message => message.Contains(nonce, StringComparison.Ordinal)
        );
        Assert.DoesNotContain(
            logger.Messages,
            message => message.Contains(sensitivePathSegment, StringComparison.Ordinal)
        );
    }

    [Fact]
    public async Task Cache_failure_returns_sanitized_unavailable_without_invoking_endpoint()
    {
        var cache = Substitute.For<ICacheService>();
        cache
            .TryAddAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Task.FromException<bool>(new InvalidOperationException("synthetic cache details"))
            );
        var passedRequests = 0;
        var middleware = new ReplayProtectionMiddleware(
            _ =>
            {
                Interlocked.Increment(ref passedRequests);
                return Task.CompletedTask;
            },
            NullLogger<ReplayProtectionMiddleware>.Instance
        );
        var nonce = Guid.NewGuid().ToString("D");
        var context = CreateAuthenticatedMutation(
            nonce,
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString()
        );

        await middleware.InvokeAsync(context, cache);

        var body = await ReadBodyAsync(context);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
        Assert.Contains("REPLAY_PROTECTION_UNAVAILABLE", body);
        Assert.DoesNotContain("synthetic cache details", body, StringComparison.Ordinal);
        Assert.DoesNotContain(nonce, body, StringComparison.Ordinal);
        Assert.Equal(0, passedRequests);
    }

    [Fact]
    public async Task Request_cancellation_during_nonce_claim_propagates_without_invoking_endpoint()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var cache = Substitute.For<ICacheService>();
        cache
            .TryAddAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromCanceled<bool>(cancellation.Token));
        var passedRequests = 0;
        var middleware = new ReplayProtectionMiddleware(
            _ =>
            {
                Interlocked.Increment(ref passedRequests);
                return Task.CompletedTask;
            },
            NullLogger<ReplayProtectionMiddleware>.Instance
        );
        var context = CreateAuthenticatedMutation(
            Guid.NewGuid().ToString("D"),
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString()
        );
        context.RequestAborted = cancellation.Token;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            middleware.InvokeAsync(context, cache)
        );

        Assert.Equal(0, passedRequests);
    }

    private static DefaultHttpContext CreateAuthenticatedMutation(string nonce, string timestamp)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = "/v1/test-mutation";
        context.Response.Body = new MemoryStream();
        context.Request.Headers["X-Request-Timestamp"] = timestamp;
        context.Request.Headers["X-Request-Nonce"] = nonce;
        context.User = new ClaimsPrincipal(
            new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())],
                "test"
            )
        );
        return context;
    }

    private static async Task<string> ReadBodyAsync(HttpContext context)
    {
        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);
        return await reader.ReadToEndAsync();
    }

    private sealed class RecordingLogger : ILogger<ReplayProtectionMiddleware>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => NullScope.Instance;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        )
        {
            Messages.Add(formatter(state, exception));
        }
    }

    private sealed class NullScope : IDisposable
    {
        public static NullScope Instance { get; } = new();

        public void Dispose() { }
    }
}
