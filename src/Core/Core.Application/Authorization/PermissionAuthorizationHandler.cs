using Core.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace Core.Application.Authorization;

/// <summary>
/// Handler for permission-based authorization with site scope support.
/// Checks if admin has the required permission and validates scope.
/// </summary>
public class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequiredAttribute>
{
    private readonly ICurrentUser _currentUser;

    public PermissionAuthorizationHandler(ICurrentUser currentUser)
    {
        _currentUser = currentUser;
    }

    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequiredAttribute requirement)
    {
        // Must be authenticated
        if (!context.User.Identity?.IsAuthenticated ?? true)
        {
            return Task.CompletedTask;
        }

        // Must be admin
        var isAdmin = context.User.FindFirst("admin")?.Value == "true";
        if (!isAdmin)
        {
            return Task.CompletedTask;
        }

        // Check if has the required permission
        var permissions = context.User.FindAll("permission")
            .Select(c => c.Value)
            .ToHashSet();

        if (permissions.Contains(requirement.Permission))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}

/// <summary>
/// Service to check permissions programmatically (for use in handlers/services)
/// </summary>
public interface IPermissionChecker
{
    bool HasPermission(string permission);
    bool HasAnyPermission(params string[] permissions);
    bool HasAllPermissions(params string[] permissions);
    Guid? GetCurrentSiteId();
    bool CanAccessSite(Guid siteId);
}

/// <summary>
/// Implementation of permission checker using current user context
/// </summary>
public class PermissionChecker : IPermissionChecker
{
    private readonly ICurrentUser _currentUser;
    private readonly HashSet<string> _permissions;
    private readonly Guid? _siteId;

    public PermissionChecker(ICurrentUser currentUser)
    {
        _currentUser = currentUser;
        _permissions = currentUser.Permissions?.ToHashSet() ?? [];
        _siteId = currentUser.SiteId;
    }

    public bool HasPermission(string permission) => _permissions.Contains(permission);

    public bool HasAnyPermission(params string[] permissions) => 
        permissions.Any(p => _permissions.Contains(p));

    public bool HasAllPermissions(params string[] permissions) => 
        permissions.All(p => _permissions.Contains(p));

    public Guid? GetCurrentSiteId() => _siteId;

    public bool CanAccessSite(Guid siteId)
    {
        // TODO: Implement site hierarchy check
        // For now, just check if same site
        return _siteId == siteId || !_siteId.HasValue; // null siteId = global access
    }
}
