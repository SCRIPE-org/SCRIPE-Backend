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
    /// Optional tenant context override from X-Tenant-Context header.
    /// Allows system admins to operate within a specific tenant's scope.
    /// </summary>
    Guid? ContextTenantId { get; }

    /// <summary>
    /// The effective tenant ID for data operations.
    /// Returns ContextTenantId if set (for system admins), otherwise TenantId.
    /// </summary>
    Guid? EffectiveTenantId => ContextTenantId ?? TenantId;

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
