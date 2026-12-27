using System.Security.Claims;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace API.Middleware;

/// <summary>
/// Global post-authentication middleware that enforces <c>UserSecurityProfile.AllowedCidrsJson</c>
/// across EVERY backend module (Identity, Venue, Academy, CRM, Finance, HRMS, Analytics, etc.).
/// </summary>
/// <remarks>
/// Replaces the previous Identity-only pipeline behavior limitation: a user whose IP is excluded
/// by their trusted CIDR policy is blocked everywhere immediately after authentication, while API-key
/// requests (which enforce their own <c>ApiKey.IpWhitelist</c>) and anonymous requests pass through.
/// </remarks>
public sealed class TrustedCidrEnforcementMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<TrustedCidrEnforcementMiddleware> _logger;

    /// <summary>Initializes a new instance of <see cref="TrustedCidrEnforcementMiddleware"/>.</summary>
    public TrustedCidrEnforcementMiddleware(
        RequestDelegate next,
        ILogger<TrustedCidrEnforcementMiddleware> logger
    )
    {
        _next = next;
        _logger = logger;
    }

    /// <summary>Enforces the authenticated operator's CIDR allowlist policy on the current HTTP request.</summary>
    public async Task InvokeAsync(
        HttpContext context,
        IUserCidrAllowlistEvaluator cidrEvaluator,
        ICurrentUser currentUser
    )
    {
        if (context.User.Identity?.IsAuthenticated != true)
        {
            await _next(context);
            return;
        }

        // ApiKeyAuthentication sets NameIdentifier = apiKey.Id (not an UserId) and enforces its own IpWhitelist.
        if (
            string.Equals(
                context.User.Identity.AuthenticationType,
                "ApiKeyAuthentication",
                StringComparison.Ordinal
            )
            || context.User.FindFirst("apiKey")?.Value == "true"
        )
        {
            await _next(context);
            return;
        }

        var isOperationalUser = context.User.FindFirst("operational_user")?.Value == "true";
        if (!isOperationalUser)
        {
            await _next(context);
            return;
        }

        var idClaim = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(idClaim, out var userId) || userId == Guid.Empty)
        {
            await _next(context);
            return;
        }

        var clientIp = currentUser.IpAddress ?? context.Connection.RemoteIpAddress?.ToString();
        var (allowed, reason) = await cidrEvaluator.EvaluateAsync(
            userId,
            clientIp,
            context.RequestAborted
        );

        if (!allowed)
        {
            _logger.LogWarning(
                "Blocked request {Method} {Path} for user {UserId} from untrusted IP {ClientIp}",
                context.Request.Method,
                context.Request.Path.Value,
                userId,
                clientIp
            );

            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(
                new ErrorResponse(
                    StatusCodes.Status403Forbidden,
                    ErrorCodes.Forbidden,
                    reason ?? "Access denied by Operator IP Security Policy."
                ),
                context.RequestAborted
            );
            return;
        }

        await _next(context);
    }
}
