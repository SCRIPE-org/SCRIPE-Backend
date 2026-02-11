using System.Security.Claims;
using Core.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;

namespace Core.Application.Authorization;

/// <summary>
/// Handler for permission-based authorization.
/// Resolves permissions from server-side cache instead of JWT claims.
/// </summary>
public class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequiredAttribute>
{
    private readonly IAdminPermissionCache _permissionCache;

    public PermissionAuthorizationHandler(IAdminPermissionCache permissionCache)
    {
        _permissionCache = permissionCache;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequiredAttribute requirement
    )
    {
        if (!context.User.Identity?.IsAuthenticated ?? true)
        {
            return;
        }

        var isAdmin = context.User.FindFirst("admin")?.Value == "true";
        if (!isAdmin)
        {
            return;
        }

        var adminIdClaim = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(adminIdClaim, out var adminId))
        {
            return;
        }

        var permissions = await _permissionCache.GetPermissionsAsync(adminId);

        if (permissions.Contains(requirement.Permission))
        {
            context.Succeed(requirement);
        }
    }
}
