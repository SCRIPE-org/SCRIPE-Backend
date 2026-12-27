using System.Diagnostics;
using System.Security.Claims;
using Core.Application.Abstractions;
using Core.Application.Options;
using Core.Domain.Entities;
using Microsoft.Extensions.Options;

namespace API.Middleware;

/// <summary>
/// Middleware that logs API requests for auditing and analytics.
/// Captures: endpoint, method, status code, duration, user, IP, etc.
///
/// Skips logging successful GET requests by default (configurable via AuditOptions).
/// Always logs mutations (POST/PUT/PATCH/DELETE) and errors (4xx/5xx).
///
/// IMPORTANT: All user/context info is captured on the request thread
/// BEFORE dispatching to background. HttpContext is NOT safe to access
/// inside Task.Run since it may already be disposed.
/// </summary>
public class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _logger;
    private readonly AuditOptions _auditOptions;
    private readonly IServiceScopeFactory? _scopeFactory;

    public RequestLoggingMiddleware(
        RequestDelegate next,
        ILogger<RequestLoggingMiddleware> logger,
        IOptions<AuditOptions> auditOptions,
        IServiceScopeFactory? scopeFactory = null
    )
    {
        _next = next;
        _logger = logger;
        _auditOptions = auditOptions.Value;
        _scopeFactory = scopeFactory;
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
        var userAgent = context.Request.Headers.UserAgent.FirstOrDefault();

        // Capture user claims before HttpContext is disposed
        var user = context.User;
        Guid? userId = null;
        Guid? tenantId = null;
        string? username = null;
        bool isOperationalUser = false;

        if (user?.Identity?.IsAuthenticated == true)
        {
            var userIdClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            userId = Guid.TryParse(userIdClaim, out var uid) ? uid : null;

            var tenantIdClaim = user.FindFirst("tenantId")?.Value;
            tenantId = Guid.TryParse(tenantIdClaim, out var tid) ? tid : null;

            username = user.FindFirst(ClaimTypes.Name)?.Value;
            isOperationalUser = user.FindFirst("operational_user")?.Value == "true";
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

            // Capture EffectiveTenantId (honors X-Tenant-Context) and identity before scope disposal.
            var currentUser = context.RequestServices?.GetService<ICurrentUser>();
            if (currentUser is not null)
            {
                tenantId = currentUser.EffectiveTenantId ?? tenantId;
                userId ??= currentUser.Id;
                username ??= currentUser.Username;
                isOperationalUser = isOperationalUser || currentUser.IsOperationalUser;
            }

            // Only log if: (a) not a successful GET, or (b) GET logging is enabled
            var isSuccessfulGet =
                method.Equals("GET", StringComparison.OrdinalIgnoreCase) && statusCode < 400;
            var shouldLog = !isSuccessfulGet || _auditOptions.LogGetRequests;

            if (shouldLog)
            {
                // Build the audit log on the request thread with all captured values
                var log = new AuditLog
                {
                    Id = Guid.NewGuid(),
                    EventType = DeriveEventType(method, statusCode),
                    HttpMethod = method,
                    Endpoint = path,
                    EntityType = ExtractEntityType(path),
                    StatusCode = statusCode,
                    DurationMs = elapsedMs,
                    IsSuccess = statusCode < 400,
                    CorrelationId = correlationId,
                    UserId = userId,
                    TenantId = tenantId,
                    Username = username,
                    IsOperationalUser = isOperationalUser,
                    IpAddress = ipAddress,
                    UserAgent = userAgent,
                    Timestamp = DateTime.UtcNow,
                };

                var scopeFactory = _scopeFactory
                    ?? context.RequestServices?.GetService<IServiceScopeFactory>();

                // Fire and forget — open a fresh DI scope instead of capturing the request-scoped IAuditService
                _ = Task.Run(async () =>
                {
                    try
                    {
                        if (scopeFactory is not null)
                        {
                            using var scope = scopeFactory.CreateScope();
                            var scopedAudit = scope.ServiceProvider.GetService<IAuditService>();
                            if (scopedAudit is not null)
                            {
                                await scopedAudit.WriteLogAsync(log);
                            }
                        }
                        else
                        {
                            await auditService.WriteLogAsync(log);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to log request audit for {Path}", path);
                    }
                });
            }
        }
    }

    // P1.8: Static set — avoids per-request array allocation
    private static readonly string[] s_skippedPaths =
    [
        "/health",
        "/swagger",
        "/favicon.ico",
        "/_framework",
        "/_blazor",
        "/hubs", // SignalR negotiate/connect — infrastructure, not audit-worthy
    ];

    private static bool ShouldSkipLogging(PathString path)
    {
        return s_skippedPaths.Any(p =>
            path.StartsWithSegments(p, StringComparison.OrdinalIgnoreCase)
        );
    }

    /// <summary>
    /// Derives the audit event type from HTTP method and response status code.
    /// </summary>
    private static string DeriveEventType(string method, int statusCode)
    {
        // Error status codes take priority
        if (statusCode == 401 || statusCode == 403)
            return AuditEventTypes.AccessDenied;

        if (statusCode >= 500)
            return AuditEventTypes.Error;

        // Successful mutations
        if (statusCode < 400)
        {
            return method.ToUpperInvariant() switch
            {
                "POST" => AuditEventTypes.Create,
                "PUT" or "PATCH" => AuditEventTypes.Update,
                "DELETE" => AuditEventTypes.Delete,
                _ => AuditEventTypes.Request,
            };
        }

        // 4xx errors (other than 401/403)
        return AuditEventTypes.Request;
    }

    /// <summary>
    /// Extracts a human-readable entity type from the API path.
    /// e.g., "/api/users/123" → "User", "/api/roles" → "Role"
    /// </summary>
    private static string? ExtractEntityType(string path)
    {
        // Skip non-API paths
        if (!path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
            return null;

        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        // segments[0] = "api", segments[1] = resource name
        if (segments.Length < 2)
            return null;

        var resource = segments[1].ToLowerInvariant();

        // Map plural API resource names to singular entity type names
        return resource switch
        {
            "users" => "User",
            "roles" => "Role",
            "tenants" => "Tenant",
            "customer-accounts" => "CustomerAccount",
            "menus" or "menu-items" => "Menu",
            "permissions" => "Permission",
            "auth" => "Auth",
            "dashboard" => "Dashboard",
            "audit" or "audit-logs" => "AuditLog",
            _ => Singularize(resource),
        };
    }

    /// <summary>
    /// Simple singularization: removes trailing 's' and capitalizes.
    /// </summary>
    private static string Singularize(string plural)
    {
        var name = plural.TrimEnd('s');
        if (name.Length == 0)
            return plural;
        return char.ToUpperInvariant(name[0]) + name[1..];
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
