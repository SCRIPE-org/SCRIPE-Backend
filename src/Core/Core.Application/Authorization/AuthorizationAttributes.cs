using Microsoft.AspNetCore.Authorization;

namespace Core.Application.Authorization;

/// <summary>
/// Attribute to require a specific permission for an endpoint.
/// Permissions are dynamic - admins create them and assign to roles.
/// Format: "resource.action" (e.g., "admins.create", "contracts.approve")
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = true)]
public class PermissionRequiredAttribute : AuthorizeAttribute, IAuthorizationRequirement
{
    public string Permission { get; }
    public string? Scope { get; }

    /// <summary>
    /// Require a permission to access this endpoint
    /// </summary>
    /// <param name="permission">Permission code in format "resource.action"</param>
    /// <param name="scope">Optional scope override (all, own_site, own_site_children, own)</param>
    public PermissionRequiredAttribute(string permission, string? scope = null)
    {
        Permission = permission;
        Scope = scope;
        Policy = $"Permission:{permission}";
    }
}

/// <summary>
/// Require admin authentication only (no specific permission)
/// </summary>
public class AdminOnlyAttribute : AuthorizeAttribute
{
    public AdminOnlyAttribute()
    {
        Policy = "AdminOnly";
    }
}

/// <summary>
/// Require platform admin authentication (admin claim with no tenant ID)
/// </summary>
public class PlatformAdminOnlyAttribute : AuthorizeAttribute
{
    public PlatformAdminOnlyAttribute()
    {
        Policy = "PlatformAdminPolicy";
    }
}

/// <summary>
/// Require user (client) authentication only
/// </summary>
public class UserOnlyAttribute : AuthorizeAttribute
{
    public UserOnlyAttribute()
    {
        Policy = "UserOnly";
    }
}

/// <summary>
/// Allow both admin and user authentication
/// </summary>
public class AuthenticatedAttribute : AuthorizeAttribute
{
    public AuthenticatedAttribute()
    {
        Policy = "Authenticated";
    }
}

/// <summary>
/// Restricts access to internal cross-module microservice calls.
/// Requires a valid internal API key in the 'X-Internal-Key' header.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public class InternalServiceOnlyAttribute : Attribute
{
}

