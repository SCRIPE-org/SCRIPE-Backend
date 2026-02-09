using System.Diagnostics;
using System.Security.Claims;
using Core.Application.Abstractions;
using Core.Domain.Entities;

namespace API.Middleware;

/// <summary>
/// Middleware that logs all API requests for auditing and analytics.
/// Captures: endpoint, method, status code, duration, user, IP, etc.
///
/// IMPORTANT: All user/context info is captured on the request thread
/// BEFORE dispatching to background. HttpContext is NOT safe to access
/// inside Task.Run since it may already be disposed.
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

        // ── Capture ALL context-dependent values NOW (on the request thread) ──
        var correlationId = context.Items["CorrelationId"]?.ToString();
        var method = context.Request.Method;
        var path = context.Request.Path.Value ?? "/";
        var ipAddress = context.Connection.RemoteIpAddress?.ToString();
        var userAgent = context.Request.Headers["User-Agent"].FirstOrDefault();

        // Capture user claims before HttpContext is disposed
        var user = context.User;
        Guid? userId = null;
        Guid? tenantId = null;
        string? username = null;
        bool isAdmin = false;

        if (user?.Identity?.IsAuthenticated == true)
        {
            var userIdClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            userId = Guid.TryParse(userIdClaim, out var uid) ? uid : null;

            var tenantIdClaim = user.FindFirst("tenantId")?.Value;
            tenantId = Guid.TryParse(tenantIdClaim, out var tid) ? tid : null;

            username = user.FindFirst(ClaimTypes.Name)?.Value;
            isAdmin = user.FindFirst("admin")?.Value == "true";
        }

        try
        {
            await _next(context);
        }
        finally
        {
            stopwatch.Stop();

            var statusCode = context.Response.StatusCode;
            var elapsedMs = stopwatch.ElapsedMilliseconds;

            // Build the audit log on the request thread with all captured values
            var log = new AuditLog
            {
                Id = Guid.NewGuid(),
                EventType = AuditEventTypes.Request,
                HttpMethod = method,
                Endpoint = path,
                StatusCode = statusCode,
                DurationMs = elapsedMs,
                IsSuccess = statusCode < 400,
                CorrelationId = correlationId,
                UserId = userId,
                TenantId = tenantId,
                Username = username,
                IsAdmin = isAdmin,
                IpAddress = ipAddress,
                UserAgent = userAgent,
                Timestamp = DateTime.UtcNow,
            };

            // Fire and forget — all values are already captured, no HttpContext access needed
            _ = Task.Run(async () =>
            {
                try
                {
                    await auditService.WriteLogAsync(log);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to log request audit for {Path}", path);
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
