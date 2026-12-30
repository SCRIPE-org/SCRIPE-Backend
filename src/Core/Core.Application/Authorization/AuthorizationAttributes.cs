using Microsoft.AspNetCore.Authorization;

namespace Core.Application.Authorization;

/// <summary>
/// Attribute to require a specific permission for an endpoint.
/// Permissions are dynamic - users create them and assign to roles.
/// Format: "resource.action" (e.g., "users.create", "contracts.approve")
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = true)]
public class PermissionRequiredAttribute : AuthorizeAttribute, IAuthorizationRequirement
{
    public string Permission { get; }

    /// <summary>
    /// Require a permission to access this endpoint
    /// </summary>
    /// <param name="permission">Permission code in format "resource.action"</param>
    public PermissionRequiredAttribute(string permission)
    {
        Permission = permission;
        Policy = $"Permission:{permission}";
    }
}

/// <summary>
/// Require user authentication only (no specific permission)
/// </summary>
public class OperationalUserOnlyAttribute : AuthorizeAttribute
{
    public OperationalUserOnlyAttribute()
    {
        Policy = "OperationalUserOnly";
    }
}

/// <summary>
/// Require platform user authentication (user claim with no tenant ID)
/// </summary>
public class PlatformUserOnlyAttribute : AuthorizeAttribute
{
    public PlatformUserOnlyAttribute()
    {
        Policy = "PlatformUserPolicy";
    }
}

/// <summary>Requires a signed customer session for customer self-service.</summary>
public sealed class CustomerAccountOnlyAttribute : AuthorizeAttribute
{
    public CustomerAccountOnlyAttribute()
    {
        Policy = "CustomerAccountOnly";
    }
}

/// <summary>
/// Require a Tier-2 plugin-scoped installation token restricted to <c>/plugin-api</c> routes.
/// Replaces the retired <c>[UserOnly]</c> policy so customer or operational human principals can
/// never satisfy plugin-runtime endpoints.
/// </summary>
public sealed class PluginTokenOnlyAttribute : AuthorizeAttribute
{
    public PluginTokenOnlyAttribute()
    {
        Policy = "PluginTokenOnly";
    }
}

/// <summary>
/// Allow both operational user and customer account authentication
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
public class InternalServiceOnlyAttribute : Attribute { }
