
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace API.Middleware;

/// <summary>
/// Middleware that enforces the "must change password" requirement.
/// When the JWT contains the "mcp" (must-change-password) claim set to "true",
/// ALL API requests are blocked with 403 except for a small whitelist of endpoints
/// that allow the admin to change their password and manage their session.
///
/// This is the backend enforcement layer — even if the frontend is bypassed,
/// the admin cannot access any system functionality until their password is changed.
/// </summary>
public sealed class MustChangePasswordMiddleware
{
    private readonly RequestDelegate _next;

    // Allowed endpoint patterns when mcp=true
    private static readonly Regex[] AllowedPatterns =
    [
        // Change own password
        new(@"^/api/v\d+/admins/[^/]+/change-password$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        // Get current user profile
        new(@"^/api/v\d+/auth/admin/me$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        // Refresh token
        new(@"^/api/v\d+/auth/admin/refresh$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        // Logout
        new(@"^/api/v\d+/auth/admin/logout$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        // Revoke tokens
        new(@"^/api/v\d+/auth/admin/revoke$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        // Also allow the non-versioned paths (when API versioning maps them)
        new(@"^/api/admins/[^/]+/change-password$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^/api/auth/admin/me$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^/api/auth/admin/refresh$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^/api/auth/admin/logout$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^/api/auth/admin/revoke$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        // Health checks are always allowed
        new(@"^/health", RegexOptions.IgnoreCase | RegexOptions.Compiled),
    ];

    public MustChangePasswordMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Only check authenticated requests
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var mcpClaim = context.User.FindFirst("mcp")?.Value;
            if (mcpClaim == "true")
            {
                var path = context.Request.Path.Value ?? "";

                // Check if the request path is in the allowed list
                var isAllowed = AllowedPatterns.Any(pattern => pattern.IsMatch(path));

                if (!isAllowed)
                {
                    context.Response.StatusCode = (int)HttpStatusCode.Forbidden;
                    context.Response.ContentType = "application/json";

                    var response = new
                    {
                        error = "Password change required before accessing the system.",
                        code = "MustChangePassword",
                    };

                    await context.Response.WriteAsync(JsonSerializer.Serialize(response));
                    return;
                }
            }
        }

        await _next(context);
    }
}
