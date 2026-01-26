namespace Core.Application.Abstractions;

/// <summary>
/// Abstraction for accessing the current authenticated user's context.
/// Injected into services that need user information.
/// </summary>
public interface ICurrentUser
{
    /// <summary>
    /// Current user's ID. Throws if not authenticated.
    /// </summary>
    Guid UserId { get; }

    /// <summary>
    /// Current user's ID or null if not authenticated
    /// </summary>
    Guid? UserIdOrDefault { get; }

    /// <summary>
    /// Username
    /// </summary>
    string Username { get; }

    /// <summary>
    /// User's email address
    /// </summary>
    string? Email { get; }

    /// <summary>
    /// User's phone number
    /// </summary>
    string? PhoneNumber { get; }

    /// <summary>
    /// User's first name
    /// </summary>
    string? FirstName { get; }

    /// <summary>
    /// User's last name
    /// </summary>
    string? LastName { get; }

    /// <summary>
    /// Full display name
    /// </summary>
    string FullName => $"{FirstName} {LastName}".Trim();

    /// <summary>
    /// Current site/tenant ID for multi-tenancy
    /// </summary>
    Guid? SiteId { get; }

    /// <summary>
    /// User's roles
    /// </summary>
    IReadOnlyCollection<string> Roles { get; }

    /// <summary>
    /// User's permissions (granular)
    /// </summary>
    IReadOnlyCollection<string> Permissions { get; }

    /// <summary>
    /// Whether the user is authenticated
    /// </summary>
    bool IsAuthenticated { get; }

    /// <summary>
    /// Whether the user is a system administrator
    /// </summary>
    bool IsAdmin { get; }

    /// <summary>
    /// Check if user has a specific role
    /// </summary>
    bool HasRole(string role);

    /// <summary>
    /// Check if user has a specific permission
    /// </summary>
    bool HasPermission(string permission);

    /// <summary>
    /// Check if user has permission for a resource action
    /// </summary>
    bool HasPermission(string resource, string action) =>
        HasPermission($"{resource}.{action}");
}
