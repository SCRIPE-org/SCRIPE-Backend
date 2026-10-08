using System.Diagnostics;
using AstraFlow.Mediator;
using Microsoft.Extensions.Logging;

namespace Core.Application.Behaviors;

/// <summary>
/// AstraFlow pipeline behavior for logging requests and responses.
/// Logs request start, completion time, and any errors.
/// </summary>
/// <typeparam name="TRequest">The request type</typeparam>
/// <typeparam name="TResponse">The response type</typeparam>
/// <summary>
/// Represents the LoggingBehavior type.
/// </summary>
public sealed class LoggingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly ILogger<LoggingBehavior<TRequest, TResponse>> _logger;

    public LoggingBehavior(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    {
        _logger = logger;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken
    )
    {
        var requestName = typeof(TRequest).Name;
        // P2.8: Use distributed trace ID for correlation (ties to HTTP request trace)
        var requestId = Activity.Current?.Id ?? Guid.NewGuid().ToString()[..8];

        _logger.LogInformation("[{RequestId}] Starting {RequestName}", requestId, requestName);

        var stopwatch = Stopwatch.StartNew();

        try
        {
            var response = await next();

            stopwatch.Stop();

            _logger.LogInformation(
                "[{RequestId}] Completed {RequestName} in {ElapsedMs}ms",
                requestId,
                requestName,
                stopwatch.ElapsedMilliseconds
            );

            return response;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();

            _logger.LogError(
                ex,
                "[{RequestId}] Failed {RequestName} after {ElapsedMs}ms",
                requestId,
                requestName,
                stopwatch.ElapsedMilliseconds
            );

            throw;
        }
    }
}
