using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Core.Application.Common;
using Core.Application.Localization;

namespace API.Middleware;

/// <summary>
/// Enforces mandatory two-factor / passkey enrollment when a tenant or edition policy requires
/// 2FA (<c>Identity.Require2FA</c> / <c>TenantSettings.Require2FA</c>) and the authenticated
/// principal has not yet enrolled. Runs after <see cref="MustChangePasswordMiddleware"/> so forced
/// password rotation completes cleanly prior to MFA enrollment without deadlocks.
/// </summary>
public sealed partial class RequireMfaEnrollmentMiddleware
{
    private readonly RequestDelegate _next;

    private static readonly JsonSerializerOptions CamelCaseOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private static readonly Regex[] AlwaysAllowedPatterns =
    [
        AuthSessionManagementRegex(),
        TwoFactorEnrollmentRegex(),
        PasskeyEnrollmentRegex(),
        SudoStepUpRegex(),
        HealthCheckRegex(),
    ];

    private static readonly Regex[] ReadOnlyBootstrapPatterns =
    [
        PrincipalProfileRegex(),
        AccountContextRegex(),
        AccountSecurityRegex(),
        PasskeysListRegex(),
        TwoFactorStatusRegex(),
        PasswordPolicyRegex(),
        CustomizationResolveRegex(),
    ];

    /// <summary>
    /// Initializes a new instance of <see cref="RequireMfaEnrollmentMiddleware"/>.
    /// </summary>
    public RequireMfaEnrollmentMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    /// <summary>
    /// Blocks general API access with HTTP 403 <c>MFA_ENROLLMENT_REQUIRED</c> while
    /// <c>mfa_enroll=true</c>, permitting only MFA enrollment, Sudo step-up, token lifecycle,
    /// health, SignalR negotiation, and policy/branding bootstrap reads.
    /// </summary>
    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments("/hubs", StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        if (context.User.Identity?.IsAuthenticated == true)
        {
            var mcpClaim = context.User.FindFirst("mcp")?.Value;
            if (string.Equals(mcpClaim, "true", StringComparison.OrdinalIgnoreCase))
            {
                await _next(context);
                return;
            }

            var mfaEnrollClaim = context.User.FindFirst("mfa_enroll")?.Value;
            if (string.Equals(mfaEnrollClaim, "true", StringComparison.OrdinalIgnoreCase))
            {
                var path = context.Request.Path.Value ?? string.Empty;
                var isReadRequest =
                    HttpMethods.IsGet(context.Request.Method)
                    || HttpMethods.IsHead(context.Request.Method);

                var isAllowed =
                    AlwaysAllowedPatterns.Any(pattern => pattern.IsMatch(path))
                    || (isReadRequest && ReadOnlyBootstrapPatterns.Any(pattern => pattern.IsMatch(path)));

                if (!isAllowed)
                {
                    context.Response.StatusCode = (int)HttpStatusCode.Forbidden;
                    context.Response.ContentType = "application/json";

                    var response = new ErrorResponse(
                        (int)HttpStatusCode.Forbidden,
                        ErrorCodes.MfaEnrollmentRequired,
                        "Multi-factor authentication enrollment is required before accessing the system."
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
        @"^/api/(?:v\d+/)?auth/(?:admin|user)/(?:refresh|logout|revoke)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex AuthSessionManagementRegex();

    [GeneratedRegex(
        @"^/api/(?:v\d+/)?auth/(?:admin|user)/2fa/(?:enable|confirm)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex TwoFactorEnrollmentRegex();

    [GeneratedRegex(
        @"^/api/(?:v\d+/)?auth/passkeys/registration/(?:begin|complete)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex PasskeyEnrollmentRegex();

    [GeneratedRegex(
        @"^/api/(?:v\d+/)?auth/(?:sudo/(?:status|verify|lock|passkey/begin)|passkeys/sudo(?:/begin|-verify))$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex SudoStepUpRegex();

    [GeneratedRegex(
        @"^/api/(?:v\d+/)?auth/(?:admin|user)/principal$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex PrincipalProfileRegex();

    [GeneratedRegex(
        @"^/api/(?:v\d+/)?account/context$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex AccountContextRegex();

    [GeneratedRegex(
        @"^/api/(?:v\d+/)?account/security$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex AccountSecurityRegex();

    [GeneratedRegex(
        @"^/api/(?:v\d+/)?auth/passkeys$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex PasskeysListRegex();

    [GeneratedRegex(
        @"^/api/(?:v\d+/)?auth/(?:admin|user)/2fa/status$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex TwoFactorStatusRegex();

    [GeneratedRegex(
        @"^/api/(?:v\d+/)?auth/(?:admin|user)/password-policy$",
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

    [GeneratedRegex(@"^/health", RegexOptions.IgnoreCase | RegexOptions.Compiled, "en-US")]
    private static partial Regex HealthCheckRegex();
}
