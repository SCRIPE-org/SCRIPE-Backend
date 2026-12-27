namespace Core.Application.Abstractions;

/// <summary>
/// Core abstraction for resolving tenant user contact information.
/// Implemented by the Identity module so Entitlements can send tenant-scoped
/// emails without referencing Identity.Domain directly.
/// </summary>
public interface ITenantUserEmailResolver
{
    /// <summary>
    /// Resolves the primary (protected) user's email and display name for a tenant.
    /// Returns null if no protected user exists for the tenant.
    /// </summary>
    Task<TenantUserContact?> ResolveAsync(Guid tenantId, CancellationToken ct = default);
}

/// <summary>
/// Lightweight DTO carrying the minimum contact info needed for notifications and user lookup.
/// Lives in Core so it can be consumed by any module.
/// </summary>
public record TenantUserContact(
    string Email,
    string DisplayName,
    string TenantName,
    string TenantCode,
    Guid? UserId = null
);
