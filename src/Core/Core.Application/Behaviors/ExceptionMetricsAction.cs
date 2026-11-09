using System.Diagnostics;
using System.Diagnostics.Metrics;
using AstraFlow.Mediator;
using Microsoft.Extensions.Logging;

namespace Core.Application.Behaviors;

/// <summary>
/// AstraFlow v1.6.0 <see cref="IRequestExceptionAction{TRequest,TResponse,TException}"/> that
/// records exception metrics to OpenTelemetry and the structured logger on any
/// unhandled exception in the pipeline.
///
/// <para>
/// This is an "action" (fire-and-forget) — it does NOT suppress the exception.
/// It runs alongside any <see cref="IRequestExceptionHandler{TRequest,TResponse,TException}"/>
/// and always completes before propagation.
/// </para>
/// </summary>
public sealed class ExceptionMetricsAction<TRequest, TResponse, TException>
    : IRequestExceptionAction<TRequest, TResponse, TException>
    where TRequest : IQuery<TResponse>
    where TException : Exception
{
    private static readonly Meter _meter = new("Scripe.Application", "1.0.0");
    private static readonly Counter<long> _exceptionCounter = _meter.CreateCounter<long>(
        "scripe.request.exceptions",
        description: "Number of exceptions thrown during request handling"
    );

    private readonly ILogger<ExceptionMetricsAction<TRequest, TResponse, TException>> _logger;

    public ExceptionMetricsAction(
        ILogger<ExceptionMetricsAction<TRequest, TResponse, TException>> logger
    )
    {
        _logger = logger;
    }

    public Task Execute(TRequest request, TException exception, CancellationToken cancellationToken)
    {
        var requestType = typeof(TRequest).Name;
        var exceptionType = exception.GetType().Name;

        // Increment OpenTelemetry counter with request + exception type tags
        _exceptionCounter.Add(
            1,
            new KeyValuePair<string, object?>("request.type", requestType),
            new KeyValuePair<string, object?>("exception.type", exceptionType)
        );

        // Tag the current Activity span with exception info
        Activity
            .Current?.SetTag("scripe.exception.type", exceptionType)
            .SetTag("scripe.request.type", requestType)
            .SetStatus(ActivityStatusCode.Error, exception.Message);

        _logger.LogError(
            exception,
            "[ExceptionMetrics] {RequestType} threw {ExceptionType}: {Message}",
            requestType,
            exceptionType,
            exception.Message
        );

        return Task.CompletedTask;
    }
}
