using AstraFlow.Mediator;
using Microsoft.Extensions.Logging;

namespace Core.Application.Behaviors;

/// <summary>
/// AstraFlow v1.6.0 <see cref="IRequestPostProcessor{TRequest}"/> that
/// runs after successful handler execution for cache warming opportunities.
///
/// <para>
/// Currently emits a structured log at Trace level to enable cache warming
/// instrumentation. Concrete warming logic is implemented by subscribing modules
/// that can override or extend this via their own post-processors.
/// </para>
/// </summary>
public sealed class CacheWarmingPostProcessor<TRequest>
    : IRequestPostProcessor<TRequest>
    where TRequest : IRequest
{
    private readonly ILogger<CacheWarmingPostProcessor<TRequest>> _logger;

    public CacheWarmingPostProcessor(
        ILogger<CacheWarmingPostProcessor<TRequest>> logger)
    {
        _logger = logger;
    }

    public Task Process(
        TRequest request,
        CancellationToken cancellationToken)
    {
        // Emit a trace-level signal. Modules that want post-success cache warming
        // can register their own IRequestPostProcessor<TSpecificCommand>
        // which runs alongside this one.
        _logger.LogTrace(
            "[Post] {RequestType} completed — cache warming opportunity",
            typeof(TRequest).Name);

        return Task.CompletedTask;
    }
}
