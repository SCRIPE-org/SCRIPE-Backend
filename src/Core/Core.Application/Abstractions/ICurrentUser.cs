namespace Core.Application.Abstractions;

/// <summary>
/// Current user context - provides information about the authenticated user
/// </summary>
public interface ICurrentUser
{
    /// <summary>
    /// User or Admin ID
    /// </summary>
    Guid? Id { get; }

    /// <summary>
    /// Username
    /// </summary>
    string? Username { get; }

    /// <summary>
    /// Is the user authenticated
    /// </summary>
    bool IsAuthenticated { get; }

    /// <summary>
    /// Is the user an admin (vs a client user)
    /// </summary>
    bool IsAdmin { get; }

    /// <summary>
    /// Admin's primary tenant ID (null for global admins)
    /// </summary>
    Guid? TenantId { get; }

    /// <summary>
    /// Admin's tenant hierarchy path (e.g. /root-id/child-id/)
    /// </summary>
    string? TenantHierarchyPath { get; }

    /// <summary>
    /// Whether to include child tenants in data queries.
    /// Triggered by 'X-Tenant-Scope: Hierarchy' header.
    /// </summary>
    bool IncludeChildTenants { get; }

    /// <summary>
    /// Admin's role codes
    /// </summary>
    IEnumerable<string> Roles { get; }

    /// <summary>
    /// Admin's permission codes (resource.action format)
    /// </summary>
    IEnumerable<string> Permissions { get; }

    /// <summary>
    /// Check if current admin has a specific permission
    /// </summary>
    bool HasPermission(string permission);

    /// <summary>
    /// Check if current admin has a specific role
    /// </summary>
    bool HasRole(string role);

    /// <summary>
    /// Gets the user ID for auditing, returns null if not authenticated
    /// </summary>
    Guid? UserIdOrDefault => Id;

    /// <summary>
    /// Gets a specific claim value by type
    /// </summary>
    string? GetClaim(string claimType);
}
