namespace Identity.Domain.Extensions;

/// <summary>
/// Extension methods for Admin entity
/// </summary>
public static class AdminExtensions
{
    /// <summary>
    /// Checks if the admin is a system-level administrator.
    /// A system admin is one who has IsSuperAdmin=true AND no TenantId assignment.
    /// This unifies the two separate checks that were inconsistently used across the codebase.
    /// </summary>
    public static bool IsSystemAdmin(this Entities.Admin admin)
    {
        return admin.IsSuperAdmin && admin.TenantId == null;
    }

    /// <summary>
    /// Checks if the admin belongs to a specific tenant
    /// </summary>
    public static bool BelongsToTenant(this Entities.Admin admin, Guid tenantId)
    {
        return admin.TenantId == tenantId;
    }

    /// <summary>
    /// Gets the display name for the admin
    /// </summary>
    public static string GetDisplayName(this Entities.Admin admin)
    {
        if (!string.IsNullOrEmpty(admin.FirstName) || !string.IsNullOrEmpty(admin.LastName))
            return $"{admin.FirstName} {admin.LastName}".Trim();
        return admin.Username;
    }
}
