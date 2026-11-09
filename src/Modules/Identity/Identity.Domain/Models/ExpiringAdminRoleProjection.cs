namespace Identity.Domain.Models;

/// <summary>
/// Lightweight read projection for admin role assignments that are nearing expiration.
/// </summary>
/// <param name="AdminUsername">Username of the admin that owns the role assignment.</param>
/// <param name="RoleName">Display name of the assigned role.</param>
/// <param name="ExpiresAt">UTC timestamp when the role assignment expires.</param>
/// <param name="TenantName">Optional tenant name for tenant-scoped role assignments.</param>
/// <summary>
/// Represents the ExpiringAdminRoleProjection type.
/// </summary>
public sealed record ExpiringAdminRoleProjection(
    string AdminUsername,
    string RoleName,
    DateTime ExpiresAt,
    string? TenantName
);
