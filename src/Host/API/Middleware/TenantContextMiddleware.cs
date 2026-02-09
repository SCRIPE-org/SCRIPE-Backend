using System.Net;
using Core.Application.Abstractions;

namespace API.Middleware;

/// <summary>
/// Middleware that validates tenant context switching permission.
/// Returns 403 Forbidden when X-Tenant-Context header is provided but user lacks tenants.drill_down permission.
/// This prevents silent failures and forces the frontend to exit drill-down mode.
/// </summary>
public class TenantContextMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<TenantContextMiddleware> _logger;

    private const string TenantContextHeader = "X-Tenant-Context";
    private const string DrillDownPermission = "tenants.drill_down";

    public TenantContextMiddleware(RequestDelegate next, ILogger<TenantContextMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, ICurrentUser currentUser)
    {
        // Check if X-Tenant-Context header is present
        var tenantContextHeader = context.Request.Headers[TenantContextHeader].FirstOrDefault();
        
        if (!string.IsNullOrEmpty(tenantContextHeader))
        {
            // User is trying to drill down - validate permission
            if (!currentUser.HasPermission(DrillDownPermission))
            {
                _logger.LogWarning(
                    "User {UserId} attempted tenant context switch to '{TenantContext}' without {Permission} permission",
                    currentUser.Id,
                    tenantContextHeader,
                    DrillDownPermission);

                context.Response.StatusCode = (int)HttpStatusCode.Forbidden;
                context.Response.ContentType = "application/json";
                
                var error = new
                {
                    error = "TENANT_CONTEXT_FORBIDDEN",
                    message = "You do not have permission to switch tenant context. Missing permission: tenants.drill_down",
                    code = 403
                };
                
                await context.Response.WriteAsJsonAsync(error);
                return;
            }
        }

        await _next(context);
    }
}

/// <summary>
/// Extension method for registering TenantContextMiddleware
/// </summary>
public static class TenantContextMiddlewareExtensions
{
    public static IApplicationBuilder UseTenantContextValidation(this IApplicationBuilder app)
    {
        return app.UseMiddleware<TenantContextMiddleware>();
    }
}
