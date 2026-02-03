using System.Diagnostics;
using Core.Application.Abstractions;

namespace API.Middleware;

/// <summary>
/// Middleware that logs all API requests for auditing and analytics.
/// Captures: endpoint, method, status code, duration, user, IP, etc.
/// </summary>
public class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _logger;

    public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, IAuditService auditService)
    {
        // Skip logging for certain paths
        if (ShouldSkipLogging(context.Request.Path))
        {
            await _next(context);
            return;
        }

        var stopwatch = Stopwatch.StartNew();
        var correlationId = context.Items["CorrelationId"]?.ToString();

        try
        {
            await _next(context);
        }
        finally
        {
            stopwatch.Stop();

            // IMPORTANT: Capture values BEFORE Task.Run since HttpContext may be disposed after await
            var method = context.Request.Method;
            var path = context.Request.Path.Value ?? "/";
            var statusCode = context.Response.StatusCode;
            var elapsedMs = stopwatch.ElapsedMilliseconds;

            // Log the request asynchronously (fire and forget)
            _ = Task.Run(async () =>
            {
                try
                {
                    await auditService.LogRequestAsync(
                        method,
                        path,
                        statusCode,
                        elapsedMs,
                        correlationId
                    );
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to log request audit");
                }
            });
        }
    }

    private static bool ShouldSkipLogging(PathString path)
    {
        var skippedPaths = new[]
        {
            "/health",
            "/swagger",
            "/favicon.ico",
            "/_framework",
            "/_blazor",
        };

        return skippedPaths.Any(p =>
            path.StartsWithSegments(p, StringComparison.OrdinalIgnoreCase)
        );
    }
}

/// <summary>
/// Extension methods for RequestLoggingMiddleware
/// </summary>
public static class RequestLoggingMiddlewareExtensions
{
    /// <summary>
    /// Use request logging middleware for API auditing.
    /// Should be placed after authentication but before endpoint routing.
    /// </summary>
    public static IApplicationBuilder UseRequestLogging(this IApplicationBuilder app)
    {
        return app.UseMiddleware<RequestLoggingMiddleware>();
    }
}
