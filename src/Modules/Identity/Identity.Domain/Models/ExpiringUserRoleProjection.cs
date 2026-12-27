namespace Identity.Domain.Models;

/// <summary>
/// Lightweight read projection for user role assignments that are nearing expiration.
/// </summary>
/// <param name="OperationalUsername">Username of the user that owns the role assignment.</param>
/// <param name="RoleName">Display name of the assigned role.</param>
/// <param name="ExpiresAt">UTC timestamp when the role assignment expires.</param>
/// <param name="TenantName">Optional tenant name for tenant-scoped role assignments.</param>
public sealed record ExpiringUserRoleProjection(
    string OperationalUsername,
    string RoleName,
    DateTime ExpiresAt,
    string? TenantName
);
