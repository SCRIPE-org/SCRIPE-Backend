using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace Core.Infrastructure.Security;

/// <summary>
/// Enforces boundary isolation for plugin-scoped JWTs emitted by <c>PluginTokenService</c>.
/// Plugin tokens authenticate Tier 2 plugin servers and must never be accepted on tenant/user
/// application endpoints outside <c>/plugin-api/*</c>, nor with missing identity claims or user privilege.
/// </summary>
public static class PluginTokenValidationGuard
{
    /// <summary>
    /// Returns <c>true</c> when the authenticated principal represents a plugin-scoped JWT.
    /// </summary>
    public static bool IsPluginToken(ClaimsPrincipal? principal)
    {
        if (principal is null)
            return false;

        return principal.HasClaim("plugin_token", "true")
            || string.Equals(
                principal.FindFirst("scope")?.Value,
                "plugin-api",
                StringComparison.OrdinalIgnoreCase
            );
    }

    /// <summary>
    /// Validates that plugin-scoped tokens are confined to <c>/plugin-api/*</c> and carry
    /// non-user, consistent installation/tenant claims. Non-plugin principals pass through.
    /// </summary>
    public static bool IsRequestAllowed(
        ClaimsPrincipal? principal,
        PathString requestPath,
        out string failureReason
    )
    {
        if (!IsPluginToken(principal))
        {
            failureReason = string.Empty;
            return true;
        }

        if (!requestPath.StartsWithSegments("/plugin-api", StringComparison.OrdinalIgnoreCase))
        {
            failureReason = "Plugin-scoped tokens are restricted to /plugin-api/* endpoints.";
            return false;
        }

        if (
            string.Equals(
                principal!.FindFirst("operational_user")?.Value,
                "true",
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            failureReason = "Plugin-scoped tokens cannot carry user privilege.";
            return false;
        }

        var subjectClaim = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var installationClaim = principal.FindFirst("installation_id")?.Value;
        var pluginIdClaim = principal.FindFirst("plugin_id")?.Value;
        var tenantClaim = principal.FindFirst("tenantId")?.Value
            ?? principal.FindFirst("tenant_id")?.Value;

        if (
            !Guid.TryParse(subjectClaim, out var subjectId)
            || subjectId == Guid.Empty
            || !Guid.TryParse(installationClaim, out var installationId)
            || installationId == Guid.Empty
            || subjectId != installationId
            || !Guid.TryParse(pluginIdClaim, out var pluginId)
            || pluginId == Guid.Empty
            || !Guid.TryParse(tenantClaim, out var tenantId)
            || tenantId == Guid.Empty
        )
        {
            failureReason =
                "Plugin-scoped token is missing required installation or tenant claims.";
            return false;
        }

        failureReason = string.Empty;
        return true;
    }
}
