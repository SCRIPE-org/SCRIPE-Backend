using Core.Application.Abstractions;
using Hangfire.Dashboard;

namespace API.Extensions;

/// <summary>
/// Fail-closed authorization filter for the Hangfire dashboard across all environments.
/// Requires an authenticated platform administrator holding either
/// <see cref="ICurrentUser.IsSystemProtectedAdmin"/> or an explicit platform observability/settings permission.
/// </summary>
public class HangfireDashboardAuthorizationFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var httpContext = context.GetHttpContext();
        if (httpContext?.User?.Identity?.IsAuthenticated != true)
        {
            return false;
        }

        var currentUser = httpContext.RequestServices?.GetService<ICurrentUser>();
        if (currentUser is null || !currentUser.IsAuthenticated || !currentUser.IsAdmin)
        {
            return false;
        }

        // Fail closed for tenant-bound principals, standing membership switches, PATs, and API keys.
        if (
            currentUser.IsMembershipContext
            || currentUser.IsPersonalAccessToken
            || currentUser.ClaimTenantId.HasValue
            || currentUser.ContextTenantId.HasValue
            || currentUser.TenantId.HasValue
            || string.Equals(
                currentUser.GetClaim("auth_method"),
                "api_key",
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return false;
        }

        return currentUser.IsSystemProtectedAdmin
            || currentUser.HasPermission("observability.view")
            || currentUser.HasPermission("system_settings.view")
            || currentUser.HasPermission("system.manage_settings");
    }
}
