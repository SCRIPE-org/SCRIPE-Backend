using System.Runtime.CompilerServices;
using AstraFlow.Mediator;
using Microsoft.Extensions.Logging;

namespace Core.Application.Behaviors;

/// <summary>
/// AstraFlow v1.6.0 <see cref="IStreamPipelineBehavior{TRequest,TResponse}"/> that
/// logs stream request initiation and yields-to completion with item count tracking.
///
/// <para>
/// Wraps every <see cref="IStreamRequest{TResponse}"/> handler. For each stream:
/// <list type="number">
///   <item>Logs stream start with request metadata</item>
///   <item>Yields items through from the inner handler, counting them</item>
///   <item>Logs stream completion with total item count and duration</item>
/// </list>
/// </para>
/// </summary>
public sealed class StreamLoggingBehavior<TRequest, TResponse>
    : IStreamPipelineBehavior<TRequest, TResponse>
    where TRequest : IStreamRequest<TResponse>
{
    private readonly ILogger<StreamLoggingBehavior<TRequest, TResponse>> _logger;

    public StreamLoggingBehavior(ILogger<StreamLoggingBehavior<TRequest, TResponse>> logger)
    {
        _logger = logger;
    }

    public async IAsyncEnumerable<TResponse> Handle(
        TRequest request,
        StreamHandlerDelegate<TResponse> next,
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        var requestType = typeof(TRequest).Name;
        var startedAt = DateTime.UtcNow;
        var itemCount = 0;

        _logger.LogDebug("[Stream] Starting {RequestType}", requestType);

        await foreach (var item in next().WithCancellation(cancellationToken))
        {
            itemCount++;
            yield return item;
        }

        var elapsed = DateTime.UtcNow - startedAt;

        _logger.LogDebug(
            "[Stream] Completed {RequestType} — {ItemCount} items in {ElapsedMs}ms",
            requestType,
            itemCount,
            elapsed.TotalMilliseconds
        );
    }
}
