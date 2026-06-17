using System.Security.Claims;
using Core.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Application.Authorization;

/// <summary>
/// Handler for permission-based authorization.
/// Resolves permissions from server-side cache instead of JWT claims.
/// </summary>
public class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequiredAttribute>
{
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IServiceProvider _serviceProvider;

    public PermissionAuthorizationHandler(
        IAdminPermissionCache permissionCache,
        IServiceProvider serviceProvider)
    {
        _permissionCache = permissionCache;
        _serviceProvider = serviceProvider;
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

        // Bypass permission checks for billing & subscription assignments if tenant's payment is pending
        if (requirement.Permission is "billing.manage" or "subscriptions.assign")
        {
            var tenantIdClaim = context.User.FindFirst("tenantId")?.Value;
            if (Guid.TryParse(tenantIdClaim, out var tenantId))
            {
                var subscriptionStatusProvider = _serviceProvider.GetService<ISubscriptionStatusProvider>();
                if (subscriptionStatusProvider != null)
                {
                    var subInfo = await subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(tenantId);
                    if (subInfo != null && subInfo.Status == "PendingPayment")
                    {
                        context.Succeed(requirement);
                        return;
                    }
                }
            }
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

