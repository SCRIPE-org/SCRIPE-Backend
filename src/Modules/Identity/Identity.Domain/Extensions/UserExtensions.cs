namespace Identity.Domain.Extensions;

/// <summary>
/// Extension methods for User entity
/// </summary>
public static class UserExtensions
{
    /// <summary>
    /// Checks if the user is a system-level operator.
    /// A system user is one who has IsSuperUser=true AND no TenantId assignment.
    /// This unifies the two separate checks that were inconsistently used across the codebase.
    /// </summary>
    public static bool IsSystemUser(this Entities.User user)
    {
        return user.IsSuperUser && user.TenantId == null;
    }

    /// <summary>
    /// Checks if the user belongs to a specific tenant
    /// </summary>
    public static bool BelongsToTenant(this Entities.User user, Guid tenantId)
    {
        return user.TenantId == tenantId;
    }

    /// <summary>
    /// Gets the display name for the user
    /// </summary>
    public static string GetDisplayName(this Entities.User user)
    {
        if (!string.IsNullOrEmpty(user.FirstName) || !string.IsNullOrEmpty(user.LastName))
            return $"{user.FirstName} {user.LastName}".Trim();
        return user.Username;
    }
}
