using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Core.Application.Common;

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

    // JsonSerializer.Serialize(obj) with no explicit options defaults to PascalCase
    // property names (JsonSerializerOptions.Default), not the camelCase the rest of the
    // API emits via the MVC pipeline's configured JSON formatter. Confirmed live: without
    // this, the body came back as {"StatusCode":403,"ErrorCode":...} and the frontend's
    // `data.errorCode` check (lowercase) never matched, falling through to the same
    // hard-redirect-to-/not-authorized behavior this fix was meant to eliminate.
    private static readonly JsonSerializerOptions CamelCaseOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    // Allowed endpoint patterns when mcp=true
    private static readonly Regex[] AllowedPatterns =
    [
        // Change own password
        new(
            @"^/api/v\d+/admins/[^/]+/change-password$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled
        ),
        // Force password change on first login (MMC-parity flow)
        new(
            @"^/api/v\d+/auth/admin/force-change-password$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled
        ),
        // Get current principal profile
        new(@"^/api/v\d+/auth/admin/principal$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        // Refresh token (admin + user active routes)
        new(@"^/api/v\d+/auth/admin/refresh$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^/api/v\d+/auth/user/refresh$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        // Logout
        new(@"^/api/v\d+/auth/admin/logout$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^/api/v\d+/auth/user/logout$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        // Revoke tokens
        new(@"^/api/v\d+/auth/admin/revoke$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        // Also allow the non-versioned paths (when API versioning maps them)
        new(
            @"^/api/admins/[^/]+/change-password$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled
        ),
        new(
            @"^/api/auth/admin/force-change-password$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled
        ),
        new(@"^/api/auth/admin/principal$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^/api/auth/admin/refresh$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^/api/auth/user/refresh$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^/api/auth/admin/logout$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"^/api/auth/user/logout$", RegexOptions.IgnoreCase | RegexOptions.Compiled),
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
        // SignalR's client library POSTs to /hubs/*/negotiate internally and can't be made
        // to skip that call while mcp=true — blocking it here just breaks the connection
        // with an unhandled 403 instead of gracefully doing nothing. ReplayProtectionMiddleware,
        // RequestLoggingMiddleware, and CsrfMiddleware already carve out this exact path for
        // the same reason; this was the one pipeline stage missing it.
        if (context.Request.Path.StartsWithSegments("/hubs", StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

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

                    // Must match the app-wide ErrorResponse shape (statusCode/errorCode/message).
                    // The frontend's 403 handler only treats a response as a surfaceable
                    // business-rule rejection when it has an `errorCode` field — anything else
                    // falls through to a hard redirect to /not-authorized (see api.service.ts).
                    // The old { error, code } shape here had no `errorCode`, so it always fell
                    // through — even requests to /change-password itself got redirected away
                    // before the admin could ever act on the must-change-password prompt.
                    var response = new ErrorResponse(
                        (int)HttpStatusCode.Forbidden,
                        "MUST_CHANGE_PASSWORD",
                        "Password change required before accessing the system."
                    );

                    await context.Response.WriteAsync(
                        JsonSerializer.Serialize(response, CamelCaseOptions)
                    );
                    return;
                }
            }
        }

        await _next(context);
    }
}
