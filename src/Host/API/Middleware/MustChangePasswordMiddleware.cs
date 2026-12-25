using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Core.Application.Common;
using Core.Application.Localization;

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
public sealed partial class MustChangePasswordMiddleware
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
        MyRegex(),
        // Force password change on first login (MMC-parity flow)
        MyRegex1(),
        // Get current principal profile
        MyRegex2(),
        // Refresh token (admin + user active routes)
        MyRegex3(),
        MyRegex4(),
        // Logout
        MyRegex5(),
        MyRegex6(),
        // Revoke tokens
        MyRegex7(),
        // Also allow the non-versioned paths (when API versioning maps them)
        MyRegex8(),
        MyRegex9(),
        MyRegex10(),
        MyRegex11(),
        MyRegex12(),
        MyRegex13(),
        MyRegex14(),
        MyRegex15(),
        // Health checks are always allowed
        MyRegex16(),
        // CustomerAccount auth parity & dynamic password policy / branding bootstrap
        CustomerAccountChangePasswordRegex(),
        CustomerAccountForceChangePasswordRegex(),
        CustomizationResolveRegex(),
        SudoStepUpRegex(),
    ];

    private static readonly Regex[] ReadOnlyAllowedPatterns =
    [
        CustomerAccountCurrentRegex(),
        PasswordPolicyRegex(),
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
                var isReadRequest =
                    HttpMethods.IsGet(context.Request.Method)
                    || HttpMethods.IsHead(context.Request.Method);
                var isAllowed =
                    AllowedPatterns.Any(pattern => pattern.IsMatch(path))
                    || (
                        isReadRequest
                        && ReadOnlyAllowedPatterns.Any(pattern => pattern.IsMatch(path))
                    );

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
                        ErrorCodes.MustChangePassword,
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

    [GeneratedRegex(
        @"^/api/v\d+/admins/[^/]+/change-password$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex MyRegex();

    [GeneratedRegex(
        @"^/api/v\d+/auth/admin/force-change-password$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex MyRegex1();

    [GeneratedRegex(
        @"^/api/v\d+/auth/admin/principal$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex MyRegex2();

    [GeneratedRegex(
        @"^/api/v\d+/auth/admin/refresh$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex MyRegex3();

    [GeneratedRegex(
        @"^/api/v\d+/auth/customer-account/refresh$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex MyRegex4();

    [GeneratedRegex(
        @"^/api/v\d+/auth/admin/logout$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex MyRegex5();

    [GeneratedRegex(
        @"^/api/v\d+/auth/customer-account/logout$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex MyRegex6();

    [GeneratedRegex(
        @"^/api/v\d+/auth/admin/revoke$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex MyRegex7();

    [GeneratedRegex(
        @"^/api/admins/[^/]+/change-password$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex MyRegex8();

    [GeneratedRegex(
        @"^/api/auth/admin/force-change-password$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex MyRegex9();

    [GeneratedRegex(
        @"^/api/auth/admin/principal$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex MyRegex10();

    [GeneratedRegex(
        @"^/api/auth/admin/refresh$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex MyRegex11();

    [GeneratedRegex(
        @"^/api/auth/customer-account/refresh$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex MyRegex12();

    [GeneratedRegex(
        @"^/api/auth/admin/logout$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex MyRegex13();

    [GeneratedRegex(
        @"^/api/auth/customer-account/logout$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex MyRegex14();

    [GeneratedRegex(
        @"^/api/auth/admin/revoke$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex MyRegex15();

    [GeneratedRegex(@"^/health", RegexOptions.IgnoreCase | RegexOptions.Compiled, "en-US")]
    private static partial Regex MyRegex16();

    [GeneratedRegex(
        @"^/api/(?:v\d+/)?auth/customer-account/change-password$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex CustomerAccountChangePasswordRegex();

    [GeneratedRegex(
        @"^/api/(?:v\d+/)?auth/customer-account/force-change-password$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex CustomerAccountForceChangePasswordRegex();

    [GeneratedRegex(
        @"^/api/(?:v\d+/)?customer-accounts/current$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex CustomerAccountCurrentRegex();

    [GeneratedRegex(
        @"^/api/(?:v\d+/)?auth/(?:admin|customer-account)/password-policy$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex PasswordPolicyRegex();

    [GeneratedRegex(
        @"^/api/(?:v\d+/)?customization/resolve$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex CustomizationResolveRegex();

    [GeneratedRegex(
        @"^/api/(?:v\d+/)?auth/(?:sudo/(?:status|verify|lock|passkey/begin)|passkeys/sudo(?:/begin|-verify))$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex SudoStepUpRegex();
}
