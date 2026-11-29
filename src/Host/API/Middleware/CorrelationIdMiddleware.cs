using System.Diagnostics;
using Serilog.Context;

namespace API.Middleware;

/// <summary>
/// Middleware that ensures every request has a Correlation ID.
/// If the client sends X-Correlation-ID header, it's used; otherwise, one is generated.
/// The ID is pushed to Serilog context and OpenTelemetry Activity so all logs and traces include it.
/// </summary>
public class CorrelationIdMiddleware
{
    private const string CorrelationIdHeader = "X-Correlation-ID";
    private readonly RequestDelegate _next;

    public CorrelationIdMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Get existing correlation ID from header or generate new one
        var correlationId =
            context.Request.Headers[CorrelationIdHeader].FirstOrDefault()
            ?? Guid.NewGuid().ToString("N")[..8]; // Short 8-char ID

        // Store in HttpContext for downstream access
        context.Items["CorrelationId"] = correlationId;

        // Add to response headers so client can see it
        context.Response.Headers[CorrelationIdHeader] = correlationId;

        // Bridge to OpenTelemetry: tag the current trace span with our correlation ID
        var activity = Activity.Current;
        if (activity != null)
        {
            activity.SetTag(
                $"{Core.Infrastructure.Observability.ScripeDiagnostics.MetricsPrefix}.correlation_id",
                correlationId
            );
        }

        // Push to Serilog context - ALL logs in this request will include this ID
        using (LogContext.PushProperty("CorrelationId", correlationId))
        // Also push TraceId/SpanId from OTel so logs correlate with traces
        using (LogContext.PushProperty("TraceId", activity?.TraceId.ToString() ?? ""))
        using (LogContext.PushProperty("SpanId", activity?.SpanId.ToString() ?? ""))
        {
            await _next(context);
        }
    }
}

/// <summary>
/// Extension methods for Correlation ID middleware
/// </summary>
public static class CorrelationIdMiddlewareExtensions
{
    /// <summary>
    /// Use Correlation ID middleware. Should be called early in the pipeline.
    /// </summary>
    public static IApplicationBuilder UseCorrelationId(this IApplicationBuilder app)
    {
        return app.UseMiddleware<CorrelationIdMiddleware>();
    }
}
