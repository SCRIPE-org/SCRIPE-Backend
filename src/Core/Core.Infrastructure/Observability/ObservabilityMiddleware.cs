using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Core.Infrastructure.Observability;

/// <summary>
/// Middleware that enriches OpenTelemetry trace spans with platform-specific tags
/// and records custom metrics (request count, duration, error count).
///
/// Placement: after UseCorrelationId(), before UseAuthentication().
/// Pre-auth tags (correlation, module) are set before _next().
/// Post-auth tags (user, tenant) are set in the finally block after auth has populated claims.
/// </summary>
public class ObservabilityMiddleware
{
    private readonly RequestDelegate _next;
    private static readonly string s_moduleName =
        Environment.GetEnvironmentVariable("MODULE_NAME") ?? "";
    private static readonly string s_architectureMode = string.IsNullOrEmpty(s_moduleName)
        ? "Monolith"
        : "Microservice";

    public ObservabilityMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var stopwatch = Stopwatch.StartNew();
        var activity = Activity.Current;
        var route = context.Request.Path.Value ?? "/";
        var method = context.Request.Method;

        // ── Pre-auth tags (available immediately) ──
        if (activity != null)
        {
            activity.SetTag($"{ScripeDiagnostics.MetricsPrefix}.architecture", s_architectureMode);

            if (!string.IsNullOrEmpty(s_moduleName))
            {
                activity.SetTag($"{ScripeDiagnostics.MetricsPrefix}.module", s_moduleName);
            }
            else
            {
                // Monolith: detect module from route
                var module = DetectModule(route);
                if (module != null)
                {
                    activity.SetTag($"{ScripeDiagnostics.MetricsPrefix}.module", module);
                }
            }

            // Correlation ID (set by CorrelationIdMiddleware upstream)
            if (context.Items.TryGetValue("CorrelationId", out var correlationId))
            {
                activity.SetTag(
                    $"{ScripeDiagnostics.MetricsPrefix}.correlation_id",
                    correlationId?.ToString()
                );
            }
        }

        try
        {
            await _next(context);
        }
        finally
        {
            stopwatch.Stop();
            var statusCode = context.Response.StatusCode;

            // ── Post-auth tags (claims are now populated) ──
            if (activity != null)
            {
                var userId =
                    context.User?.FindFirst("sub")?.Value
                    ?? context.User?.FindFirst("UserId")?.Value;
                if (userId != null)
                {
                    activity.SetTag($"{ScripeDiagnostics.MetricsPrefix}.user_id", userId);
                }

                var tenantId =
                    context.User?.Identity?.IsAuthenticated == true
                        ? context.User.FindFirst("tenantId")?.Value
                            ?? context.User.FindFirst("TenantId")?.Value
                        : null;
                if (!string.IsNullOrWhiteSpace(tenantId))
                {
                    activity.SetTag($"{ScripeDiagnostics.MetricsPrefix}.tenant_id", tenantId);
                }

                activity.SetTag("http.response.status_code", statusCode);
            }

            // ── Metrics ──
            var tags = new TagList
            {
                { "http.method", method },
                { "http.route", route },
                { "http.status_code", statusCode },
            };

            ScripeDiagnostics.RequestCount.Add(1, tags);
            ScripeDiagnostics.RequestDuration.Record(stopwatch.Elapsed.TotalMilliseconds, tags);

            if (statusCode >= 500)
            {
                ScripeDiagnostics.ErrorCount.Add(1, tags);
                activity?.SetStatus(ActivityStatusCode.Error, $"HTTP {statusCode}");
            }
            else if (statusCode == 401 || statusCode == 403)
            {
                ScripeDiagnostics.AuthFailureCount.Add(1, tags);
            }
        }
    }

    /// <summary>
    /// Detect which module is handling the request based on the route.
    /// Only used in monolith mode where MODULE_NAME is not set.
    /// </summary>
    private static string? DetectModule(string path)
    {
        if (!path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
            return null;

        // Extract the controller segment: /api/v1/{controller}/...
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length < 3)
            return null;

        var controller = segments[2].ToLowerInvariant();

        return controller switch
        {
            "admins"
            or "auth"
            or "roles"
            or "tenants"
            or "permissions"
            or "users"
            or "menus"
            or "notifications" => "Identity",
            "audit" or "audit-logs" => "Core",
            _ => controller, // Return the controller name as-is for unknown modules
        };
    }
}

/// <summary>
/// Extension method to register the observability middleware.
/// </summary>
public static class ObservabilityMiddlewareExtensions
{
    /// <summary>
    /// Adds platform observability middleware. Place after UseCorrelationId()
    /// and before UseAuthentication().
    /// </summary>
    public static IApplicationBuilder UseObservabilityMiddleware(this IApplicationBuilder app)
    {
        return app.UseMiddleware<ObservabilityMiddleware>();
    }
}
