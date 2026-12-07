using Core.Application.Abstractions;
using Hangfire.Dashboard;

namespace API.Extensions;

/// <summary>
/// Fail-closed authorization filter for the Hangfire dashboard across all environments.
/// Requires an authenticated platform administrator holding either
/// <see cref="ICurrentUser.IsSystemProtectedAdmin"/> or an explicit platform observability/settings permission,
/// and restricts view-only permissions (<c>observability.view</c>, <c>system_settings.view</c>) to read-only access.
/// </summary>
public class HangfireDashboardAuthorizationFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var currentUser = ResolveAuthorizedPlatformAdmin(context);
        if (currentUser is null)
        {
            return false;
        }

        return currentUser.IsSystemProtectedAdmin
            || currentUser.HasPermission("observability.view")
            || currentUser.HasPermission("system_settings.view")
            || currentUser.HasPermission("system.manage_settings");
    }

    /// <summary>
    /// Enforces read-only dashboard mode (<c>true</c>) for view-only platform admins
    /// (<c>observability.view</c>, <c>system_settings.view</c>) and unauthorized/invalid contexts.
    /// Only <see cref="ICurrentUser.IsSystemProtectedAdmin"/> or <c>system.manage_settings</c> holders
    /// may trigger, delete, or requeue Hangfire jobs.
    /// </summary>
    public static bool IsReadOnly(DashboardContext context)
    {
        var currentUser = ResolveAuthorizedPlatformAdmin(context);
        if (currentUser is null)
        {
            return true;
        }

        return !(
            currentUser.IsSystemProtectedAdmin
            || currentUser.HasPermission("system.manage_settings")
        );
    }

    private static ICurrentUser? ResolveAuthorizedPlatformAdmin(DashboardContext context)
    {
        var httpContext = context.GetHttpContext();
        if (httpContext?.User?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        var currentUser = httpContext.RequestServices?.GetService<ICurrentUser>();
        if (currentUser is null || !currentUser.IsAuthenticated || !currentUser.IsAdmin)
        {
            return null;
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
            return null;
        }

        return currentUser;
    }
}
