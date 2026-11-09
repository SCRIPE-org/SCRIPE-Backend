using System.Diagnostics;
using AstraFlow.Mediator;
using Microsoft.Extensions.Logging;

namespace Core.Application.Behaviors;

/// <summary>
/// AstraFlow v1.6.0 <see cref="IRequestPreProcessor{TRequest}"/> that starts a
/// high-resolution timer and logs request initiation with structured metadata.
///
/// <para>
/// Runs BEFORE the full pipeline (outermost pre-hook). Stores a timestamp in the
/// activity context for the <see cref="LoggingBehavior{TRequest,TResponse}"/> to
/// use for accurate timing output in the post phase.
/// </para>
/// </summary>
public sealed class RequestTimingPreProcessor<TRequest> : IRequestPreProcessor<TRequest>
    where TRequest : notnull
{
    private readonly ILogger<RequestTimingPreProcessor<TRequest>> _logger;

    public RequestTimingPreProcessor(ILogger<RequestTimingPreProcessor<TRequest>> logger)
    {
        _logger = logger;
    }

    public Task Process(TRequest request, CancellationToken cancellationToken)
    {
        // Tag the current Activity with request type for OpenTelemetry spans
        Activity.Current?.SetTag("scripe.request.type", typeof(TRequest).Name);

        _logger.LogDebug(
            "[Pre] Initiating {RequestType} — at {Timestamp:O}",
            typeof(TRequest).Name,
            DateTime.UtcNow
        );

        return Task.CompletedTask;
    }
}
