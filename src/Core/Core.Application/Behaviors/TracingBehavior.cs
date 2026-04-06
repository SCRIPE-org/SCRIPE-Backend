using System.Diagnostics;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Core.Application.Behaviors;

/// <summary>
/// MediatR pipeline behavior that creates OpenTelemetry trace spans for every command/query.
/// 
/// Creates a child span under the current HTTP request trace, providing:
/// - Per-handler visibility in Jaeger/Aspire Dashboard
/// - Module auto-detection from handler namespace
/// - Duration tracking
/// - Error attribution
/// - Request type classification (Command vs Query)
///
/// Pipeline order: Logging → Tracing → Caching → Validation → FeatureCheck → Handler
/// </summary>
public sealed class TracingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    // Use the same ActivitySource as NexoraDiagnostics to ensure traces are captured
    // by the configured OpenTelemetry exporter
    private static readonly ActivitySource s_activitySource = new("NEXORA.MediatR", "1.0.0");

    private readonly ILogger<TracingBehavior<TRequest, TResponse>> _logger;

    public TracingBehavior(ILogger<TracingBehavior<TRequest, TResponse>> logger)
    {
        _logger = logger;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var requestType = typeof(TRequest);
        var requestName = requestType.Name;
        var fullName = requestType.FullName ?? requestName;

        // Classify: Command vs Query (naming convention based)
        var operationType = requestName.Contains("Query", StringComparison.Ordinal) ? "Query" : "Command";

        // Auto-detect module from namespace: "Identity.Application.Commands.CreateAdmin" → "Identity"
        var module = DetectModule(fullName);

        // Create a child span under the current HTTP request's trace
        using var activity = s_activitySource.StartActivity(
            $"MediatR {operationType}: {requestName}",
            ActivityKind.Internal);

        if (activity is null)
        {
            // Tracing not enabled or sampled out — pass through
            return await next();
        }

        // ── Semantic tags (follow OpenTelemetry conventions) ──
        activity.SetTag("mediatr.request.name", requestName);
        activity.SetTag("mediatr.request.type", operationType);
        activity.SetTag("mediatr.request.fullname", fullName);
        activity.SetTag("nexora.module", module);

        // Add handler assembly info for debugging
        activity.SetTag("mediatr.handler.assembly", requestType.Assembly.GetName().Name);

        try
        {
            var response = await next();

            activity.SetStatus(ActivityStatusCode.Ok);

            return response;
        }
        catch (FluentValidation.ValidationException)
        {
            // Validation failures are expected — mark as OK with a tag
            activity.SetTag("mediatr.result", "validation_failed");
            activity.SetStatus(ActivityStatusCode.Ok, "Validation failed");
            throw;
        }
        catch (Exception ex)
        {
            // Unexpected errors — mark span as error
            activity.SetStatus(ActivityStatusCode.Error, ex.Message);
            activity.SetTag("mediatr.result", "error");
            activity.SetTag("error.type", ex.GetType().Name);
            activity.SetTag("error.message", ex.Message);

            // Record exception event on the span (visible in trace details)
            activity.AddEvent(new ActivityEvent("exception", tags: new ActivityTagsCollection
            {
                { "exception.type", ex.GetType().FullName },
                { "exception.message", ex.Message },
            }));

            throw;
        }
    }

    /// <summary>
    /// Auto-detect the originating module from the request's namespace.
    /// "Identity.Application.Commands.CreateAdmin.CreateAdminCommand" → "Identity"
    /// "Entitlements.Application.Queries.GetEditions" → "Entitlements"
    /// "Core.Application.Features.Email" → "Core"
    /// </summary>
    private static string DetectModule(string fullName)
    {
        if (string.IsNullOrEmpty(fullName))
            return "Unknown";

        // Split by '.' and take the first segment
        var firstDot = fullName.IndexOf('.');
        if (firstDot <= 0)
            return "Unknown";

        return fullName[..firstDot];
    }
}
